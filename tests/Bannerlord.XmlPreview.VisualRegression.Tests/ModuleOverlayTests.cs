using System.IO;
using Bannerlord.XmlPreview.Services;
using Bannerlord.XmlPreview.VisualRegression.Cli;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

/// <summary>capture --module and --prefab: module folders layered over the installation, and a prefab file loaded directly.</summary>
public sealed class ModuleOverlayTests : IDisposable
{
    private const string Identity = "modules/ledger/gui/prefabs/screen.xml";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "module-overlay-" + Guid.NewGuid().ToString("N"));
    private string Install => Path.Combine(_root, "game");
    private string Overlay => Path.Combine(_root, "repo", "_Module");

    public ModuleOverlayTests()
    {
        WriteModule(Path.Combine(Install, "Modules", "Ledger"), "v1.0.0", "Installed");
        WriteModule(Overlay, "v2.0.0", "Developed");
    }

    public void Dispose() => Directory.Delete(_root, true);

    private static void WriteModule(string directory, string version, string widgetId)
    {
        Directory.CreateDirectory(Path.Combine(directory, "GUI", "Prefabs"));
        File.WriteAllText(Path.Combine(directory, "SubModule.xml"),
            $"""<Module><Id value="Ledger"/><Version value="{version}"/><DependedModules/></Module>""");
        File.WriteAllText(Path.Combine(directory, "GUI", "Prefabs", "Screen.xml"), Prefab(widgetId));
    }

    private static string Prefab(string widgetId) => $"""
        <Prefab><Window><Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="100" SuggestedHeight="100"><Children>
          <Widget Id="{widgetId}" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="10" SuggestedHeight="10"/>
        </Children></Widget></Window></Prefab>
        """;

    private static PreviewScenario Scenario() => new()
    {
        Id = "overlay", PrefabIdentity = Identity, CaptureProfile = new("overlay", 100, 100), Scene = "s", DataState = "d"
    };

    private static IEnumerable<string> Paths(Bannerlord.XmlPreview.Models.RenderWidgetSnapshot node) =>
        new[] { node.ExpandedPath }.Concat(node.Children.SelectMany(Paths));

    [Fact]
    public void OverlayModuleReplacesTheInstalledModuleWithTheSameId()
    {
        var snapshot = new BannerlordInstallationIndex([Overlay]).GetSnapshot(Install);
        var module = Assert.Single(snapshot.Modules);
        Assert.Equal(Path.GetFullPath(Overlay), module.Directory);
        Assert.All(snapshot.PrefabFiles, file => Assert.StartsWith(Path.GetFullPath(Overlay), file, StringComparison.OrdinalIgnoreCase));
        Assert.Equal([$"Module 'Ledger' from '{Path.GetFullPath(Overlay)}' replaces '{Path.Combine(Install, "Modules", "Ledger")}'."], snapshot.OverlayNotes);
        Assert.Equal(Path.Combine(Path.GetFullPath(Overlay), "gui", "prefabs", "screen.xml"),
            BannerlordPreviewCapture.ResolveModulePrefab(snapshot, Install, Identity), ignoreCase: true);
    }

    [Fact]
    public void LaterOverlayWinsAndAFolderWithoutSubModuleIsRejected()
    {
        var later = Path.Combine(_root, "later");
        WriteModule(later, "v3.0.0", "Later");
        var snapshot = new BannerlordInstallationIndex([Overlay, later]).GetSnapshot(Install);
        Assert.Equal(Path.GetFullPath(later), Assert.Single(snapshot.Modules).Directory);
        Assert.Equal(2, snapshot.OverlayNotes.Count);
        Assert.Throws<DirectoryNotFoundException>(() => new BannerlordInstallationIndex([_root]).GetSnapshot(Install));
    }

    [Fact]
    public async Task CaptureLoadsThePrefabFromTheOverlayModule()
    {
        using var capture = new BannerlordPreviewCapture(Install, modules: [Overlay]);
        var result = await capture.CaptureAsync(Scenario(), VisualRegressionMode.StructureOnly, TestContext.Current.CancellationToken);
        Assert.Contains("Window > Widget > Widget[Id=Developed]", Paths(result.Structure.Root));
        Assert.Equal("v2.0.0", result.ModuleVersion);
        Assert.Contains(result.Diagnostics, w => w.Message == "Module 'Ledger' from '{module:0}' replaces '{installation}\\Modules\\Ledger'.");
    }

    [Fact]
    public async Task CaptureLoadsAPrefabFileOutsideEveryModule()
    {
        var file = Path.Combine(_root, "scratch", "Screen.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, Prefab("Scratch"));
        using var capture = new BannerlordPreviewCapture(Install, prefabFile: file);
        var result = await capture.CaptureAsync(Scenario() with { AssetModule = "Ledger" }, VisualRegressionMode.StructureOnly, TestContext.Current.CancellationToken);
        Assert.Contains("Window > Widget > Widget[Id=Scratch]", Paths(result.Structure.Root));
        Assert.Contains(result.Diagnostics, w => w.Message == $"Prefab file '{{prefab}}' stands in for '{Identity}'.");
        Assert.Contains(result.Diagnostics, w => w.Message == "Prefab file '{prefab}' is outside every module; brushes and sprites resolve for module 'Ledger'.");
        Assert.Equal("v1.0.0", result.ModuleVersion);
    }

    [Fact]
    public void CaptureHelpListsModuleAndPrefab()
    {
        var usage = CommandLine.Usage(CommandLine.Commands.Single(c => c.Name == "capture"));
        Assert.Contains("--module <directory>", usage);
        Assert.Contains("--prefab <file>", usage);
    }
}
