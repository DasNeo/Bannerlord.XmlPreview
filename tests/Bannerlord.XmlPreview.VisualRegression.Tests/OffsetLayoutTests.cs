using Bannerlord.XmlPreview.Behaviors.Bannerlord;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.Services;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

/// <summary>Expected values follow the game's SliderWidget, FillBar*Widget and ScrollablePanel layout code.</summary>
public sealed class OffsetLayoutTests
{
    [Theory]
    [InlineData("Horizontal", 0, 0)]
    [InlineData("Horizontal", 40, 129.6)]
    [InlineData("Horizontal", 100, 324)]
    [InlineData("Vertical", 40, 129.6)]
    public void SliderHandleIgnoresArtworkThatOverflowsTheSlider(string axis, double value, double expected)
    {
        var vertical = axis == "Vertical";
        (string, string)[] Size(double length, double breadth) => [("SuggestedWidth", Text(vertical ? breadth : length)), ("SuggestedHeight", Text(vertical ? length : breadth))];
        var slider = new WidgetNode("SliderWidget", Attributes("Widget > SliderWidget", [.. Size(338, 42), ("AlignmentAxis", axis),
            ("Handle", "handle"), ("Filler", "filler"), ("MinValueFloat", "0"), ("MaxValueFloat", "100"), ("ValueFloat", Text(value))]),
        [
            Node("Widget > SliderWidget > Widget[Id=filler]", [("Id", "filler"), .. Size(345, 35)]),
            Node("Widget > SliderWidget > Widget[Id=frame]", [("Id", "frame"), .. Size(400, 65), ("HorizontalAlignment", "Center"), ("VerticalAlignment", "Center")]),
            Node("Widget > SliderWidget > Widget[Id=handle]", [("Id", "handle"), .. Size(14, 38)])
        ]);
        var bounds = Render(Node("Widget", [("SuggestedWidth", "600"), ("SuggestedHeight", "600")], slider));
        var handle = bounds("[Id=handle]");
        Assert.Equal(expected, vertical ? handle.Y : handle.X, 3);
    }

    [Theory]
    [InlineData("FillBarWidget", "Left", "", 150, 0)]
    [InlineData("FillBarWidget", "Center", "", 150, 25)]
    [InlineData("FillBarWidget", "Right", "", 150, 50)]
    [InlineData("FillBarHorizontalWidget", "Left", "", 150, 50)]
    [InlineData("FillBarHorizontalWidget", "Left", "IsDirectionRightward", 150, 0)]
    public void HorizontalFillUsesTheBarWidthWhateverTheFillWidgetSize(string type, string alignment, string direction, double width, double x)
    {
        foreach (var suggested in new[] { "", "180" })
        {
            var bounds = RenderFill(type, "200", "12", [("SuggestedWidth", suggested), ("HorizontalAlignment", alignment)], direction, "0.75");
            Assert.Equal(width, bounds("[Id=fill]").Width, 3);
            Assert.Equal(x, bounds("[Id=fill]").X, 3);
        }
    }

    [Fact]
    public void FillKeepsItsMarginsAndAnEmptyBarStaysEmpty()
    {
        (string, string)[] margins = [("MarginLeft", "10"), ("MarginRight", "30")];
        var bounds = RenderFill("FillBarWidget", "200", "12", margins, "", "0.5");
        Assert.Equal(80, bounds("[Id=fill]").Width, 3);
        Assert.Equal(10, bounds("[Id=fill]").X, 3);
        Assert.Equal(0, RenderFill("FillBarWidget", "200", "12", margins, "", "0")("[Id=fill]").Width, 3);
    }

    [Theory]
    [InlineData("IsDirectionUpward", 50)]
    [InlineData("", 0)]
    public void VerticalFillUsesTheBarHeightAndDirection(string direction, double y)
    {
        var bounds = RenderFill("FillBarVerticalWidget", "12", "200", [("SuggestedHeight", "60")], direction, "0.75");
        Assert.Equal(150, bounds("[Id=fill]").Height, 3);
        Assert.Equal(y, bounds("[Id=fill]").Y, 3);
    }

    [Theory]
    [InlineData(2, true, 0, 60)]      // Both sections fit: each header sits on its spacer.
    [InlineData(20, true, 0, 180)]    // The second section starts below the viewport: its header is pinned to the bottom.
    [InlineData(2, false, 0, 0)]      // An irrelevant first header is ignored and leaves no space.
    public void FixedHeadersFollowTheirSpacersInsideTheViewport(int rows, bool firstIsRelevant, double first, double second)
    {
        var bounds = RenderFixedHeaders(rows, firstIsRelevant, isVisible: true);
        Assert.Equal(first, bounds("ScrollablePanel > Widget[Id=first]").Y, 0);
        Assert.Equal(second, bounds("ScrollablePanel > Widget[Id=second]").Y, 0);
    }

    [Fact]
    public void FixedHeadersLeaveAHiddenPanelWithoutLayout() =>
        Assert.Equal(0, RenderFixedHeaders(2, firstIsRelevant: true, isVisible: false)("[Id=list]").Height);

    private static Func<string, WidgetBounds> RenderFixedHeaders(int rows, bool firstIsRelevant, bool isVisible)
    {
        const string panel = "Widget > ScrollablePanel", list = panel + " > Widget[Id=clip] > ListPanel[Id=list]";
        PrefabNode Spacer(string id) => new ScrollablePanelFixedHeaderWidgetNode(Attributes(list + $" > ScrollablePanelFixedHeaderWidget[Id={id}Spacer]",
            [("Id", id + "Spacer"), ("SuggestedWidth", "100"), ("SuggestedHeight", ""), ("HeaderHeight", "20"), ("AdditionalBottomOffset", id == "second" ? "20" : "0"), ("FixedHeader", $"..\\..\\..\\{id}"), ("IsRelevant", id == "first" && !firstIsRelevant ? "false" : "true")]), []);
        PrefabNode Header(string id) => Node(panel + $" > Widget[Id={id}]", [("Id", id), ("SuggestedWidth", "100"), ("SuggestedHeight", "20")]);
        var height = firstIsRelevant ? Text(rows * 20) : "0.01";
        var content = new ListPanelNode(Attributes(list, [("Id", "list"), ("SuggestedWidth", ""), ("SuggestedHeight", ""), ("WidthSizePolicy", "CoverChildren"), ("HeightSizePolicy", "CoverChildren"), ("StackLayout.LayoutMethod", "VerticalTopToBottom")]),
        [
            Spacer("first"), Node(list + " > Widget[Id=rows]", [("Id", "rows"), ("SuggestedWidth", "100"), ("SuggestedHeight", height)]),
            Spacer("second"), Node(list + " > Widget[Id=tail]", [("Id", "tail"), ("SuggestedWidth", "100"), ("SuggestedHeight", "40")])
        ]);
        var scroll = new WidgetNode("ScrollablePanel", Attributes(panel, [("SuggestedWidth", "100"), ("SuggestedHeight", "200"), ("IsVisible", isVisible ? "true" : "false"),
            ("ClipRect", "clip"), ("InnerPanel", "clip\\list"), ("VerticalScrollbar", "..\\bar")]),
        [
            Node(panel + " > Widget[Id=clip]", [("Id", "clip"), ("SuggestedWidth", "100"), ("SuggestedHeight", "200")], content),
            Header("first"), Header("second")
        ]);
        var bar = new WidgetNode("ScrollbarWidget", Attributes("Widget > ScrollbarWidget[Id=bar]", [("Id", "bar"), ("SuggestedWidth", "10"), ("SuggestedHeight", "200"), ("AlignmentAxis", "Vertical")]), []);
        return Render(Node("Widget", [("SuggestedWidth", "200"), ("SuggestedHeight", "200")], scroll, bar), panel + ":HorizontalScrollbar", "Widget > ScrollbarWidget[Id=bar]:Handle");
    }

    [Theory]
    [InlineData("Vertical", 6, 0)]
    [InlineData("Horizontal", 0, 6)]
    public void ScrollbarHandleIsCenteredAcrossTheBar(string axis, double x, double y)
    {
        const string path = "Widget > ScrollbarWidget";
        var (width, height) = axis == "Vertical" ? ("20", "200") : ("200", "20");
        var bar = new WidgetNode("ScrollbarWidget", Attributes(path, [("SuggestedWidth", width), ("SuggestedHeight", height), ("AlignmentAxis", axis), ("Handle", "handle"), ("MaxValue", "100")]),
            [Node(path + " > Widget[Id=handle]", [("Id", "handle"), ("SuggestedWidth", "8"), ("SuggestedHeight", "8")])]);
        var handle = Render(Node("Widget", [("SuggestedWidth", "300"), ("SuggestedHeight", "300")], bar))("[Id=handle]");
        Assert.Equal((x, y), (handle.X, handle.Y));
    }

    [Fact]
    public void UnresolvedFixedHeaderIsReported()
    {
        var spacer = new ScrollablePanelFixedHeaderWidgetNode(Attributes("Widget > ScrollablePanelFixedHeaderWidget", [("HeaderHeight", "20"), ("FixedHeader", "missing")]), []);
        var diagnostics = new PreviewDiagnostics();
        new WidgetReferenceResolver().Resolve(Node("Widget", [], spacer), diagnostics);
        Assert.Contains(diagnostics.Messages, m => m.Contains("FixedHeader=\"missing\"", StringComparison.Ordinal));
    }

    private static Func<string, WidgetBounds> RenderFill(string type, string width, string height, (string, string)[] fill, string direction, string amount)
    {
        var path = "Widget > " + type;
        var bar = new WidgetNode(type, Attributes(path, [("SuggestedWidth", width), ("SuggestedHeight", height), ("FillWidget", "fill"),
            ("MaxAmountAsFloat", "1"), ("InitialAmountAsFloat", amount), .. direction.Length == 0 ? Array.Empty<(string, string)>() : [(direction, "true")]]),
            [Node(path + " > Widget[Id=fill]", [("Id", "fill"), .. fill])]);
        return Render(Node("Widget", [("SuggestedWidth", "300"), ("SuggestedHeight", "300")], bar));
    }

    private static Func<string, WidgetBounds> Render(PrefabNode root, params string[] omitted)
    {
        IReadOnlyList<WidgetBounds> bounds = [];
        SnapshotCaptureTests.Sta(() =>
        {
            var document = new PrefabDocument("fixture.xml", root, new Dictionary<string, string>(), new HashSet<string>(),
                PrefabWidgetPropertyMap.Empty, new WidgetReferenceResolver().Resolve(root, new PreviewDiagnostics()));
            var diagnostics = new PreviewDiagnostics();
            SnapshotCaptureTests.Renderer(new SnapshotCaptureTests.EmptyData(), new BannerlordBehaviorRuleProvider()).Render(document, diagnostics,
                new RegressionRenderOptions("fixture.xml", new Dictionary<string, string>(), new Dictionary<string, IReadOnlyDictionary<string, string>>(), [])
                { OptionalConnectionExplanations = omitted.ToDictionary(key => key, _ => "Not part of this fixture.") });
            bounds = diagnostics.Layout!.KeyBounds;
            return 0;
        });
        return suffix => Assert.Single(bounds, b => b.ExpandedPath.EndsWith(suffix, StringComparison.Ordinal));
    }

    private static string Text(double value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static WidgetNode Node(string path, (string, string)[] values, params PrefabNode[] children) => new(Attributes(path, values), children);
    private static Dictionary<string, string> Attributes(string path, (string Key, string Value)[] values)
    {
        var attributes = new Dictionary<string, string> { ["Debug.WidgetPath"] = path, ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed",
            ["SuggestedWidth"] = "20", ["SuggestedHeight"] = "10" };
        foreach (var (key, value) in values) { if (value.Length == 0) attributes.Remove(key); else attributes[key] = value; }
        return attributes;
    }
}
