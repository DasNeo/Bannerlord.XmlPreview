using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Bannerlord.XmlPreview.Adapters.Bannerlord;
using Bannerlord.XmlPreview.Behaviors.Bannerlord;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Assets;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.Services;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

public sealed class ImageBehaviorTests
{
    [Theory]
    [InlineData("Widget", "1", 255)]
    [InlineData("Widget", "0.5", 204)]
    [InlineData("Widget", "0", 153)]
    [InlineData("ImageWidget", "1", 255)]
    [InlineData("ImageWidget", "0.5", 204)]
    [InlineData("MaskedTextureWidget", "1", 255)]
    [InlineData("ButtonWidget", "1", 255)]
    [InlineData("ButtonWidget", "0.5", 230)]
    [InlineData("ImageIdentifierWidget", "1", 255)]
    [InlineData("ImageIdentifierWidget", "0.5", 230)]
    public void TranslucentParentSpritePreservesIndependentChildAlpha(string type, string childAlpha, int expectedChild)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var child = new WidgetNode("Widget", new Dictionary<string, string>
            {
                [PrefabVisualTreeHelper.DebugWidgetPathAttributeName] = "Window > Parent > Child",
                ["Id"] = "child",
                ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed",
                ["SuggestedWidth"] = "10", ["SuggestedHeight"] = "4",
                ["Sprite"] = "source", ["AlphaFactor"] = childAlpha
            }, []);
            var parentAttributes = new Dictionary<string, string>
            {
                [PrefabVisualTreeHelper.DebugWidgetPathAttributeName] = "Window > Parent",
                ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed",
                ["SuggestedWidth"] = "40", ["SuggestedHeight"] = "20",
                ["Sprite"] = type == "ButtonWidget" ? "" : "source",
                ["Brush"] = type == "ButtonWidget" ? "translucent" : "",
                ["ImageId"] = "source", ["MaskSprite"] = "source",
                ["Brush.AlphaFactor"] = type == "ImageIdentifierWidget" ? "0.5" : "1",
                ["Color"] = "#000000FF", ["AlphaFactor"] = "0.4"
            };
            PrefabNode parent = type == "ButtonWidget"
                ? new ButtonWidgetNode(type, parentAttributes, [child])
                : new WidgetNode(type, parentAttributes, [child]);
            var (root, diagnostics) = Render(new Images(), parent, new Size(40, 20));
            foreach (var border in Elements(root).OfType<Border>()) border.CornerRadius = new CornerRadius(0);
            var pixels = WpfPreviewCapture.Capture(root, new("independent-alpha", 40, 20, Background: "#FFFFFF"));
            var childVisual = Elements(root).Single(e => PreviewElementDebugProperties.GetDebugInfo(e)?.GetAttributeDisplayValue("Id") == "child");
            var childPosition = childVisual.TransformToAncestor(root).Transform(new Point(1, 1));
            var childOffset = ((int)childPosition.Y * 40 + (int)childPosition.X) * 3;
            Assert.All(pixels.Pixels.Skip(childOffset).Take(3), value => Assert.InRange(value, expectedChild - 1, expectedChild + 1));
            var expectedBackdrop = type is "ButtonWidget" or "ImageIdentifierWidget" ? 204 : 153;
            Assert.All(pixels.Pixels.Skip((15 * 40 + 35) * 3).Take(3), value => Assert.InRange(value, expectedBackdrop - 1, expectedBackdrop + 1));
            Assert.All(Elements(root).OfType<Border>(), border => Assert.Equal(1, border.Opacity));
            Assert.Equal(type == "ImageIdentifierWidget" ? "0.2" : "0.4",
                diagnostics.RenderStructure!.Root.Children[0].Properties["Resolved.Opacity"]);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Fact]
    public void AlphaBoundsAreIdenticalForPremultipliedAndOtherPixelFormats()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var pixels = new byte[4 * 3 * 4];
            pixels[(1 * 4 + 1) * 4 + 3] = 128;
            pixels[(1 * 4 + 2) * 4 + 3] = 255;
            var source = BitmapSource.Create(4, 3, 96, 96, PixelFormats.Bgra32, null, pixels, 16);
            foreach (var format in new[] { PixelFormats.Bgra32, PixelFormats.Pbgra32, PixelFormats.Rgba64 })
            {
                var image = new FormatConvertedBitmap(source, format, null, 0);
                image.Freeze();
                var assets = new Images { SourceImage = image };
                var context = new PrefabRenderContext(new Dictionary<string, string>(), PrefabWidgetPropertyMap.Empty,
                    PrefabWidgetReferenceMap.Empty, new PreviewDiagnostics(), assets, new BannerlordBrushMetricsProvider(assets),
                    new BannerlordBrushOverlayFeatureHandler(), new BannerlordWidgetTextSourceProvider(), new BannerlordWidgetDebugMetadataProvider());
                Assert.Equal(new Rect(10, 10, 20, 10), context.ResolveSpriteSelectionRect("source", new Size(40, 30)));
                Assert.Equal(new Rect(0, 10, 40, 10), context.ResolveSpriteContentLayoutRect("source", new Size(40, 30)));
            }
            return 0;
        });
    }

    [Fact]
    public void TransparentBrushMarginDoesNotMoveChildren()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            // Only the middle row is opaque, so the brush starts with a transparent margin of a third of its height.
            var pixels = new byte[4 * 3 * 4];
            Array.Fill(pixels, (byte)255, 4 * 4, 4 * 4);
            var source = BitmapSource.Create(4, 3, 96, 96, PixelFormats.Bgra32, null, pixels, 16);
            source.Freeze();
            Dictionary<string, string> Attributes(string path, string width, string height) => new()
            {
                [PrefabVisualTreeHelper.DebugWidgetPathAttributeName] = path,
                ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed", ["SuggestedWidth"] = width, ["SuggestedHeight"] = height
            };
            var child = new WidgetNode(new Dictionary<string, string>(Attributes("Window > BrushWidget > Widget", "10", "4")) { ["Id"] = "child" }, []);
            var parent = new BrushWidgetNode(new Dictionary<string, string>(Attributes("Window > BrushWidget", "40", "30")) { ["Brush"] = "tinted|source||1|1" }, [child]);
            var (root, _) = Render(new Images { SourceImage = source }, parent, new Size(40, 30));
            var visual = Elements(root).Single(e => PreviewElementDebugProperties.GetDebugInfo(e)?.GetAttributeDisplayValue("Id") == "child");
            Assert.Equal(new Point(0, 0), visual.TransformToAncestor(root).Transform(new Point(0, 0)));
            return 0;
        });
    }

    [Theory]
    [InlineData("CoverChildren", "Fixed")]
    [InlineData("Fixed", "CoverChildren")]
    [InlineData("CoverChildren", "CoverChildren")]
    public void ProviderImageDimensionsParticipateInCoverChildrenSizing(string widthPolicy, string heightPolicy)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render("ImageIdentifierWidget", ("ImageId", "source"),
                ("TextureProviderName", "Preview.Sprite"), ("WidthSizePolicy", widthPolicy), ("HeightSizePolicy", heightPolicy));
            var widget = ImageWidget(root);
            var resolution = PreviewElementDebugProperties.GetImageResolution(widget)!;
            Assert.Equal(ImageResolutionStatus.Resolved, resolution.Status);
            Assert.Equal(2, resolution.Width); Assert.Equal(1, resolution.Height);
            Assert.Equal(2, root.ActualWidth); Assert.Equal(1, root.ActualHeight);
            Assert.Equal(2, widget.ActualWidth); Assert.Equal(1, widget.ActualHeight);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    [InlineData("ImageIdentifierWidget", "Fixed", 1, 1)]
    [InlineData("ImageIdentifierWidget", "StretchToParent", 2, 1)]
    [InlineData("MaskedTextureWidget", "Fixed", 1, 1)]
    [InlineData("MaskedTextureWidget", "StretchToParent", 2, 1)]
    [InlineData("MaskedTextureWidget", "CoverChildren", 2, 1)]
    public void ProviderImageSizingPreservesExplicitPoliciesAndMasking(string type, string policy, double width, double height)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render(type, ("ImageId", "source"), ("TextureProviderName", "Preview.Sprite"),
                ("MaskSprite", "mask"), ("WidthSizePolicy", policy), ("HeightSizePolicy", policy), ("SuggestedWidth", "1"));
            var widget = ImageWidget(root);
            Assert.Equal(width, widget.ActualWidth); Assert.Equal(height, widget.ActualHeight);
            if (type == "MaskedTextureWidget")
                Assert.Contains(Elements(widget).OfType<Image>(), i => i.OpacityMask is ImageBrush);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    [InlineData("ImageWidget", "source", "#FF000080", new byte[] { 128, 0, 0, 128, 0, 0 })]
    [InlineData("ImageWidget", "mask", "#FF0000FF", new byte[] { 255, 0, 0, 0, 0, 0 })]
    [InlineData("Widget", "source", "#FF000080", new byte[] { 128, 0, 0, 128, 0, 0 })]
    [InlineData("Widget", "mask", "#FF0000FF", new byte[] { 255, 0, 0, 0, 0, 0 })]
    [InlineData("Widget", "source", "#080806B0", new byte[] { 5, 5, 4, 5, 5, 4 })]
    public void StaticImageTintPreservesSourceTransparencyAndAppliesAlphaOnce(string type, string sprite, string color, byte[] expected)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render(type, ("Sprite", sprite), ("Color", color));
            var widget = Elements(root).OfType<Border>().Single(e => PreviewElementDebugProperties.GetDebugInfo(e)?.NodeName == type);
            widget.CornerRadius = new CornerRadius(0);
            ((Panel)VisualTreeHelper.GetParent(widget)).Children.Remove(widget);
            var parent = new Grid { Width = 2, Height = 1 };
            parent.Children.Add(widget);
            var pixels = WpfPreviewCapture.Capture(parent, new("static-tint", 2, 1, Background: "#000000"));
            Assert.Equal(expected, pixels.Pixels);
            if (type == "ImageWidget")
                Assert.Equal(ImageResolutionStatus.Resolved, PreviewElementDebugProperties.GetImageResolution(widget)!.Status);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    // Opaque white pixel multiplied by the layer colour; the transparent pixel shows the white background.
    [InlineData("mask", "#FF0000FF", "", "", new byte[] { 255, 0, 0, 255, 255, 255 })]
    [InlineData("mask", "#FF0000FF", "0.5", "", new byte[] { 128, 0, 0, 255, 255, 255 })]
    [InlineData("mask", "#FF0000FF", "0.5", "0.5", new byte[] { 191, 127, 127, 255, 255, 255 })]
    [InlineData("mask", "#00FF0080", "", "", new byte[] { 127, 255, 127, 255, 255, 255 })]
    [InlineData("mask", "", "0.5", "", new byte[] { 128, 128, 128, 255, 255, 255 })]
    [InlineData("frame", "#0000FFFF", "", "", null)]
    public void BrushSpriteLayerIsTintedByColorColorFactorAndAlphaFactor(string sprite, string color, string colorFactor, string alphaFactor, byte[]? expected)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var brush = $"tinted|{sprite}|{color}|{colorFactor}|{alphaFactor}";
            var attributes = new Dictionary<string, string> { [PrefabVisualTreeHelper.DebugWidgetPathAttributeName] = "Window > ButtonWidget",
                ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed", ["SuggestedWidth"] = expected is null ? "3" : "2", ["SuggestedHeight"] = expected is null ? "3" : "1", ["Brush"] = brush };
            var (root, diagnostics) = Render(new Images(), new ButtonWidgetNode("ButtonWidget", attributes, []), expected is null ? new Size(3, 3) : null);
            foreach (var border in Elements(root).OfType<Border>()) border.CornerRadius = new CornerRadius(0);
            if (expected is not null)
            {
                var pixels = WpfPreviewCapture.Capture(root, new("brush-tint", 2, 1, Background: "#FFFFFF"));
                for (var i = 0; i < expected.Length; i++) Assert.InRange(pixels.Pixels[i], expected[i] - 1, expected[i] + 1);
            }
            else
            {
                // Nine-region sprites take the tint too: a 3x3 frame keeps its transparent centre.
                var pixels = WpfPreviewCapture.Capture(root, new("brush-tint-frame", 3, 3, Background: "#FFFFFF"));
                Assert.Equal(new byte[] { 0, 0, 255 }, pixels.Pixels[..3]);
                Assert.Equal(new byte[] { 255, 255, 255 }, pixels.Pixels[12..15]);
            }
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    [InlineData("Widget", "frame", "Sprite", 0, 6)]
    [InlineData("Widget", "frame", "Sprite", 6, 0)]
    [InlineData("Widget", "source", "Sprite", 0, 6)]
    [InlineData("ImageWidget", "frame", "Sprite", 0, 6)]
    [InlineData("ButtonWidget", "tinted|frame||||", "Brush", 0, 6)]
    [InlineData("ButtonWidget", "tinted|frame||||", "Brush", 6, 0)]
    public void ZeroSizedWidgetDrawsNoSprite(string type, string asset, string attribute, int width, int height)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var attributes = new Dictionary<string, string> { [PrefabVisualTreeHelper.DebugWidgetPathAttributeName] = "Window > " + type,
                ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed", [attribute] = asset,
                ["SuggestedWidth"] = width.ToString(), ["SuggestedHeight"] = height.ToString() };
            PrefabNode node = type == "ButtonWidget" ? new ButtonWidgetNode(type, attributes, []) : new WidgetNode(type, attributes, []);
            var (root, diagnostics) = Render(new Images(), node, new Size(8, 8));
            var pixels = WpfPreviewCapture.Capture(root, new("zero-size", 8, 8, Background: "#000000"));
            Assert.All(pixels.Pixels, value => Assert.Equal(0, value));
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    [InlineData("Widget", 12, 8)]
    [InlineData("Widget", 8, 12)]
    [InlineData("Widget", 2, 2)]
    [InlineData("ImageWidget", 12, 8)]
    public void NineRegionFramePreservesBorderAndTransparentCenterAfterResize(string type, int width, int height)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render(type, ("Sprite", "frame"), ("Color", "#FF000080"), ("AlphaFactor", "0.5"),
                ("SuggestedWidth", width.ToString()), ("SuggestedHeight", height.ToString()));
            var widget = Elements(root).OfType<Border>().Single(e => PreviewElementDebugProperties.GetDebugInfo(e)?.NodeName == type);
            ((Panel)VisualTreeHelper.GetParent(widget)).Children.Remove(widget);
            // Re-arrange the same visual at a new size to catch fixed-size or whole-image overlays.
            foreach (var size in new[] { (width, height), (width + 4, height + 4) })
            {
                widget.Width = size.Item1; widget.Height = size.Item2;
                var parent = new Grid { Width = size.Item1, Height = size.Item2 };
                parent.Children.Add(widget);
                var pixels = WpfPreviewCapture.Capture(parent, new("nine-region", size.Item1, size.Item2, Background: "#000000"));
                for (int y = 0; y < size.Item2; y++)
                    for (int x = 0; x < size.Item1; x++)
                    {
                        var index = (y * size.Item1 + x) * 3;
                        var edge = x == 0 || x == size.Item1 - 1 || y == 0 || y == size.Item2 - 1;
                        Assert.InRange(pixels.Pixels[index], edge ? 63 : 0, edge ? 65 : 0);
                        Assert.Equal(0, pixels.Pixels[index + 1]); Assert.Equal(0, pixels.Pixels[index + 2]);
                    }
                parent.Children.Remove(widget);
            }
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    [InlineData("Widget")]
    [InlineData("ImageWidget")]
    public void TintConvertsStraightAlphaPixelsBeforeMultiplication(string type)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var source = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null,
                new byte[] { 255, 255, 255, 128, 255, 255, 255, 0 }, 8);
            source.Freeze();
            var (root, _) = Render(new Images { SourceImage = source }, type, ("Sprite", "source"), ("Color", "#FF000080"));
            var pixels = WpfPreviewCapture.Capture(root, new("straight-alpha", 2, 1, Background: "#000000"));
            Assert.InRange(pixels.Pixels[0], 63, 65);
            Assert.All(pixels.Pixels.Skip(1), value => Assert.Equal(0, value));
            return 0;
        });
    }

    [Fact]
    public void StaticImagePreservesSizingStretchTintAndOpacity()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render("ImageWidget", ("Sprite", "source"), ("Stretch", "Fill"), ("AlphaFactor", "0.5"), ("Color", "#FF0000FF"));
            var widget = ImageWidget(root);
            Assert.Equal(2, widget.ActualWidth); Assert.Equal(1, widget.ActualHeight); Assert.Equal(1, widget.Opacity);
            Assert.Equal(.5, Elements(widget).OfType<Image>().Single().Opacity);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            var pixels = WpfPreviewCapture.Capture(root, new("images", 2, 1, Background: "#000000"));
            Assert.InRange(pixels.Pixels[0], 127, 128); Assert.Equal(0, pixels.Pixels[1]); Assert.Equal(0, pixels.Pixels[2]);
            Assert.Equal("Resolved", diagnostics.RenderStructure!.Root.Children[0].Properties["Resolved.ImageStatus"]);
            return 0;
        });
    }

    [Fact]
    public void ProviderInputsAndScenarioImageDataRemainExplicit()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var assets = new Images();
            var (root, diagnostics) = Render(assets, "ImageIdentifierWidget", ("ImageId", "banner.42"),
                ("TextureProviderName", "Native.Banner"), ("AdditionalArgs", "red"), ("Preview.ImageSprite", "source"));
            var image = PreviewElementDebugProperties.GetImageResolution(ImageWidget(root))!;
            Assert.Equal("banner.42", image.Request.Identity); Assert.Equal("Native.Banner", image.Request.Provider);
            Assert.Equal("red", image.Request.AdditionalArgs); Assert.Equal("source", image.Request.ScenarioSprite);
            Assert.Equal(ImageResolutionStatus.Resolved, image.Status);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    [InlineData("Missing", "missing", "")]
    [InlineData("RuntimeOnly", "hero", "Game.Portrait")]
    public void UnavailableImagesHaveDistinctVisiblePlaceholdersAndPartial(string status, string id, string provider)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render("ImageIdentifierWidget", ("ImageId", id), ("TextureProviderName", provider));
            var widget = ImageWidget(root);
            Assert.Equal(status, PreviewElementDebugProperties.GetImageResolution(widget)!.Status.ToString());
            Assert.Equal(RenderCompletionStatus.Partial, diagnostics.CompletionStatus);
            Assert.Contains(Elements(root).OfType<TextBlock>(), t => t.Text.StartsWith(status + ":"));
            Assert.Equal(Visibility.Visible, widget.Visibility);
            return 0;
        });
    }

    [Fact]
    public void NullImageOnlyCollapsesWhenHideWhenNullIsDeclared()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (hidden, diagnostics) = Render("ImageIdentifierWidget", ("ImageId", ""), ("HideWhenNull", "true"));
            Assert.Equal(Visibility.Collapsed, ImageWidget(hidden).Visibility);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            var (visible, partial) = Render("ImageIdentifierWidget", ("ImageId", ""));
            Assert.Equal(Visibility.Visible, ImageWidget(visible).Visibility);
            Assert.Equal(RenderCompletionStatus.Partial, partial.CompletionStatus);
            return 0;
        });
    }

    [Theory]
    [InlineData("mask")]
    [InlineData("mask-r8")]
    public void MaskAlphaAndColorDetermineCapturedPixels(string mask)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, diagnostics) = Render("MaskedTextureWidget", ("ImageId", "source"), ("TextureProviderName", "Preview.Sprite"),
                ("MaskSprite", mask), ("Color", "#00FF00FF"));
            var pixels = WpfPreviewCapture.Capture(root, new("mask", 2, 1, Background: "#000000"));
            Assert.Equal(new byte[] { 0, 255, 0, 0, 0, 0 }, pixels.Pixels);
            Assert.Equal(RenderCompletionStatus.Complete, diagnostics.CompletionStatus);
            Assert.Contains(Elements(root).OfType<Image>(), i => i.OpacityMask is ImageBrush);
            return 0;
        });
    }

    [Theory]
    [InlineData("missing", "mask")]
    [InlineData("source", "missing")]
    public void MissingSourceOrMaskCannotPass(string source, string mask)
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (_, diagnostics) = Render("MaskedTextureWidget", ("ImageId", source), ("MaskSprite", mask));
            Assert.Equal(RenderCompletionStatus.Partial, diagnostics.CompletionStatus);
            return 0;
        });
    }

    [Fact]
    public void InvalidDataFailsAndTableauAndCodeWidgetsRemainPartial()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            Assert.Throws<InvalidDataException>(() => Render("ImageIdentifierWidget", ("ImageId", "invalid")));
            var (_, tableau) = Render("BannerTableauWidget", ("BannerCodeText", "fixed-banner-code"));
            Assert.Equal(RenderCompletionStatus.Partial, tableau.CompletionStatus);
            var (_, code) = Render("ModCodeWidget");
            Assert.Equal(RenderCompletionStatus.Partial, code.CompletionStatus);
            return 0;
        });
    }

    private static (FrameworkElement, PreviewDiagnostics) Render(string type, params (string, string)[] attributes) => Render(new Images(), type, attributes);
    private static (FrameworkElement, PreviewDiagnostics) Render(Images assets, string type, params (string, string)[] values)
    {
        var attrs = new Dictionary<string, string> { [PrefabVisualTreeHelper.DebugWidgetPathAttributeName] = "Window > " + type,
            ["WidthSizePolicy"] = "Fixed", ["HeightSizePolicy"] = "Fixed", ["SuggestedWidth"] = "2", ["SuggestedHeight"] = "1" };
        foreach (var (name, value) in values) attrs[name] = value;
        var node = new WidgetNode(type, attrs, []);
        return Render(assets, node);
    }
    private static (FrameworkElement, PreviewDiagnostics) Render(Images assets, PrefabNode node, Size? size = null)
    {
        var rootAttrs = new Dictionary<string, string> { [PrefabVisualTreeHelper.DebugWidgetPathAttributeName] = "Window" };
        rootAttrs["WidthSizePolicy"] = rootAttrs["HeightSizePolicy"] = "Fixed";
        var document = new PrefabDocument("fixture.xml", new WindowNode(rootAttrs, [node]), new Dictionary<string, string>(), new HashSet<string>(), PrefabWidgetPropertyMap.Empty, PrefabWidgetReferenceMap.Empty);
        var diagnostics = new PreviewDiagnostics();
        var renderer = new PrefabRenderer(assets, new BannerlordBrushMetricsProvider(assets), new BannerlordBrushOverlayFeatureHandler(),
            new SnapshotCaptureTests.EmptyData(), new ImageLayout { PreviewSize = size ?? new Size(2, 1) },
            new BannerlordWidgetTextSourceProvider(), new BannerlordWidgetDebugMetadataProvider(), new BannerlordBehaviorRuleProvider());
        var root = renderer.Render(document, diagnostics, new("fixture.xml", new Dictionary<string, string>(), new Dictionary<string, IReadOnlyDictionary<string, string>>(), []));
        return (root, diagnostics);
    }
    private static FrameworkElement ImageWidget(FrameworkElement root) => Elements(root).Single(e => PreviewElementDebugProperties.GetImageResolution(e) is not null);
    internal static IEnumerable<FrameworkElement> Elements(DependencyObject root)
    {
        if (root is FrameworkElement element) yield return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Elements(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    private sealed class Images : IAssetCatalog
    {
        public BitmapSource? SourceImage { get; init; }
        public Task WarmUpAsync(CancellationToken token = default) => Task.CompletedTask;
        public Task WarmUpAssetsAsync(IReadOnlyCollection<string> brushes, IReadOnlyCollection<string> sprites, CancellationToken token = default) => Task.CompletedTask;
        public BrushDefinition? FindBrush(string? name) => name switch
        {
            "translucent" => new(name, "fixture", [new("Default", "black", null, null, null, null, .5,
                null, null, null, false, null, null, null, null, null, null)],
                new Dictionary<string, BrushStyleDefinition>(), null, null, null, null),
            _ when name?.StartsWith("tinted|", StringComparison.Ordinal) == true => TintedBrush(name),
            _ => null
        };
        // "tinted|<sprite>|<color>|<colorFactor>|<alphaFactor>"
        private static BrushDefinition TintedBrush(string name)
        {
            var parts = name.Split('|');
            double? Number(string value) => value.Length == 0 ? null : double.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            return new(name, "fixture", [new("Default", parts[1], null, null, parts[2].Length == 0 ? null : parts[2], Number(parts[3]), Number(parts[4]),
                null, null, null, false, null, null, null, null, null, null)], new Dictionary<string, BrushStyleDefinition>(), null, null, null, null);
        }
        public SpriteDefinition? FindSprite(string? name) => name == "frame"
            ? new(name, "fixture", "NineRegionSprite", name, "fixture", 1, 3, 3, 1, 1, 1, 1)
            : name is "source" or "mask" or "black" ? new(name, "fixture", "Sprite", name, "fixture", 1, 2, 1) : null;
        public ImageSource? GetSpriteImage(string? name) => name switch
        {
            "source" => SourceImage ?? Bitmap([255, 255, 255, 255, 255, 255, 255, 255]),
            "black" => Bitmap([0, 0, 0, 255, 0, 0, 0, 255]),
            "mask" => Bitmap([255, 255, 255, 255, 0, 0, 0, 0]),
            "mask-r8" => Bitmap([255, 255, 255, 255, 0, 0, 0, 255]),
            "frame" => FrameBitmap(), _ => null
        };
        public SpriteAssetResolution ResolveSpriteAsset(string? name) => new(name ?? "", FindSprite(name) is null ? SpriteAssetResolutionKind.Missing : SpriteAssetResolutionKind.ExactName,
            name, FindSprite(name) is null ? null : "fixture", FindSprite(name), null);
        public ImageResolution ResolveImage(ImageRequest request)
        {
            if (request.Identity == "invalid") return new(request, ImageResolutionStatus.Invalid, null, Reason: "Corrupt fixture pixels.");
            if (!string.IsNullOrEmpty(request.Provider) && request.Provider != "Preview.Sprite" && request.ScenarioSprite is null)
                return new(request, ImageResolutionStatus.RuntimeOnly, null, Reason: "Runtime fixture provider.");
            var image = GetSpriteImage(request.ScenarioSprite ?? request.Identity) as BitmapSource;
            return new(request, image is null ? ImageResolutionStatus.Missing : ImageResolutionStatus.Resolved, image,
                Format: request.Identity == "mask-r8" ? "R8_UNORM" : null, Reason: image is null ? "Missing fixture." : null);
        }
        private static BitmapSource Bitmap(byte[] pixels)
        {
            var bitmap = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Pbgra32, null, pixels, 8); bitmap.Freeze(); return bitmap;
        }
        private static BitmapSource FrameBitmap()
        {
            var pixels = Enumerable.Repeat((byte)255, 3 * 3 * 4).ToArray();
            Array.Clear(pixels, 4 * 4, 4);
            var bitmap = BitmapSource.Create(3, 3, 96, 96, PixelFormats.Pbgra32, null, pixels, 12);
            bitmap.Freeze(); return bitmap;
        }
    }
    private sealed class ImageLayout : Bannerlord.XmlPreview.Core.Abstractions.IRootLayoutHints
    {
        public Size PreviewSize { get; set; } = new(2, 1);
        public Size ResolveRootSize(Func<string?, double, double> resolveDouble) => PreviewSize;
    }
}
