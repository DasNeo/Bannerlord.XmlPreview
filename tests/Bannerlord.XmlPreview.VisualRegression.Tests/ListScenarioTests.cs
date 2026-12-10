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

/// <summary>Preview Scenario lists: generated rows in scroll viewports, per-item binding diagnostics and row states.</summary>
public sealed class ListScenarioTests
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
            var items = Enumerable.Range(0, rows).Select(i => Item("r" + i)).ToArray();
            var (root, _) = Render(ScrollXml, document => new() { [PathOf(document, "List")] = items },
                optional: new() { ["Window > Widget > ScrollablePanel[Id=Scroll]:HorizontalScrollbar"] = "Vertical list." });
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
        });
    }

    private const string LedgerXml = """
        <Prefab><Constants/><Window>
          <Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="200" SuggestedHeight="200"><Children>
            <TextWidget Id="Title" Text="@Title" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="100" SuggestedHeight="10"/>
            <ListPanel Id="Estates" DataSource="{Estates}" WidthSizePolicy="Fixed" HeightSizePolicy="CoverChildren" SuggestedWidth="200" StackLayout.LayoutMethod="VerticalBottomToTop" PositionYOffset="20">
              <ItemTemplate>
                <ListPanel Id="Row" WidthSizePolicy="Fixed" HeightSizePolicy="CoverChildren" SuggestedWidth="200" StackLayout.LayoutMethod="HorizontalLeftToRight"><Children>
                  <TextWidget Id="Name" Text="@Name" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="80" SuggestedHeight="10"/>
                  <TextWidget Id="Income" Text="@IncomeText" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="40" SuggestedHeight="10"/>
                  <ListPanel Id="Crops" DataSource="{Crops}" WidthSizePolicy="CoverChildren" HeightSizePolicy="Fixed" SuggestedHeight="10" StackLayout.LayoutMethod="HorizontalLeftToRight">
                    <ItemTemplate>
                      <TextWidget Id="Crop" Text="@CropName" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="20" SuggestedHeight="10"/>
                    </ItemTemplate>
                  </ListPanel>
                </Children></ListPanel>
              </ItemTemplate>
            </ListPanel>
          </Children></Widget>
        </Window></Prefab>
        """;

    [Fact]
    public void CompleteListItemsReportNoBindingDiagnostics()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (_, diagnostics) = Render(LedgerXml, document => new()
            {
                [PathOf(document, "Estates")] = [Item("e1", ("Name", "Ryibelet"), ("IncomeText", "842")), Item("e2", ("Name", "Hertogeac"), ("IncomeText", "120"))],
                [PathOf(document, "Crops")] = [Item("c1", ("CropName", "Wheat"))]
            }, bindings: new() { ["Title"] = "Ledger" });
            Assert.DoesNotContain(diagnostics.Messages, m => m.Contains("Binding '@", StringComparison.Ordinal) || m.Contains("List item field", StringComparison.Ordinal));
            return 0;
        });
    }

    [Fact]
    public void MissingAndMisspelledItemFieldsAreReportedPerItem()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            const string estates = "Window > Widget > ListPanel[Id=Estates]";
            var (root, diagnostics) = Render(LedgerXml, document => new()
            {
                [PathOf(document, "Estates")] =
                [
                    Item("e1", ("Name", "Ryibelet"), ("IncomeText", "842")),
                    Item("e2", ("Name", "Hertogeac")),
                    Item("e3", ("Name", "Akkalat"), ("IncomeTxt", "2315"))
                ],
                [PathOf(document, "Crops")] = [Item("c1")]
            });
            var reported = diagnostics.Messages.Where(m => m.Contains("Binding '@", StringComparison.Ordinal) || m.Contains("List item field", StringComparison.Ordinal)).ToArray();
            var nested = $"{estates} > ItemTemplate[Key={{0}}] > ListPanel[Id=Row] > ListPanel[Id=Crops] > ItemTemplate[Key=c1]: Binding '@CropName' had no list item value. Preview generated 'Crop Name'.";
            Assert.Equal(new[]
            {
                "Binding '@Title' had no mock value. Preview generated ''.",
                string.Format(nested, "e1"),
                $"{estates} > ItemTemplate[Key=e2]: Binding '@IncomeText' had no list item value. Preview generated 'Income'.",
                string.Format(nested, "e2"),
                $"{estates} > ItemTemplate[Key=e3]: Binding '@IncomeText' had no list item value. Preview generated 'Income'.",
                $"{estates} > ItemTemplate[Key=e3]: List item field 'IncomeTxt' matches no binding in the item template or anywhere in the prefab.",
                string.Format(nested, "e3"),
            }, reported);
            // Rows still render their generated text, so the report matches what is drawn.
            Assert.Contains(Elements(root).OfType<System.Windows.Controls.TextBlock>(), t => t.Text == "Income");
            return 0;
        });
    }

    private const string Estates = "Window > Widget > ListPanel[Id=Estates]";
    private static Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>> LedgerRows(PrefabDocument document) => new()
    {
        [PathOf(document, "Estates")] = [Item("e1", ("Name", "A"), ("IncomeText", "1")), Item("e2", ("Name", "B"), ("IncomeText", "2")), Item("e3", ("Name", "C"), ("IncomeText", "3"))],
        [PathOf(document, "Crops")] = [Item("c1", ("CropName", "Wheat")), Item("c2", ("CropName", "Grapes"))]
    };
    private static Dictionary<string, IReadOnlyDictionary<string, string>> Hover(string selector) =>
        new() { [selector] = new Dictionary<string, string> { ["IsHovered"] = "true" } };
    private static string[] States(FrameworkElement root, string id) => Elements(root)
        .Where(e => PreviewElementDebugProperties.GetDebugInfo(e)?.GetAttributeDisplayValue("Id") == id)
        .Select(e => PreviewElementDebugProperties.GetPreviewState(e) ?? "Default").ToArray();

    private static IEnumerable<RenderWidgetSnapshot> Flatten(RenderWidgetSnapshot node) => new[] { node }.Concat(node.Children.SelectMany(Flatten));

    [Fact]
    public void KeyedSelectorPutsOnlyThatRowIntoTheState()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render(LedgerXml, LedgerRows, states: Hover(Estates + " > ItemTemplate[Key=e2] > ListPanel[Id=Row]"));
            Assert.Equal(new[] { "Default", "Hovered", "Default" }, States(root, "Row"));
            // The behavior inputs carry the state for that row only.
            var rows = Flatten(diagnostics.RenderStructure!.Root).Where(w => w.ExpandedPath.EndsWith("ListPanel[Id=Row]", StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { null, "true", null }, rows.Select(r => r.Properties.GetValueOrDefault("IsHovered")));
            return 0;
        });
    }

    [Fact]
    public void KeyedSelectorsNestForListsInsideLists()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, _) = Render(LedgerXml, LedgerRows, states: Hover(
                Estates + " > ItemTemplate[Key=e2] > ListPanel[Id=Row] > ListPanel[Id=Crops] > ItemTemplate[Key=c2] > TextWidget[Id=Crop]"));
            // Rows e1, e2, e3 each generate crops c1, c2.
            Assert.Equal(new[] { "Default", "Default", "Default", "Hovered", "Default", "Default" }, States(root, "Crop"));
            return 0;
        });
    }

    [Fact]
    public void SelectorWithoutKeyStillAppliesToEveryRow()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, _) = Render(LedgerXml, LedgerRows, states: Hover(Estates + " > ItemTemplate > ListPanel[Id=Row]"));
            Assert.Equal(new[] { "Hovered", "Hovered", "Hovered" }, States(root, "Row"));
            return 0;
        });
    }

    [Theory]
    [InlineData(Estates + " > ItemTemplate[Key=e9] > ListPanel[Id=Row]", "names row 'e9', which list '" + Estates + "' does not have. Available keys: e1, e2.")]
    [InlineData("Window > Widget > ListPanel[Id=Other] > ItemTemplate[Key=e1] > Widget", "Lists has no entry for that list")]
    [InlineData(Estates + " > ItemTemplate[Key=] > ListPanel[Id=Row]", "nonempty key")]
    public void UnknownRowKeysFailScenarioValidation(string selector, string message)
    {
        var scenario = new PreviewScenario
        {
            Id = "rows", PrefabIdentity = "modules/x/gui/prefabs/y.xml", CaptureProfile = new("p", 10, 10), Scene = "s", DataState = "d",
            Lists = new() { [Estates] = [new() { ["__key"] = "e1" }, new() { ["__key"] = "e2" }] },
            WidgetStates = new() { [selector] = new Dictionary<string, string> { ["IsHovered"] = "true" } }
        };
        var error = Assert.Throws<InvalidDataException>(() => ScenarioLoader.Validate(scenario));
        Assert.Contains(message, error.Message);
    }

    private static IReadOnlyDictionary<string, string> Item(string key, params (string Field, string Value)[] fields)
    {
        var item = new Dictionary<string, string> { ["__key"] = key };
        foreach (var (field, value) in fields) item[field] = value;
        return item;
    }

    private static string PathOf(PrefabDocument document, string id) =>
        Nodes(document.RootNode).Single(n => n.Attributes.GetValueOrDefault("Id") == id).Attributes[PrefabVisualTreeHelper.DebugWidgetPathAttributeName];

    internal static (FrameworkElement Root, PreviewDiagnostics Diagnostics) Render(string xml,
        Func<PrefabDocument, Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>>> lists,
        Dictionary<string, string>? bindings = null, Dictionary<string, string>? optional = null,
        Dictionary<string, IReadOnlyDictionary<string, string>>? states = null)
    {
        var directory = Path.Combine(Path.GetTempPath(), "list-scenario-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "Root.xml");
            File.WriteAllText(path, xml);
            var assets = new NoAssets();
            var metrics = new BannerlordBrushMetricsProvider(assets);
            var loader = new PrefabLoader(assets, metrics, new NoReferences(), new NoProperties(), new WidgetReferenceResolver(), new BannerlordWidgetNodeFactory(new NoReflection()));
            var document = loader.Load(path, new PreviewDiagnostics());
            var renderer = new PrefabRenderer(assets, metrics, new BannerlordBrushOverlayFeatureHandler(), new SnapshotCaptureTests.EmptyData(),
                new BannerlordRootLayoutHints(), new BannerlordWidgetTextSourceProvider(), new BannerlordWidgetDebugMetadataProvider(), new BannerlordBehaviorRuleProvider());
            var diagnostics = new PreviewDiagnostics();
            var root = renderer.Render(document, diagnostics, new RegressionRenderOptions("fixture.xml", bindings ?? [],
                states ?? new Dictionary<string, IReadOnlyDictionary<string, string>>(), [])
            {
                PreviewSize = new Size(200, 200),
                Lists = lists(document),
                OptionalConnectionExplanations = optional ?? []
            });
            root.Measure(new Size(200, 200)); root.Arrange(new Rect(0, 0, 200, 200)); root.UpdateLayout();
            return (root, diagnostics);
        }
        finally { Directory.Delete(directory, true); }
    }

    internal static FrameworkElement Single(DependencyObject root, string id) =>
        Assert.Single(Elements(root), e => PreviewElementDebugProperties.GetDebugInfo(e)?.GetAttributeDisplayValue("Id") == id);
    private static IEnumerable<PrefabNode> Nodes(PrefabNode node) { yield return node; foreach (var child in node.Children.SelectMany(Nodes)) yield return child; }
    internal static IEnumerable<FrameworkElement> Elements(DependencyObject root)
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
