using SkiaSharp;

namespace EnWallPaper.Core;

internal static class SkiaGeometry
{
    public static SKRect ToTop(this RectD r, double height) => new((float)r.MinX, (float)(height - r.MaxY), (float)r.MaxX, (float)(height - r.MinY));
}

internal sealed class WallLabelBox : IDisposable
{
    private readonly TextFont _title, _body, _credit;
    private readonly LaidOutText _titleLines, _bodyLines, _creditLines;
    public SizeD Size { get; }
    public double CompactHeight { get; }

    public WallLabelBox(Caption caption, double width)
    {
        var cjk = string.Join(" ", caption.Artist, caption.Title, caption.Date, caption.Credit).Any(c => c >= '\u4e00' && c <= '\u9fff');
        _title = new TextFont(17, serif: !cjk, color: new SKColor(34, 32, 30), cjk: cjk);
        _body = new TextFont(12.5, color: new SKColor(80, 76, 72), lineSpacing: 1, cjk: cjk);
        _credit = new TextFont(10, color: new SKColor(105, 101, 96), lineSpacing: 1, cjk: cjk);
        var textWidth = width - 48;
        _titleLines = WallText.Layout(caption.Title, _title, textWidth, 2);
        var body = (caption.Artist ?? "") + (caption.Date is { Length: > 0 } d ? ", " + d : "");
        _bodyLines = WallText.Layout(body, _body, textWidth, 2);
        _creditLines = caption.Credit is { Length: > 0 } c ? WallText.Layout(c, _credit, textWidth, 1) : WallText.Layout("", _credit, 1, 1);
        var contentHeight = 18 + _titleLines.Height + 8 + _bodyLines.Height + (caption.Credit == null ? 0 : 6 + _creditLines.Height) + 16;
        Size = new SizeD(width, Math.Max(64, contentHeight));
        CompactHeight = 18 + Math.Min(2, _titleLines.Lines.Count) * _title.LineHeight + 8 + _body.LineHeight + 14;
    }

    public void Draw(SKCanvas canvas, RectD rect, double canvasHeight)
    {
        var r = rect.ToTop(canvasHeight);
        using var paint = new SKPaint { Color = new SKColor(244, 240, 234, 245), IsAntialias = true };
        canvas.DrawRoundRect(r, 3, 3, paint);
        using var border = new SKPaint { Color = new SKColor(210, 203, 192), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true };
        canvas.DrawRoundRect(r, 3, 3, border);
        var x = r.Left + 24;
        var y = r.Top + 18;
        _titleLines.Draw(canvas, x, y);
        y += (float)(_titleLines.Height + 8);
        _bodyLines.Draw(canvas, x, y);
        if (_creditLines.Lines.Count > 0 && _creditLines.Lines[0].Length > 0)
        {
            y += (float)(_bodyLines.Height + 6);
            _creditLines.Draw(canvas, x, y);
        }
    }

    public void Dispose()
    {
        _title.Dispose(); _body.Dispose(); _credit.Dispose();
    }
}

public static class GalleryRenderer
{
    public static void Render(SKCanvas canvas, SKBitmap art, SizeD canvasSize, GalleryStyle style, Lighting lighting, Caption caption, CaptionPosition position, double scale)
    {
        var wall = new RectD(0, 0, canvasSize.Width, canvasSize.Height);
        var look = style.Look();
        DrawWall(canvas, wall, look, scale);

        using var label = position == CaptionPosition.Off ? null : new WallLabelBox(caption, 320 * scale);
        var labelMetrics = label == null ? null : new Hanger.LabelMetrics(label.Size.Width, label.Size.Height, label.CompactHeight);
        var hasMat = look.Mat != null;
        // Hanger takes surround widths as fractions of the picture's short side. These are the same visual proportions
        // as the macOS recipes: thin frames around 3â€“5%, matted museum frames around 12â€“20%.
        var surroundFraction = hasMat ? 0.14 : look.FrameW > 8 ? 0.055 : 0.032;
        var sizeScale = Math.Clamp(scale, 0.5, 1.3);
        var hanging = Hanger.Hang(wall, (double)art.Width / art.Height, Surround.Uniform(surroundFraction), Math.Min(.66 * sizeScale, .96), Math.Min(.55 * sizeScale, .96), labelMetrics, position);

        if (true) DrawShadow(canvas, hanging.Outer, hanging.Picture.Width, wall.Height);
        DrawFrameAndArt(canvas, art, hanging, look, scale, canvasSize.Height);
        if (label != null && hanging.Label is { } lr) label.Draw(canvas, lr, canvasSize.Height);
        if (lighting is Lighting.Auto) lighting = style.DefaultLighting();
        if (lighting is not Lighting.Off) LightingRenderer.Draw(canvas, wall, hanging.Outer, lighting, scale);
    }

    private static void DrawWall(SKCanvas canvas, RectD wallRect, StyleLook look, double scale)
    {
        var height = wallRect.Height;
        var width = wallRect.Width;
        var floorHeight = height * .18;
        var wallPart = new RectD(0, floorHeight, width, height - floorHeight);
        canvas.DrawRect(wallPart.ToTop(height), new SKPaint { Color = Rgb.Hex(look.Wall).Color() });
        var floorTop = Rgb.Hex(look.Floor.Top); var floorBottom = Rgb.Hex(look.Floor.Bottom);
        var floorRect = new RectD(0, 0, width, floorHeight).ToTop(height);
        using var floorPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, floorRect.Top), new SKPoint(0, floorRect.Bottom), [floorTop.Color(), floorBottom.Color()], SKShaderTileMode.Clamp)
        };
        canvas.DrawRect(floorRect, floorPaint);
        using var seam = new SKPaint { Color = new SKColor(0, 0, 0, 28), StrokeWidth = (float)(2 * scale) };
        var seamY = floorRect.Top;
        canvas.DrawLine(0, seamY, (float)width, seamY, seam);
    }

    private static void DrawShadow(SKCanvas canvas, RectD outer, double pictureWidth, double height)
    {
        var r = outer.ToTop(height);
        using var paint = new SKPaint { Color = new SKColor(0, 0, 0, 70), ImageFilter = SKImageFilter.CreateBlur((float)(pictureWidth * .012), (float)(pictureWidth * .012)) };
        r.Offset((float)(pictureWidth * .006), (float)(pictureWidth * .012));
        canvas.DrawRoundRect(r, 4, 4, paint);
    }

    private static void DrawFrameAndArt(SKCanvas canvas, SKBitmap art, Hanging hanging, StyleLook look, double scale, double canvasHeight)
    {
        var outer = hanging.Outer.ToTop(canvasHeight);
        var artR = hanging.Picture.ToTop(canvasHeight);
        var frame = look.Frame != null ? Rgb.Hex(look.Frame.Value).Color() : new SKColor(38, 34, 30);
        using var framePaint = new SKPaint { Color = frame, IsAntialias = true };
        canvas.DrawRect(outer, framePaint);
        if (look.Mat != null)
        {
            // The Hanger has already allocated the surround. Paint the mat inside a thin outer moulding.
            var frameW = (float)Math.Max(2, look.FrameW * scale);
            var matOuter = new SKRect(outer.Left + frameW, outer.Top + frameW, outer.Right - frameW, outer.Bottom - frameW);
            using var matPaint = new SKPaint { Color = Rgb.Hex(look.Mat.Value).Color(), IsAntialias = true };
            canvas.DrawRect(matOuter, matPaint);
            using var bevel = new SKPaint { Color = new SKColor(0, 0, 0, 38), Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
            canvas.DrawRect(new SKRect(artR.Left - 1, artR.Top - 1, artR.Right + 1, artR.Bottom + 1), bevel);
        }
        canvas.DrawBitmap(art, artR, new SKSamplingOptions(SKCubicResampler.Mitchell));
    }
}

internal static class LightingRenderer
{
    public static void Draw(SKCanvas canvas, RectD wall, RectD artOuter, Lighting lighting, double scale)
    {
        var h = wall.Height;
        var ar = artOuter.ToTop(h);
        switch (lighting)
        {
            case Lighting.Wash: GradientRect(canvas, wall, new SKColor(255,244,220,70), new SKColor(255,244,220,0), 0, h); break;
            case Lighting.Spot:
                Radial(canvas, ar.MidX, Math.Max(0, ar.Top - ar.Height * .35f), ar.Width * .95f, new SKColor(255,240,205,105), new SKColor(255,240,205,0));
                Vignette(canvas, wall, 90);
                break;
            case Lighting.PictureLight:
                Linear(canvas, ar.MidX, 0, ar.MidX, ar.Top + ar.Height * .7f, new SKColor(255,232,180,110), new SKColor(255,232,180,0));
                Vignette(canvas, wall, 55);
                break;
            case Lighting.Skylight: GradientRect(canvas, wall, new SKColor(210,230,255,75), new SKColor(210,230,255,0), 0, h); break;
            case Lighting.Framing:
                using (var p = new SKPaint { Color = new SKColor(0,0,0,100) }) canvas.DrawRect(wall.ToTop(h), p);
                Radial(canvas, ar.MidX, ar.MidY, Math.Max(ar.Width, ar.Height) * .85f, new SKColor(255,240,205,65), new SKColor(255,240,205,0));
                break;
            case Lighting.Vault: Linear(canvas, 0, 0, 0, (float)h, new SKColor(255,230,190,75), new SKColor(255,230,190,0)); break;
            case Lighting.DarkSpot: Radial(canvas, ar.MidX, ar.MidY, ar.Width * .75f, new SKColor(255,235,200,115), new SKColor(255,235,200,0)); Vignette(canvas, wall, 150); break;
            case Lighting.SideWindow: Linear(canvas, 0, 0, (float)wall.Width, 0, new SKColor(205,225,255,95), new SKColor(205,225,255,0)); break;
            case Lighting.Luminous: Radial(canvas, ar.MidX, ar.MidY, ar.Width * 1.05f, new SKColor(255,250,230,85), new SKColor(255,250,230,0)); break;
            case Lighting.Candle: Radial(canvas, ar.MidX, ar.Bottom + ar.Height * .4f, (float)(wall.Width * .65), new SKColor(255,170,70,85), new SKColor(255,170,70,0)); Vignette(canvas, wall, 90); break;
            case Lighting.Cove: GradientRect(canvas, wall, new SKColor(255,245,225,85), new SKColor(255,245,225,0), 0, h * .35); break;
            case Lighting.Hybrid: Draw(canvas, wall, artOuter, Lighting.Skylight, scale); Draw(canvas, wall, artOuter, Lighting.Spot, scale); break;
        }
    }

    private static void GradientRect(SKCanvas canvas, RectD wall, SKColor a, SKColor b, double y0, double y1)
    {
        using var p = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(0, (float)y0), new SKPoint(0, (float)y1), [a, b], SKShaderTileMode.Clamp), BlendMode = SKBlendMode.SoftLight };
        canvas.DrawRect(wall.ToTop(wall.Height), p);
    }
    private static void Linear(SKCanvas canvas, float x0, float y0, float x1, float y1, SKColor a, SKColor b)
    {
        using var p = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(x0, y0), new SKPoint(x1, y1), [a, b], SKShaderTileMode.Clamp), BlendMode = SKBlendMode.SoftLight };
        canvas.DrawPaint(p);
    }
    private static void Radial(SKCanvas canvas, float x, float y, float radius, SKColor a, SKColor b)
    {
        using var p = new SKPaint { Shader = SKShader.CreateRadialGradient(new SKPoint(x, y), radius, [a, b], SKShaderTileMode.Clamp), BlendMode = SKBlendMode.SoftLight };
        canvas.DrawPaint(p);
    }
    private static void Vignette(SKCanvas canvas, RectD wall, byte alpha)
    {
        using var p = new SKPaint { Shader = SKShader.CreateRadialGradient(new SKPoint((float)(wall.Width / 2), (float)(wall.Height / 2)), (float)(wall.Width * .72), [new SKColor(0, 0, 0, 0), new SKColor(0, 0, 0, alpha)], SKShaderTileMode.Clamp) };
        canvas.DrawPaint(p);
    }
}

