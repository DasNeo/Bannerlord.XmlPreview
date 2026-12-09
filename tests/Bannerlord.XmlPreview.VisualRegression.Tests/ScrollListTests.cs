using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;
using Bannerlord.XmlPreview.Adapters.Bannerlord;
using Bannerlord.XmlPreview.Core.Abstractions;
using Bannerlord.XmlPreview.Behaviors.Bannerlord;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Assets;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.Services;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

/// <summary>Scrollable panels whose inner content comes only from generated list rows.</summary>
public sealed class ScrollListTests
{
    // Viewport 100 px; each row is 16 px plus a 4 px bottom margin.
    private const string ScrollXml = """
        <Prefab><Constants/><Window>
          <Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="200" SuggestedHeight="200"><Children>
            <ScrollablePanel Id="Scroll" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="180" SuggestedHeight="100"
              AutoHideScrollBars="true" ClipRect="Clip" InnerPanel="Clip\List" VerticalScrollbar="..\Bar\Scrollbar"><Children>
              <Widget Id="Clip" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" ClipContents="true"><Children>
                <ListPanel Id="List" DataSource="{Items}" WidthSizePolicy="StretchToParent" HeightSizePolicy="CoverChildren" StackLayout.LayoutMethod="VerticalBottomToTop">
                  <ItemTemplate>
                    <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="16" MarginBottom="4"/>
                  </ItemTemplate>
                </ListPanel>
              </Children></Widget>
            </Children></ScrollablePanel>
            <Widget Id="Bar" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="10" SuggestedHeight="100" HorizontalAlignment="Right"><Children>
              <ScrollbarWidget Id="Scrollbar" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" AlignmentAxis="Vertical" Handle="Handle" MinValue="0" MaxValue="100"><Children>
                <Widget Id="Handle" WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="10" VerticalAlignment="Top"/>
              </Children></ScrollbarWidget>
            </Children></Widget>
          </Children></Widget>
        </Window></Prefab>
        """;

    [Theory]
    [InlineData(8, true, 62.5)]   // 160 px of rows in a 100 px viewport: handle = 100 * 100 / 160.
    [InlineData(5, false, 0)]     // 100 px exactly fits: auto-hide.
    [InlineData(3, false, 0)]
    public void GeneratedRowsDecideScrollbarVisibilityAndHandleSize(int rows, bool visible, double handleHeight)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var directory = Path.Combine(Path.GetTempPath(), "scroll-list-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, "Root.xml");
                File.WriteAllText(path, ScrollXml);
                var assets = new NoAssets();
                var metrics = new BannerlordBrushMetricsProvider(assets);
                var loader = new PrefabLoader(assets, metrics, new NoReferences(), new NoProperties(), new WidgetReferenceResolver(), new BannerlordWidgetNodeFactory(new NoReflection()));
                var document = loader.Load(path, new PreviewDiagnostics());
                var list = Nodes(document.RootNode).Single(n => n.Attributes.GetValueOrDefault("Id") == "List");
                var items = Enumerable.Range(0, rows).Select(i => (IReadOnlyDictionary<string, string>)new Dictionary<string, string> { ["__key"] = "r" + i }).ToArray();
                var renderer = new PrefabRenderer(assets, metrics, new BannerlordBrushOverlayFeatureHandler(), new SnapshotCaptureTests.EmptyData(),
                    new BannerlordRootLayoutHints(), new BannerlordWidgetTextSourceProvider(), new BannerlordWidgetDebugMetadataProvider(), new BannerlordBehaviorRuleProvider());
                var diagnostics = new PreviewDiagnostics();
                var root = renderer.Render(document, diagnostics, new RegressionRenderOptions("fixture.xml", new Dictionary<string, string>(),
                    new Dictionary<string, IReadOnlyDictionary<string, string>>(), [])
                {
                    PreviewSize = new Size(200, 200),
                    Lists = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>> { [list.Attributes[PrefabVisualTreeHelper.DebugWidgetPathAttributeName]] = items },
                    OptionalConnectionExplanations = new Dictionary<string, string> { ["Window > Widget > ScrollablePanel[Id=Scroll]:HorizontalScrollbar"] = "Vertical list." }
                });
                root.Measure(new Size(200, 200)); root.Arrange(new Rect(0, 0, 200, 200)); root.UpdateLayout();
                var scrollbar = Single(root, "Scrollbar");
                Assert.Equal(visible ? Visibility.Visible : Visibility.Collapsed, scrollbar.Visibility);
                if (visible)
                {
                    var handle = Single(root, "Handle");
                    Assert.Equal(Visibility.Visible, handle.Visibility);
                    Assert.Equal(handleHeight, handle.ActualHeight, 1);
                    Assert.Equal(0, handle.TranslatePoint(new Point(), scrollbar).Y, 1);
                }
                return 0;
            }
            finally { Directory.Delete(directory, true); }
        });
    }

    private static FrameworkElement Single(DependencyObject root, string id) =>
        Assert.Single(Elements(root), e => PreviewElementDebugProperties.GetDebugInfo(e)?.GetAttributeDisplayValue("Id") == id);
    private static IEnumerable<PrefabNode> Nodes(PrefabNode node) { yield return node; foreach (var child in node.Children.SelectMany(Nodes)) yield return child; }
    private static IEnumerable<FrameworkElement> Elements(DependencyObject root)
    {
        if (root is FrameworkElement element) yield return element;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) foreach (var child in Elements(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    private sealed class NoReferences : IPrefabReferenceResolver
    {
        public PrefabReferenceResolveResult Resolve(string source, string name) => new(name, null, [], PrefabReferenceResolveKind.NotFound);
    }
    private sealed class NoProperties : IWidgetPropertyResolver
    {
        public PrefabWidgetPropertyMap Resolve(XElement root, PrefabWidgetReferenceMap map, PreviewDiagnostics diagnostics) => PrefabWidgetPropertyMap.Empty;
    }
    private sealed class NoReflection : IBannerlordWidgetReflectionService
    {
        public Task WarmUpAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public bool TryGetWidgetBaseType(out Type type) { type = typeof(object); return true; }
        public bool TryGetWidgetType(string name, out Type type) { type = typeof(object); return false; }
        public bool TryGetRenderKind(string name, out BannerlordWidgetRenderKind kind) { kind = BannerlordWidgetRenderKind.Widget; return true; }
    }
    private sealed class NoAssets : IAssetCatalog
    {
        public Task WarmUpAsync(CancellationToken token = default) => Task.CompletedTask;
        public Task WarmUpAssetsAsync(IReadOnlyCollection<string> brushes, IReadOnlyCollection<string> sprites, CancellationToken token = default) => Task.CompletedTask;
        public SpriteDefinition? FindSprite(string? name) => null;
        public BrushDefinition? FindBrush(string? name) => null;
        public ImageSource? GetSpriteImage(string? name) => null;
        public SpriteAssetResolution ResolveSpriteAsset(string? name) => new(name ?? "", SpriteAssetResolutionKind.Missing, null, null, null, null);
    }
}
