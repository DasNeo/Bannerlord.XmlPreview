using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Bannerlord.XmlPreview.Adapters.Bannerlord;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Services;
using Bannerlord.XmlPreview.VisualRegression.Cli;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

/// <summary>Code Widgets that name a loose PNG or JPG of their module show it instead of the placeholder.</summary>
public sealed class LooseImageTests : IDisposable
{
    private const string Fixed = "WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\"";
    private static readonly (int, int, int) Red = (255, 0, 0), Green = (0, 255, 0), Blue = (0, 0, 255);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "loose-image-" + Guid.NewGuid().ToString("N"));
    private string Install => Path.Combine(_root, "game");
    private string Module => Path.Combine(_root, "repo", "_Module");

    public LooseImageTests()
    {
        Directory.CreateDirectory(Path.Combine(Install, "Modules"));
        Directory.CreateDirectory(Path.Combine(Module, "GUI", "Prefabs"));
        Directory.CreateDirectory(Path.Combine(Module, "GUI", "Images"));
        File.WriteAllText(Path.Combine(Module, "SubModule.xml"), """<Module><Id value="Ledger"/><Version value="v1.0.0"/><DependedModules/></Module>""");
        Write(new PngBitmapEncoder(), Path.Combine(Module, "GUI", "Images", "red.png"), Colors.Red);
        Write(new JpegBitmapEncoder { QualityLevel = 100 }, Path.Combine(Module, "GUI", "Images", "blue.JPG"), Colors.Blue);
        Write(new PngBitmapEncoder(), Path.Combine(_root, "repo", "outside.png"), Colors.Red);
        Write(new BmpBitmapEncoder(), Path.Combine(Module, "GUI", "Images", "bitmap.png"), Colors.Red);
        File.WriteAllText(Path.Combine(Module, "GUI", "Images", "damaged.png"), "not an image");
    }

    public void Dispose() => Directory.Delete(_root, true);

    private static void Write(BitmapEncoder encoder, string path, Color color)
    {
        var pixels = Enumerable.Range(0, 64 * 64).SelectMany(_ => new[] { color.B, color.G, color.R, (byte)255 }).ToArray();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(64, 64, 300, 300, PixelFormats.Bgra32, null, pixels, 64 * 4)));
        using var output = File.Create(path);
        encoder.Save(output);
    }

    private sealed class GameWidget { public bool IsVisible { get; set; } }
    private sealed class Reflection : IBannerlordWidgetReflectionService
    {
        public Task WarmUpAsync(CancellationToken token = default) => Task.CompletedTask;
        public bool TryGetRenderKind(string name, out BannerlordWidgetRenderKind kind) { kind = default; return false; }
        public bool TryGetWidgetType(string name, out Type type) { type = typeof(GameWidget); return name == "GameImage"; }
        public bool TryGetWidgetBaseType(out Type type) { type = typeof(GameWidget); return true; }
    }
    private sealed class Settings(string root) : IAppSettingsService
    {
        public string BannerlordInstallRoot => root;
        public bool TrySetBannerlordInstallRoot(string path, out string normalized, out string error) { normalized = path; error = ""; return false; }
    }

    [Fact]
    public void OnlyBindingsThatACodeWidgetDeclaresItselfOfferTheModulesImages()
    {
        PrefabNode Node(string name, params (string Name, string Value)[] attributes) => new FallbackNode(name, attributes.ToDictionary(a => a.Name, a => a.Value), []);
        var prefab = Path.Combine(Module, "GUI", "Prefabs", "Screen.xml");
        PrefabDocument Document(params PrefabNode[] nodes) => new(prefab, new WindowNode(new Dictionary<string, string>(), nodes), new Dictionary<string, string>(),
            new HashSet<string>(), PrefabWidgetPropertyMap.Empty, PrefabWidgetReferenceMap.Empty);
        var finder = new ImageBindingFinder(new Reflection(), new BannerlordAssetCatalog(new Settings(Install), new BannerlordInstallationIndex([Module])));

        var choices = finder.Find(Document(
            Node("CrImage", ("ImagePath", "@Background"), ("isvisible", "@Shown"), ("Command.Click", "@Clicked"), ("Kind", "Fixed")),
            Node("GameImage", ("ImageId", "@GameId")),
            new WidgetNode("Widget", new Dictionary<string, string> { ["Text"] = "@Text" }, [Node("CrImage", ("ImagePath", "@Icon"))])));
        Assert.Equal(["Background", "Icon"], choices.Bindings.Order());
        Assert.Equal(["GUI/Images/bitmap.png", "GUI/Images/blue.JPG", "GUI/Images/damaged.png", "GUI/Images/red.png"], choices.For("background"));
        Assert.Empty(choices.For("Shown"));
        Assert.Same(ImageBindingChoices.None, finder.Find(Document(Node("GameImage", ("ImageId", "@GameId")))));
    }

    [Fact]
    public async Task APathInThePrefabFillsTheWidgetBehindItsChildren()
    {
        var result = await Capture($"""
            <CrImage {Fixed} SuggestedWidth="100" SuggestedHeight="50" Source="GUI/Images/red.png"><Children>
              <Widget {Fixed} SuggestedWidth="20" SuggestedHeight="20" Color="#00FF00FF"/>
            </Children></CrImage>
            """);
        AssertColor(Green, result, 10, 10);
        AssertColor(Red, result, 50, 5);
        AssertColor(Red, result, 98, 48);
        AssertColor((0, 0, 0), result, 50, 55);
        AssertUses(result, "GUI/Images/red.png");
    }

    [Fact]
    public async Task ABindingSuppliesThePath()
    {
        var result = await Capture($"""<CrImage {Fixed} SuggestedWidth="100" SuggestedHeight="50" ImagePath="@Background"/>""",
            scenario => scenario with { Bindings = new() { ["Background"] = "GUI\\Images\\blue.jpg" } });
        AssertColor(Blue, result, 50, 25);
        AssertUses(result, "GUI\\Images\\blue.jpg");
    }

    [Fact]
    public async Task EachListRowSuppliesItsOwnPath()
    {
        var result = await Capture("""
            <ListPanel DataSource="{Rows}" WidthSizePolicy="CoverChildren" HeightSizePolicy="CoverChildren" StackLayout.LayoutMethod="HorizontalLeftToRight"><ItemTemplate>
              <CrImage WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="40" SuggestedHeight="40" ImagePath="@Icon"/>
            </ItemTemplate></ListPanel>
            """, scenario => scenario with { Lists = new() { ["Window > Widget > ListPanel"] =
            [new() { ["__key"] = "a", ["Icon"] = "GUI/Images/red.png" }, new() { ["__key"] = "b", ["Icon"] = "GUI/Images/blue.JPG" }] } });
        AssertColor(Red, result, 20, 20);
        AssertColor(Blue, result, 60, 20);
    }

    [Fact]
    public async Task TheImageDoesNotEnlargeACoverChildrenWidget()
    {
        var result = await Capture($"""
            <CrImage Id="Frame" WidthSizePolicy="CoverChildren" HeightSizePolicy="CoverChildren" ImagePath="GUI/Images/red.png"><Children>
              <Widget {Fixed} SuggestedWidth="30" SuggestedHeight="20"/>
            </Children></CrImage>
            """);
        var bounds = Assert.Single(result.Layout.KeyBounds, b => b.ExpandedPath.EndsWith("CrImage[Id=Frame]"));
        Assert.Equal((30, 20), (bounds.Width, bounds.Height));
        AssertColor(Red, result, 28, 18);
    }

    [Theory]
    [InlineData("GUI/Images/absent.png", "does not exist")]
    [InlineData("GUI/Images/damaged.png", "could not be read")]
    [InlineData("GUI/Images/bitmap.png", "not a PNG or JPG")]
    [InlineData("../outside.png", "leaves the directory")]
    [InlineData("GUI/../../outside.png", "leaves the directory")]
    [InlineData("/outside.png", "must be relative")]
    [InlineData("C:/outside.png", "must be relative")]
    [InlineData("https://example.com/outside.png", "must be relative")]
    public async Task AnUnusableFileKeepsThePlaceholderAndIsNamed(string path, string reason)
    {
        var result = await Capture($"""<CrImage {Fixed} SuggestedWidth="100" SuggestedHeight="50" ImagePath="{path}"/>""");
        Assert.Equal(RenderCompletionStatus.Partial, result.CompletionStatus);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains($"'{path}'") && d.Message.Contains(reason));
        AssertPlaceholder(result);
    }

    [Fact]
    public async Task AnUnsetBindingKeepsThePlaceholder()
    {
        var result = await Capture($"""<CrImage {Fixed} SuggestedWidth="100" SuggestedHeight="50" ImagePath="@Background"/>""");
        AssertPlaceholder(result);
        Assert.Contains(result.Diagnostics, d => d.Message.EndsWith("Unknown widget rendered as a visible placeholder."));
        Assert.DoesNotContain(result.Diagnostics, d => d.Message.Contains("image."));
    }

    [Fact]
    public async Task SeveralPathsAreNotGuessedBetween()
    {
        var result = await Capture($"""<CrImage {Fixed} SuggestedWidth="100" SuggestedHeight="50" Normal="GUI/Images/red.png" Hover="GUI/Images/blue.JPG"/>""");
        AssertPlaceholder(result);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("several image paths (Hover, Normal)"));
    }

    [Fact]
    public async Task StandardWidgetsIgnoreImagePaths()
    {
        var result = await Capture($"""<Widget {Fixed} SuggestedWidth="100" SuggestedHeight="50" ImagePath="GUI/Images/red.png"/>""");
        AssertColor((0, 0, 0), result, 50, 25);
        Assert.Equal(RenderCompletionStatus.Complete, result.CompletionStatus);
    }

    private async Task<CapturedPreview> Capture(string content, Func<PreviewScenario, PreviewScenario>? change = null)
    {
        File.WriteAllText(Path.Combine(Module, "GUI", "Prefabs", "Screen.xml"),
            $"""<Prefab><Window><Widget {Fixed} SuggestedWidth="100" SuggestedHeight="100"><Children>{content}</Children></Widget></Window></Prefab>""");
        var scenario = new PreviewScenario
        {
            Id = "loose-image", PrefabIdentity = "modules/ledger/gui/prefabs/screen.xml", Scene = "s", DataState = "d",
            CaptureProfile = new("loose-image", 100, 100) { Background = "#000000" }
        };
        using var capture = new BannerlordPreviewCapture(Install, modules: [Module]);
        return await capture.CaptureAsync(change?.Invoke(scenario) ?? scenario, VisualRegressionMode.Full, TestContext.Current.CancellationToken);
    }

    private static void AssertUses(CapturedPreview result, string file)
    {
        Assert.Equal(RenderCompletionStatus.Partial, result.CompletionStatus);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains($"Code Widget 'CrImage' uses the image file '{file}'"));
        Assert.DoesNotContain(result.Diagnostics, d => d.Message.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertPlaceholder(CapturedPreview result)
    {
        Assert.Contains(result.Diagnostics, d => d.Message == "Widget 'CrImage' is not implemented exactly. Rendering a generic placeholder.");
        AssertColor((40, 22, 0), result, 60, 40);
    }

    private static void AssertColor((int R, int G, int B) expected, CapturedPreview result, int x, int y)
    {
        var image = result.Pixels!;
        var offset = (y * image.Width + x) * 3;
        var actual = (image.Pixels[offset], image.Pixels[offset + 1], image.Pixels[offset + 2]);
        Assert.True(Math.Abs(expected.R - actual.Item1) <= 3 && Math.Abs(expected.G - actual.Item2) <= 3 && Math.Abs(expected.B - actual.Item3) <= 3,
            $"Expected {expected} at {x},{y}, found {actual}.");
    }
}
