using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Bannerlord.XmlPreview.Behaviors.Bannerlord;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Assets;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.Services;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

/// <summary>Expected values follow the game's Widget, StackLayout and Text code.</summary>
public sealed class OverflowAndWrappingTests
{
    private const string Red = "#FF0000FF", Green = "#00FF00FF";

    [Theory]
    [InlineData("HorizontalLeftToRight", false, 30, true)]
    [InlineData("HorizontalLeftToRight", true, 30, false)]
    [InlineData("VerticalTopToBottom", false, 30, true)]
    [InlineData("VerticalTopToBottom", true, 30, false)]
    [InlineData("HorizontalRightToLeft", false, -20, true)]
    [InlineData("VerticalBottomToTop", false, -20, true)]
    [InlineData("HorizontalCentered", false, 20, true)]
    public void OverflowIsDrawnUnlessTheListClips(string method, bool clip, int secondStart, bool drawn)
    {
        // Two 30-long children in a 40-long list that starts at 20.
        var horizontal = method.StartsWith("Horizontal", StringComparison.Ordinal);
        var (bounds, pixel) = Render(method, clip, Box("first", 30, 10, Red, horizontal), Box("second", 30, 10, Green, horizontal));
        var list = bounds("[Id=list]");
        Assert.Equal((40d, 10d), horizontal ? (list.Width, list.Height) : (list.Height, list.Width));
        var second = bounds("[Id=second]");
        Assert.Equal(20 + secondStart, horizontal ? second.X : second.Y, 3);
        Assert.Equal(30, horizontal ? second.Width : second.Height, 3);

        var outside = secondStart < 0 ? 15 : 20 + 40 + 5;
        var color = pixel(horizontal ? outside : 25, horizontal ? 25 : outside);
        Assert.Equal(drawn ? (0, 255, 0) : (0, 0, 0), color);
    }

    [Theory]
    [InlineData("HorizontalLeftToRight")]
    [InlineData("VerticalTopToBottom")]
    public void AChildLargerThanTheListKeepsItsSizeOnBothAxes(string method)
    {
        var horizontal = method.StartsWith("Horizontal", StringComparison.Ordinal);
        var (bounds, pixel) = Render(method, false, Box("large", 60, 20, Red, horizontal));
        var large = bounds("[Id=large]");
        Assert.Equal((60d, 20d), horizontal ? (large.Width, large.Height) : (large.Height, large.Width));
        Assert.Equal((255, 0, 0), horizontal ? pixel(75, 35) : pixel(35, 75));
    }

    [Theory]
    [InlineData("Center", -5)]
    [InlineData("Bottom", -10)]
    [InlineData("Top", 0)]
    public void CrossAxisOverflowFollowsTheChildAlignment(string alignment, double offset)
    {
        var child = Box("large", 30, 20, Red, true, ("VerticalAlignment", alignment));
        var (bounds, _) = Render("HorizontalLeftToRight", false, child);
        Assert.Equal(20 + offset, bounds("[Id=large]").Y, 3);
    }

    [Fact]
    public void AListThatCoversItsChildrenStillGrowsWithThem()
    {
        var (bounds, _) = Render("HorizontalLeftToRight", false, true, Box("first", 30, 10, Red, true), Box("second", 30, 10, Green, true));
        Assert.Equal(60, bounds("[Id=list]").Width, 3);
    }

    [Fact]
    public void CoverChildrenTextWrapsAtItsMaxWidthInsteadOfItsParentsWidth()
    {
        double Height(string parentWidth) => SnapshotCaptureTests.Sta(() =>
        {
            var text = new TextWidgetNode(Attributes("Widget > TextWidget[Id=text]", [("Id", "text"), ("WidthSizePolicy", "CoverChildren"),
                ("HeightSizePolicy", "CoverChildren"), ("MaxWidth", "300"), ("Text", "aaaa bbbb cccc")]), []);
            var root = new WidgetNode(Attributes("Widget", [("SuggestedWidth", parentWidth), ("SuggestedHeight", "100")]), [text]);
            var document = new PrefabDocument("fixture.xml", root, new Dictionary<string, string>(), new HashSet<string>(),
                PrefabWidgetPropertyMap.Empty, new WidgetReferenceResolver().Resolve(root, new PreviewDiagnostics()));
            var diagnostics = new PreviewDiagnostics();
            SnapshotCaptureTests.Renderer(new SnapshotCaptureTests.EmptyData(), new BannerlordBehaviorRuleProvider()).Render(document, diagnostics,
                new RegressionRenderOptions("fixture.xml", new Dictionary<string, string>(), new Dictionary<string, IReadOnlyDictionary<string, string>>(), []));
            return Assert.Single(diagnostics.Layout!.KeyBounds, b => b.ExpandedPath.EndsWith("[Id=text]", StringComparison.Ordinal)).Height;
        });
        Assert.Equal(Height("300"), Height("20"));
    }

    // Every glyph is one unit wide and high, so columns and rows can be read back from the drawn pixels.
    [Theory]
    [InlineData("aa bbb", 5, "aa |bbb")]
    [InlineData("aaa bb", 3, "aaa |bb")]             // The trailing space may pass the edge.
    [InlineData("aa bb cc", 5, "aa bb |cc")]
    [InlineData("abcdefg", 4, "abc-|defg")]          // The hyphen has to fit, so d moves down.
    [InlineData("a bcdefgh", 5, "a bc-|defgh")]      // Too long for any line: split where the line ends.
    [InlineData("abc-defg", 4, "abc-|defg")]         // No second hyphen next to an existing one.
    [InlineData("aa\nbb", 9, "aa|bb")]
    [InlineData("a\n\nb", 9, "a||b")]
    [InlineData("aa\u00A0bb", 4, "aa\u00A0-|bb")]    // A non-breaking space is not a break point.
    [InlineData("aa\u200Bbbb", 4, "aa|bbb")]
    [InlineData("ab", 1, "a|b")]                     // No room for a hyphen.
    [InlineData("", 5, "")]
    public void LinesBreakLikeTheGame(string text, double width, string expected) => AssertLines(text, width, TextWrapping.Wrap, expected);

    [Fact]
    public void NoWrapKeepsOneLinePerExplicitBreak() => AssertLines("aa bbb\ncc", 4, TextWrapping.NoWrap, "aa bbb|cc");

    private static void AssertLines(string text, double width, TextWrapping wrapping, string expected) => SnapshotCaptureTests.Sta(() =>
    {
        var atlas = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 255, 255, 255, 255 }, 4);
        atlas.Freeze();
        // Spaces have no ink, like the game's fonts; every other character draws a full cell.
        var glyphs = "abcdefgh- \u00A0".ToDictionary(c => (int)c, c => new BitmapFontGlyph(c, 0, 0, c is ' ' or '\u00A0' ? 0 : 1, 1, 1, 0, 0));
        var block = new BitmapFontTextBlock
        {
            BitmapFont = new BitmapFontDefinition("fixture", 1, 1, 0.5, atlas, glyphs, new Dictionary<(int, int), double>()),
            StyleSource = new TextBlock { Text = text, FontSize = 1, Foreground = Brushes.White, TextWrapping = wrapping }
        };
        var lines = expected.Split('|');
        block.Measure(new Size(width, 100));
        Assert.Equal(lines.Length, block.DesiredSize.Height);
        Assert.Equal(Math.Min(width, lines.Max(l => l.Length)), block.DesiredSize.Width);

        block.HorizontalAlignment = HorizontalAlignment.Left;
        block.VerticalAlignment = VerticalAlignment.Top;
        var host = new Canvas { Width = 12, Height = 6 };
        host.Children.Add(new Border { Width = width, Height = 6, Child = block });
        var pixels = WpfPreviewCapture.Capture(host, new("lines", 12, 6, Background: "#000000")).Pixels;
        for (var row = 0; row < 6; row++)
            for (var column = 0; column < width; column++)
            {
                var ink = row < lines.Length && column < lines[row].Length && lines[row][column] is not (' ' or '\u00A0');
                Assert.True(ink == pixels[(row * 12 + column) * 3] > 127, $"Unexpected ink at row {row}, column {column} for '{expected}'.");
            }
        return 0;
    });

    private static WidgetNode Box(string id, double length, double breadth, string color, bool horizontal, params (string, string)[] extra) =>
        new(Attributes($"Widget > ListPanel[Id=list] > Widget[Id={id}]", [("Id", id), ("Color", color),
            ("SuggestedWidth", Text(horizontal ? length : breadth)), ("SuggestedHeight", Text(horizontal ? breadth : length)), .. extra]), []);

    private static (Func<string, WidgetBounds> Bounds, Func<int, int, (int, int, int)> Pixel) Render(string method, bool clip, params PrefabNode[] children) =>
        Render(method, clip, false, children);

    private static (Func<string, WidgetBounds> Bounds, Func<int, int, (int, int, int)> Pixel) Render(string method, bool clip, bool cover, params PrefabNode[] children)
    {
        var horizontal = method.StartsWith("Horizontal", StringComparison.Ordinal);
        var policy = cover ? "CoverChildren" : "Fixed";
        var list = new ListPanelNode(Attributes("Widget > ListPanel[Id=list]", [("Id", "list"), ("StackLayout.LayoutMethod", method),
            ("WidthSizePolicy", policy), ("HeightSizePolicy", policy), ("MarginLeft", "20"), ("MarginTop", "20"), ("ClipContents", clip ? "true" : "false"),
            ("SuggestedWidth", cover ? "0" : horizontal ? "40" : "10"), ("SuggestedHeight", cover ? "0" : horizontal ? "10" : "40")]), children);
        var root = new WidgetNode(Attributes("Widget", [("SuggestedWidth", "100"), ("SuggestedHeight", "100")]), [list]);
        IReadOnlyList<WidgetBounds> bounds = [];
        byte[] pixels = [];
        SnapshotCaptureTests.Sta(() =>
        {
            var document = new PrefabDocument("fixture.xml", root, new Dictionary<string, string>(), new HashSet<string>(),
                PrefabWidgetPropertyMap.Empty, new WidgetReferenceResolver().Resolve(root, new PreviewDiagnostics()));
            var diagnostics = new PreviewDiagnostics();
            var element = SnapshotCaptureTests.Renderer(new SnapshotCaptureTests.EmptyData(), new BannerlordBehaviorRuleProvider()).Render(document, diagnostics,
                new RegressionRenderOptions("fixture.xml", new Dictionary<string, string>(), new Dictionary<string, IReadOnlyDictionary<string, string>>(), []));
            bounds = diagnostics.Layout!.KeyBounds;
            pixels = WpfPreviewCapture.Capture(element, new("overflow", 100, 100, Background: "#000000")).Pixels;
            return 0;
        });
        return (suffix => Assert.Single(bounds, b => b.ExpandedPath.EndsWith(suffix, StringComparison.Ordinal)),
            (x, y) => { var i = (y * 100 + x) * 3; return (pixels[i], pixels[i + 1], pixels[i + 2]); });
    }

    private static string Text(double value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static Dictionary<string, string> Attributes(string path, (string Key, string Value)[] values)
    {
        var attributes = new Dictionary<string, string> { ["Debug.WidgetPath"] = path, ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed" };
        foreach (var (key, value) in values) attributes[key] = value;
        return attributes;
    }
}
