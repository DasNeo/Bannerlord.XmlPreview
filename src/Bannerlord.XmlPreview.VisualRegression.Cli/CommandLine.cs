using System.Text;

namespace Bannerlord.XmlPreview.VisualRegression.Cli;

/// <summary>One command-line option. Flags take no value; every other option takes exactly one.</summary>
public sealed record CliOption(string Name, string Description, bool Required = false, string? Value = "<value>", bool Repeatable = false)
{
    public bool IsFlag => Value is null;
}

public sealed record CliCommand(string Name, string Summary, IReadOnlyList<CliOption> Options, string Example, string? Notes = null);

/// <summary>Command and option catalog. Usage text and option validation are both derived from it.</summary>
public static class CommandLine
{
    private static readonly CliOption Scenario = new("--scenario", "Preview Scenario JSON file.", Required: true, Value: "<json>");
    private static readonly CliOption Metadata = new("--metadata", "Reference metadata directory (manifest.json and accepted snapshots).", Required: true, Value: "<directory>");
    private static readonly CliOption Output = new("--output", "New run directory. It must not exist yet.", Required: true, Value: "<directory>");
    private static readonly CliOption BannerlordRoot = new("--bannerlord-root", "Bannerlord installation folder. Required unless --corpus is given.", Value: "<directory>");
    private static readonly CliOption Corpus = new("--corpus", "Archived portable corpus directory, instead of --bannerlord-root (Structure Only).", Value: "<directory>");
    private static readonly CliOption Module = new("--module", "Module folder (with SubModule.xml) layered over --bannerlord-root for prefabs, brushes, sprites, loose images and widget base types. A later one replaces an earlier or installed module with the same Id.", Value: "<directory>", Repeatable: true);
    private static readonly CliOption Prefab = new("--prefab", "Prefab file to load instead of the scenario's PrefabIdentity, which still names the widgets.", Value: "<file>");
    private static readonly CliOption Mode = new("--mode", "StructureOnly (default) or Full. Full also renders actual.png.", Value: "Full|StructureOnly");
    private static readonly CliOption Package = new("--package", "Reference Package PNG root (Full comparisons).", Value: "<directory>");
    private static readonly CliOption GameVersion = new("--game-version", "Game version when the metadata has no manifest.json.", Value: "<version>");
    private static readonly CliOption ModuleVersion = new("--module-version", "Module version when the metadata has no manifest.json.", Value: "<version>");
    private static readonly CliOption ArchiveFixtures = new("--archive-fixtures", "Also write the loaded prefab and assets as a portable corpus to this directory.", Value: "<directory>");

    public static IReadOnlyList<CliCommand> Commands { get; } =
    [
        new("capture", "Render a Preview Scenario and write review artifacts. Never compares or accepts.",
            [Scenario, Metadata, Output, BannerlordRoot, Corpus, Module, Prefab, Mode, GameVersion, ModuleVersion, ArchiveFixtures, Package],
            "capture --scenario my-screen.json --metadata metadata --output runs/my-screen-1 --bannerlord-root \"C:/Games/Bannerlord\" --mode Full",
            "Prints: Captured <prefab>: <CompletionStatus> (<n> diagnostics, <n> unexplained); <output directory>\n" +
            "Exit code 0 only for Complete.\n" +
            "\n" +
            "capture.json:\n" +
            "  CompletionStatus  Complete | Partial | Failed. Partial means placeholders, truncation or deferred content.\n" +
            "  Diagnostics       [{ Code, WidgetIdOrPath, Message }]. A diagnostic is unexplained when the scenario's\n" +
            "                    ExpectedWarnings has no entry with the same Code, WidgetIdOrPath and Message.\n" +
            "  Reference, PrefabIdentity, CaptureProfile, Scene, DataState, ScenarioSha256, StructureSha256,\n" +
            "  LayoutSha256, ActualSha256 (Full only), Timing, SchemaVersion.\n" +
            "Other artifacts: structure.json, layout.json, behavior-trace.json, actual.png (Full only)."),
        new("compare", "Capture and compare against accepted expectations. Never accepts a baseline.",
            [Scenario, Metadata, Output, BannerlordRoot, Corpus, Module, Prefab, Mode, Package, GameVersion, ModuleVersion, ArchiveFixtures,
                new("--allow-expected-partial", "Exit 0 when the only difference is an expected Partial result.", Value: null)],
            "compare --scenario my-screen.json --metadata metadata --output runs/compare-1 --bannerlord-root \"C:/Games/Bannerlord\"",
            "Writes report.json and report.md. Full requires a configured, calibrated Reference Package."),
        new("benchmark", "Run the comparison repeatedly and print timing as JSON.",
            [Scenario, Metadata, Output, BannerlordRoot, Corpus, Module, Prefab, Mode, Package, GameVersion, ModuleVersion, ArchiveFixtures],
            "benchmark --scenario my-screen.json --metadata metadata --output runs/bench-1 --corpus test-data/visual-regression/corpus"),
        new("accept", "Baseline Acceptance: copy a reviewed capture into a new metadata directory.",
            [Scenario,
                new("--candidate", "Capture directory to accept.", Required: true, Value: "<directory>"),
                new("--metadata", "Source metadata directory.", Required: true, Value: "<directory>"),
                new("--destination", "New metadata directory to create.", Required: true, Value: "<directory>"),
                new("--reference", "In-game Reference Screenshot PNG.", Value: "<png>"),
                new("--package-destination", "New Reference Package PNG root.", Value: "<directory>"),
                Package,
                new("--calibration", "Pixel Tolerance calibration JSON.", Value: "<json>")],
            "accept --scenario my-screen.json --candidate runs/my-screen-1 --metadata metadata --destination metadata-v2"),
        new("calibrate", "Derive Pixel Tolerance from repeated reference samples.",
            [new("--samples", "Directory containing five PNGs per case.", Required: true, Value: "<directory>"),
                new("--output", "Calibration JSON to write.", Required: true, Value: "<json>"),
                new("--scenarios", "Scenario directory used to apply masks.", Value: "<directory>")],
            "calibrate --samples samples --output calibration.json"),
    ];

    public static bool IsHelp(string argument) => argument is "--help" or "-h" or "help" or "/?";

    public static CliCommand Find(string name) =>
        Commands.FirstOrDefault(c => c.Name == name)
        ?? throw new ArgumentException($"Unknown command: {name}.{Suggest(name, Commands.Select(c => c.Name))} Run --help for the command list.");

    public static string GeneralUsage()
    {
        var text = new StringBuilder("Visual Regression CLI\n\nUsage: <command> [options]\n       <command> --help\n\nCommands:\n");
        foreach (var command in Commands) text.Append($"  {command.Name,-10} {command.Summary}\n");
        text.Append("\nStructureOnly is the default validation mode. Comparison never accepts a baseline.\n");
        text.Append("Portable Structure Only: --corpus <archived corpus directory> instead of --bannerlord-root.");
        return text.ToString();
    }

    public static string Usage(CliCommand command)
    {
        var text = new StringBuilder($"{command.Name}: {command.Summary}\n\nOptions:\n");
        var width = command.Options.Max(o => Signature(o).Length);
        foreach (var option in command.Options)
        {
            var tags = (option.Required ? "required" : "optional") + (option.Repeatable ? ", repeatable" : "");
            text.Append($"  {Signature(option).PadRight(width)}  ({tags}) {option.Description}\n");
        }
        text.Append($"\nExample:\n  {command.Example}\n");
        if (command.Notes is not null) text.Append('\n').Append(command.Notes).Append('\n');
        return text.ToString().TrimEnd();
    }

    private static string Signature(CliOption option) => option.IsFlag ? option.Name : option.Name + " " + option.Value;

    /// <summary>Parses options for a command. Read repeatable options with <see cref="ParsedOptions.Values"/>.</summary>
    public static ParsedOptions Parse(CliCommand command, IReadOnlyList<string> args)
    {
        var byName = command.Options.ToDictionary(o => o.Name, StringComparer.Ordinal);
        var values = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        for (var i = 0; i < args.Count; i++)
        {
            var key = args[i];
            if (!byName.TryGetValue(key, out var option))
                throw new ArgumentException($"Unknown option for {command.Name}: {key}.{Suggest(key, byName.Keys)} Run '{command.Name} --help' for its options.");
            string value;
            if (option.IsFlag) value = "true";
            else if (++i < args.Count && !args[i].StartsWith("--", StringComparison.Ordinal)) value = args[i];
            else throw new ArgumentException("Missing value for " + key);
            if (!values.TryGetValue(key, out var list)) values[key] = list = [];
            else if (!option.Repeatable) throw new ArgumentException("Duplicate option: " + key);
            list.Add(value);
        }
        return new(command, values);
    }

    internal static string Suggest(string input, IEnumerable<string> candidates)
    {
        var best = candidates
            .Select(c => (Candidate: c, Distance: Distance(input.ToLowerInvariant(), c.ToLowerInvariant())))
            .OrderBy(c => c.Distance).ThenBy(c => c.Candidate, StringComparer.Ordinal).FirstOrDefault();
        return best.Candidate is not null && best.Distance <= Math.Max(2, best.Candidate.Length / 3)
            ? $" Did you mean {best.Candidate}?" : string.Empty;
    }

    private static int Distance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            previous = current;
        }
        return previous[b.Length];
    }
}

public sealed class ParsedOptions(CliCommand command, IReadOnlyDictionary<string, List<string>> values)
{
    public bool Has(string name) => values.ContainsKey(name);
    public string? Get(string name) => values.TryGetValue(name, out var list) ? list[^1] : null;
    public string Get(string name, string fallback) => Get(name) ?? fallback;
    public IReadOnlyList<string> Values(string name) => values.TryGetValue(name, out var list) ? list : [];
    public string Require(string name) => Get(name)
        ?? throw new ArgumentException($"Missing {name}. Run '{command.Name} --help' for its options.");
}
