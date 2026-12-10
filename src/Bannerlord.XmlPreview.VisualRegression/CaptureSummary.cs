using Bannerlord.XmlPreview.Models;

namespace Bannerlord.XmlPreview.VisualRegression;

/// <summary>Diagnostic counts for a capture. Unexplained diagnostics have no matching Expected Warning in the scenario.</summary>
public sealed record CaptureSummary(RenderCompletionStatus Status, int Diagnostics, int Unexplained)
{
    public static CaptureSummary From(CaptureEvidence evidence, IReadOnlyList<ExpectedWarning> expectedWarnings)
    {
        var remaining = expectedWarnings.Select(w => new CapturedDiagnostic(w.Code, w.WidgetIdOrPath, w.Message)).ToList();
        var unexplained = evidence.Diagnostics.Count(d => !remaining.Remove(d));
        return new(evidence.CompletionStatus, evidence.Diagnostics.Count, unexplained);
    }

    /// <summary>The one-line CLI result: <c>Captured &lt;prefab&gt;: &lt;status&gt; (&lt;n&gt; diagnostics, &lt;n&gt; unexplained); &lt;directory&gt;</c>.</summary>
    public static string FormatLine(CaptureEvidence evidence, IReadOnlyList<ExpectedWarning> expectedWarnings, string outputDirectory)
    {
        var summary = From(evidence, expectedWarnings);
        var noun = summary.Diagnostics == 1 ? "diagnostic" : "diagnostics";
        return $"Captured {evidence.PrefabIdentity}: {summary.Status} ({summary.Diagnostics} {noun}, {summary.Unexplained} unexplained); {outputDirectory}";
    }
}
