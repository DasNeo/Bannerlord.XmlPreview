using System.IO;
using System.Text.Json;

namespace Bannerlord.XmlPreview.VisualRegression.Cli;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try { return RunAsync(args).GetAwaiter().GetResult(); }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0 || CommandLine.IsHelp(args[0]))
        {
            Console.WriteLine(CommandLine.GeneralUsage());
            return 0;
        }
        var command = CommandLine.Find(args[0]);
        if (args.Skip(1).Any(a => a is "--help" or "-h"))
        {
            Console.WriteLine(CommandLine.Usage(command));
            return 0;
        }
        var options = CommandLine.Parse(command, args.Skip(1).ToArray());
        if (command.Name == "calibrate")
        {
            var result = ReferenceCalibration.Calibrate(options.Require("--samples"), scenarioDirectory: options.Get("--scenarios"));
            File.WriteAllText(options.Require("--output"), JsonSerializer.Serialize(result, ScenarioLoader.JsonOptions));
            Console.WriteLine(JsonSerializer.Serialize(result, ScenarioLoader.JsonOptions));
            return 0;
        }
        if (command.Name == "accept")
        {
            var path = BaselineAcceptance.Accept(new(options.Require("--scenario"), options.Require("--candidate"), options.Require("--metadata"),
                options.Require("--destination"), options.Get("--reference"), options.Get("--package-destination"),
                options.Get("--package"), options.Get("--calibration")), Console.WriteLine);
            Console.WriteLine("Accepted immutable manifest: " + path);
            return 0;
        }
        var scenarioPath = options.Require("--scenario");
        var mode = options.Get("--mode") is { } modeText
            ? Enum.Parse<VisualRegressionMode>(modeText, ignoreCase: false) : VisualRegressionMode.StructureOnly;
        var metadataRoot = options.Require("--metadata");
        PreviewScenario scenario;
        try { scenario = ScenarioLoader.Load(scenarioPath); }
        catch (Exception e) when (command.Name == "compare" && e is System.Text.Json.JsonException or InvalidDataException or ArgumentException or IOException)
        {
            var invalidRunner = new VisualRegressionRunner((_, _, _) => throw new InvalidOperationException("Invalid scenarios must not capture."), metadataRoot);
            var invalidReport = await invalidRunner.CompareAsync(new("invalid/scenario.xml", scenarioPath, mode,
                new("invalid", "unconfigured", "unconfigured", "invalid", 1), options.Require("--output")));
            Console.WriteLine($"{invalidReport.Outcome}; {invalidReport.Artifacts.ReportMarkdown}");
            return invalidReport.ToExitCode();
        }
        var manifestPath = Path.Combine(metadataRoot, "manifest.json");
        ReferenceManifest? manifest = null;
        try
        {
            if (File.Exists(manifestPath)) manifest = JsonSerializer.Deserialize<ReferenceManifest>(File.ReadAllText(manifestPath), ScenarioLoader.JsonOptions);
        }
        catch (JsonException) when (command.Name == "compare") { }
        var metadata = new ReferenceMetadata(scenario.Id,
            manifest?.GameVersion ?? options.Get("--game-version", "unconfigured"),
            manifest?.ModuleVersion ?? options.Get("--module-version", "unconfigured"),
            scenario.CaptureProfile.Id, 1);
        if (command.Name == "capture" && (metadata.GameVersion == "unconfigured" || metadata.ModuleVersion == "unconfigured"))
            throw new InvalidDataException("Capture requires game and module versions, from a manifest or explicit --game-version and --module-version.");
        if (!options.Has("--bannerlord-root") && !options.Has("--corpus")) throw new ArgumentException("Supply --bannerlord-root or --corpus.");
        if (options.Has("--corpus") && (options.Has("--module") || options.Has("--prefab")))
            throw new ArgumentException("--module and --prefab need --bannerlord-root; a portable corpus already holds its prefab and assets.");
        using var adapter = new BannerlordPreviewCapture(options.Get("--bannerlord-root", "."),
            options.Get("--corpus"), options.Get("--archive-fixtures"), options.Values("--module"), options.Get("--prefab"));
        var runner = new VisualRegressionRunner(adapter.CaptureAsync, metadataRoot, options.Get("--package"));
        var request = new VisualRegressionRequest(scenario.PrefabIdentity, scenarioPath, mode, metadata, options.Require("--output"));
        if (command.Name == "capture")
        {
            var evidence = await runner.CaptureAsync(request);
            Console.WriteLine(CaptureSummary.FormatLine(evidence, scenario.ExpectedWarnings, Path.GetFullPath(request.OutputDirectory)));
            return evidence.CompletionStatus == Models.RenderCompletionStatus.Complete ? 0 : 1;
        }
        if (command.Name == "benchmark")
        {
            var performance = await RegressionPerformance.MeasureAsync(runner, request);
            Console.WriteLine(JsonSerializer.Serialize(performance, ScenarioLoader.JsonOptions));
            return performance.Outcomes.All(o => o == VisualRegressionOutcome.Passed) ? 0 : 1;
        }
        var report = await runner.CompareAsync(request);
        Console.WriteLine($"{report.Outcome} ({report.Mode}); pixels: {report.Checks.Pixels}; {report.Artifacts.ReportMarkdown}");
        return report.ToExitCode(options.Has("--allow-expected-partial"));
    }
}
