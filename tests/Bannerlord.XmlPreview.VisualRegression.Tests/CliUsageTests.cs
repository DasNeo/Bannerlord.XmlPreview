using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.VisualRegression.Cli;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

public sealed class CliUsageTests
{
    [Theory]
    [InlineData("capture", "--help")]
    [InlineData("compare", "-h")]
    [InlineData("accept", "--help")]
    [InlineData("calibrate", "--help")]
    [InlineData("benchmark", "--help")]
    public async Task PerCommandHelpSucceedsBeforeOptionValidation(string command, string help)
    {
        Assert.Equal(0, await Program.RunAsync([command, help]));
        Assert.Equal(0, await Program.RunAsync([command, "--scenario", "x.json", help]));
    }

    [Fact]
    public void CommandUsageListsEveryOptionWithRequirementAndExample()
    {
        foreach (var command in CommandLine.Commands)
        {
            var usage = CommandLine.Usage(command);
            foreach (var option in command.Options)
            {
                Assert.Contains(option.Name, usage);
                Assert.Contains(option.Description, usage);
            }
            Assert.Contains("(required)", usage);
            Assert.Contains("Example:\n  " + command.Name + " ", usage);
        }
    }

    [Fact]
    public void CaptureUsageDescribesCaptureJson()
    {
        var usage = CommandLine.Usage(CommandLine.Find("capture"));
        Assert.Contains("capture.json", usage);
        Assert.Contains("CompletionStatus", usage);
        Assert.Contains("Diagnostics", usage);
        Assert.Contains("unexplained", usage);
    }

    [Theory]
    [InlineData("--scenaro", "--scenario")]
    [InlineData("--bannerlord", "--bannerlord-root")]
    [InlineData("--outptu", "--output")]
    public void UnknownOptionSuggestsClosestSupportedOption(string typo, string expected)
    {
        var error = Assert.Throws<ArgumentException>(() => CommandLine.Parse(CommandLine.Find("capture"), [typo, "value"]));
        Assert.Contains("Did you mean " + expected + "?", error.Message);
        Assert.Contains("capture --help", error.Message);
    }

    [Fact]
    public void UnrelatedUnknownOptionHasNoSuggestion()
    {
        var error = Assert.Throws<ArgumentException>(() => CommandLine.Parse(CommandLine.Find("capture"), ["--zzzzzzzzzzzz", "v"]));
        Assert.DoesNotContain("Did you mean", error.Message);
    }

    [Fact]
    public void UnknownCommandSuggestsClosestCommand()
    {
        var error = Assert.Throws<ArgumentException>(() => CommandLine.Find("captrue"));
        Assert.Contains("Did you mean capture?", error.Message);
    }

    [Fact]
    public void OptionsAreScopedToTheirCommand()
    {
        Assert.Throws<ArgumentException>(() => CommandLine.Parse(CommandLine.Find("calibrate"), ["--scenario", "x.json"]));
        Assert.Throws<ArgumentException>(() => CommandLine.Parse(CommandLine.Find("capture"), ["--scenario", "a", "--scenario", "b"]));
    }

    [Theory]
    [InlineData(RenderCompletionStatus.Complete, 0, 0, "Complete (0 diagnostics, 0 unexplained)")]
    [InlineData(RenderCompletionStatus.Partial, 3, 1, "Partial (3 diagnostics, 2 unexplained)")]
    [InlineData(RenderCompletionStatus.Failed, 1, 0, "Failed (1 diagnostic, 1 unexplained)")]
    public void CaptureLineCountsDiagnosticsAndUnexplainedWarnings(RenderCompletionStatus status, int diagnosticCount, int expectedCount, string expected)
    {
        var diagnostics = Enumerable.Range(0, diagnosticCount).Select(i => new CapturedDiagnostic("code." + i, "$document", "Message " + i)).ToArray();
        var expectedWarnings = diagnostics.Take(expectedCount).Select(d => new ExpectedWarning(d.Code, d.WidgetIdOrPath, d.Message, "Documented"))
            .Append(new ExpectedWarning("absent", "$document", "Absent", "Not emitted; does not count")).ToArray();
        var evidence = new CaptureEvidence(new("case", "v1", "v1", "profile", 1), "modules/x/gui/prefabs/y.xml",
            new("profile", 10, 10), "scene", "data", "hash", status, "s", "l", null, diagnostics, new());

        var line = CaptureSummary.FormatLine(evidence, expectedWarnings, "C:/out");

        Assert.Equal($"Captured modules/x/gui/prefabs/y.xml: {expected}; C:/out", line);
        var summary = CaptureSummary.From(evidence, expectedWarnings);
        Assert.Equal(evidence.Diagnostics.Count, summary.Diagnostics);
    }
}
