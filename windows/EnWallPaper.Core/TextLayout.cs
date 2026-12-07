using SkiaSharp;

namespace EnWallPaper.Core;

internal sealed class TextFont : IDisposable
{
    public SKFont Font { get; }
    public SKPaint Paint { get; }
    public double LineHeight { get; }
    public double LetterSpacing { get; }

    public TextFont(double size, bool serif = false, bool italic = false, bool semiBold = false, SKColor? color = null, double lineSpacing = 0, double letterSpacing = 0, bool cjk = false)
    {
        var family = OperatingSystem.IsWindows()
            ? (cjk ? "Microsoft YaHei UI" : serif ? "Georgia" : "Segoe UI")
            : (serif ? "serif" : "sans-serif");
        var style = new SKFontStyle(semiBold ? SKFontStyleWeight.SemiBold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal,
            italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
        var typeface = SKTypeface.FromFamilyName(family, style) ?? SKTypeface.Default;
        Font = new SKFont { Size = (float)size, Typeface = typeface, Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.Normal, Subpixel = true };
        LetterSpacing = letterSpacing;
        Paint = new SKPaint { Color = color ?? SKColors.Black, IsAntialias = true };
        var metrics = Font.Metrics;
        LineHeight = Math.Ceiling(-metrics.Ascent + metrics.Descent + metrics.Leading + lineSpacing);
    }

    public double Width(string text) => Font.MeasureText(text, Paint) + Math.Max(0, text.Length - 1) * LetterSpacing;

    public void Dispose()
    {
        Font.Dispose();
        Paint.Dispose();
    }
}

internal sealed class LaidOutText : IDisposable
{
    private readonly TextFont _font;
    public IReadOnlyList<string> Lines { get; }
    public double Height { get; }
    public double LineHeight => _font.LineHeight;

    public LaidOutText(string text, TextFont font, double width, int maxLines)
    {
        _font = font;
        Lines = Wrap(text, font, width, maxLines);
        Height = Math.Ceiling(Lines.Count * font.LineHeight);
    }

    public void Draw(SKCanvas canvas, float x, float top, int maxLines = int.MaxValue)
    {
        var y = top;
        foreach (var line in Lines.Take(maxLines))
        {
            // y is the baseline; ascent is negative.
            var m = _font.Font.Metrics;
            if (_font.LetterSpacing == 0) canvas.DrawText(line, x, y - m.Ascent, _font.Font, _font.Paint);
            else
            {
                var cursor = x;
                foreach (var ch in line)
                {
                    var glyph = ch.ToString();
                    canvas.DrawText(glyph, cursor, y - m.Ascent, _font.Font, _font.Paint);
                    cursor += (float)(_font.Font.MeasureText(glyph, _font.Paint) + _font.LetterSpacing);
                }
            }
            y += (float)_font.LineHeight;
        }
    }

    public void Dispose() { }

    private static bool Cjk(char c) => c is >= '\u4e00' and <= '\u9fff' or >= '\u3400' and <= '\u4dbf' or >= '\uf900' and <= '\ufaff';

    private static List<string> Wrap(string text, TextFont font, double width, int maxLines)
    {
        var words = new List<string>();
        foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Any(Cjk) && part.Length > 4) words.AddRange(part.Select(c => c.ToString()));
            else words.Add(part);
        }
        var lines = new List<string>();
        var current = "";
        foreach (var word in words)
        {
            var candidate = current.Length == 0 || word.Length == 1 && Cjk(word[0]) ? current + word : current + " " + word;
            if (current.Length == 0 || font.Width(candidate) <= width)
            {
                current = candidate;
                continue;
            }
            lines.Add(current);
            current = word.TrimStart();
            if (lines.Count == maxLines) break;
        }
        if (lines.Count < maxLines && current.Length > 0) lines.Add(current);
        if (lines.Count > maxLines) lines = lines.Take(maxLines).ToList();
        if (lines.Count == maxLines && words.Count > 0)
        {
            // Ellipsize the last line when there is more text than the line budget.
            var consumed = string.Join(' ', lines).Replace(" ", "").Length;
            var total = string.Join("", words).Length;
            if (consumed < total)
            {
                var last = lines[^1];
                while (last.Length > 0 && font.Width(last + "…") > width) last = last[..^1];
                lines[^1] = last + "…";
            }
        }
        return lines;
    }
}

internal static class WallText
{
    public static LaidOutText Layout(string text, TextFont font, double width, int maxLines) => new(text, font, width, maxLines);
}

