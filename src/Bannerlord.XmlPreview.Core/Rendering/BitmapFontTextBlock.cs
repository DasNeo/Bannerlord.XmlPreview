using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Bannerlord.XmlPreview.Models.Assets;

namespace Bannerlord.XmlPreview.Rendering;

// Uses the game's distance-field atlas and advances; WPF font substitution loses both.
public sealed class BitmapFontTextBlock : FrameworkElement
{
    public TextBlock StyleSource { get; init; } = null!;
    public string Text => StyleSource.Text;
    private double FontSize => StyleSource.FontSize;
    private TextWrapping TextWrapping => StyleSource.TextWrapping;
    private Brush Foreground => StyleSource.Foreground;
    public BitmapFontDefinition? BitmapFont { get; set; }
    public Color OutlineColor { get; set; } = Colors.Black;
    public double OutlineAmount { get; set; }
    internal BitmapFontGlyphCache GlyphCache { get; init; } = new();
    private readonly List<(BitmapFontGlyph Glyph, double X, double Y)> layout = [];
    protected override Size MeasureOverride(Size constraint)
    {
        if (BitmapFont is not { } font) return new Size();
        layout.Clear();
        double y = 0, max = 0;
        var scale = FontSize / font.Size;
        var line = new List<Token>();
        foreach (var rune in Text.EnumerateRunes())
        {
            if (rune.Value == '\r') continue;
            if (rune.Value != '\n')
            {
                if (CreateToken(font, rune.Value, scale) is { } token) line.Add(token);
                continue;
            }
            LayOutParagraph(font, line, scale, constraint.Width, ref y, ref max);
            y += font.LineHeight * scale;
            line.Clear();
        }
        LayOutParagraph(font, line, scale, constraint.Width, ref y, ref max);
        return new(Math.Min(constraint.Width, max), y + font.LineHeight * scale);
    }

    private readonly record struct Token(int Rune, BitmapFontGlyph? Glyph, double Advance)
    {
        // Non-breaking spaces are deliberately absent: the game never breaks a line at them.
        public bool AllowsBreakAfter => Rune is ' ' or ZeroWidthSpace;
    }

    private const int ZeroWidthSpace = 0x200B;
    private const int Hyphen = '-';
    // Text is measured again at its own measured width; rounding must not wrap it then.
    private const double Tolerance = 1e-6;

    private static Token? CreateToken(BitmapFontDefinition font, int rune, double scale)
    {
        if (rune == ZeroWidthSpace) return new(rune, null, 0);
        if (!font.Glyphs.TryGetValue(rune, out var glyph) && !font.Glyphs.TryGetValue(63, out glyph)) return null;
        return new(rune, glyph, glyph.Advance * scale);
    }

    /// <summary>
    /// Wraps like the game: a word that does not fit moves to the next line, and a word too long for any line
    /// is split with a hyphen where the current line ends. Spaces never wrap and may extend past the edge.
    /// </summary>
    private void LayOutParagraph(BitmapFontDefinition font, List<Token> tokens, double scale, double width, ref double y, ref double max)
    {
        var positions = new double[tokens.Count];
        var lineStart = 0;
        var wordStart = 0;
        var x = 0d;
        for (var i = 0; i < tokens.Count;)
        {
            var token = tokens[i];
            var kern = i > lineStart ? Kerning(font, tokens[i - 1], token, scale) : 0;
            if (TextWrapping == TextWrapping.NoWrap || i == lineStart || token.AllowsBreakAfter || x + kern + token.Advance <= width + Tolerance)
            {
                positions[i] = x + kern;
                x += kern + token.Advance;
                i++;
                if (token.AllowsBreakAfter) wordStart = i;
                continue;
            }

            var next = i;
            Token? hyphen = null;
            if (wordStart > lineStart && WordWidth(tokens, wordStart) <= width) next = wordStart;
            else if (NeedsHyphen(tokens, i) && CreateToken(font, Hyphen, scale) is { } separator)
            {
                // The hyphen has to fit as well, so the last character may move down to make room for it.
                if (x + separator.Advance > width && i - lineStart > 1) next = i - 1;
                if (LineEnd(tokens, positions, next) + separator.Advance <= width && NeedsHyphen(tokens, next)) hyphen = separator;
            }

            CommitLine(tokens, positions, lineStart, next, hyphen, y, ref max);
            y += font.LineHeight * scale;
            lineStart = i = next;
            x = 0;
        }
        CommitLine(tokens, positions, lineStart, tokens.Count, null, y, ref max);
    }

    private static double Kerning(BitmapFontDefinition font, Token previous, Token current, double scale) =>
        previous.Glyph is { } left && current.Glyph is { } right ? font.Kerning.GetValueOrDefault((left.Id, right.Id)) * scale : 0;

    // The game includes the space that follows a word when it decides whether the word fits on a line of its own.
    private static double WordWidth(List<Token> tokens, int start)
    {
        var total = 0d;
        for (var i = start; i < tokens.Count; i++)
        {
            total += tokens[i].Advance;
            if (tokens[i].AllowsBreakAfter) break;
        }
        return total;
    }

    private static bool NeedsHyphen(List<Token> tokens, int split) =>
        !tokens[split - 1].AllowsBreakAfter && tokens[split - 1].Rune != Hyphen && tokens[split].Rune != Hyphen;

    private static double LineEnd(List<Token> tokens, double[] positions, int end) => positions[end - 1] + tokens[end - 1].Advance;

    private void CommitLine(List<Token> tokens, double[] positions, int start, int end, Token? hyphen, double y, ref double max)
    {
        if (end <= start) return;
        for (var i = start; i < end; i++)
            if (tokens[i].Glyph is { } glyph) layout.Add((glyph, positions[i], y));
        var width = LineEnd(tokens, positions, end);
        if (hyphen is { Glyph: { } hyphenGlyph } separator)
        {
            layout.Add((hyphenGlyph, width, y));
            width += separator.Advance;
        }
        max = Math.Max(max, width);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (BitmapFont is not { } font) return;
        var scale = FontSize / font.Size;
        var color = (Foreground as SolidColorBrush)?.Color ?? Colors.White;
        foreach (var (glyph, x, y) in layout)
        {
            if (glyph.Width == 0 || glyph.Height == 0) continue;
            var image = GlyphCache.GetImage(font, glyph, scale, color, OutlineAmount, OutlineColor);
            drawing.DrawImage(image, new Rect((x + glyph.OffsetX * scale), (y + glyph.OffsetY * scale), glyph.Width * scale, glyph.Height * scale));
        }
    }
}

internal sealed class BitmapFontGlyphCache
{
    private readonly record struct Key(BitmapFontDefinition Font, BitmapFontGlyph Glyph, double Scale,
        Color Color, double OutlineAmount, Color OutlineColor);
    private readonly Dictionary<Key, BitmapSource> images = new();

    public BitmapSource GetImage(BitmapFontDefinition font, BitmapFontGlyph glyph, double scale,
        Color color, double outlineAmount, Color outlineColor)
    {
        var key = new Key(font, glyph, scale, color, outlineAmount, outlineColor);
        if (!images.TryGetValue(key, out var image))
        {
            var crop = new CroppedBitmap(font.Atlas, new Int32Rect(glyph.X, glyph.Y, glyph.Width, glyph.Height));
            var source = new FormatConvertedBitmap(crop, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[glyph.Width * glyph.Height * 4];
            source.CopyPixels(pixels, glyph.Width * 4, 0);
            var smoothing = Math.Min(0.25, 0.08 / scale);
            for (var i = 0; i < pixels.Length; i += 4)
            {
                var distance = pixels[i + 2] / 255d;
                var fill = Math.Clamp((distance - font.Smoothing) / smoothing + 0.5, 0, 1);
                var outline = Math.Clamp((distance - font.Smoothing + outlineAmount * 0.05) / smoothing + 0.5, 0, 1);
                var a = fill * color.A / 255d;
                var b = Math.Max(0, outline - fill) * outlineColor.A / 255d;
                pixels[i] = (byte)(color.B * a + outlineColor.B * b);
                pixels[i + 1] = (byte)(color.G * a + outlineColor.G * b);
                pixels[i + 2] = (byte)(color.R * a + outlineColor.R * b);
                pixels[i + 3] = (byte)(255 * Math.Min(1, a + b));
            }
            image = BitmapSource.Create(glyph.Width, glyph.Height, 96, 96, PixelFormats.Pbgra32, null, pixels, glyph.Width * 4);
            image.Freeze(); images.Add(key, image);
        }
        return image;
    }
}
