using SkiaSharp;

namespace EnWallPaper.Core;

internal static class SkiaGeometry
{
    public static SKRect ToTop(this RectD r, double height) => new((float)r.MinX, (float)(height - r.MaxY), (float)r.MaxX, (float)(height - r.MinY));
}

internal enum LabelMaterial { Print, Rule, IvoryCard, Acrylic }


internal sealed class RichText
{
    private readonly List<List<(string Text, TextFont Font, bool SpaceBefore)>> _lines = [];
    public double Height { get; }
    private readonly double _lineHeight;

    public RichText(IReadOnlyList<(string Text, TextFont Font)> runs, double width, int maxLines)
    {
        _lineHeight = runs.Where(r => r.Text.Length > 0).Select(r => r.Font.LineHeight).DefaultIfEmpty(0).Max();
        var tokens = new List<(string Text, TextFont Font)>();
        foreach (var (text, font) in runs)
        {
            foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Any(c => c >= '一' && c <= '鿿') && part.Length > 4)
                    tokens.AddRange(part.Select(c => (c.ToString(), font)));
                else tokens.Add((part, font));
            }
        }
        var line = new List<(string Text, TextFont Font, bool SpaceBefore)>();
        var lineWidth = 0.0;
        foreach (var token in tokens)
        {
            var tokenWidth = token.Font.Width(token.Text);
            var spaceBefore = line.Count > 0 && token.Text.Length > 1;
            var spaceWidth = spaceBefore ? token.Font.Width(" ") : 0;
            if (line.Count == 0 || lineWidth + spaceWidth + tokenWidth <= width)
            {
                lineWidth += spaceWidth + tokenWidth;
                line.Add((token.Text, token.Font, spaceBefore));
                continue;
            }
            _lines.Add(line);
            line = [(token.Text, token.Font, false)];
            lineWidth = tokenWidth;
            if (_lines.Count == maxLines) break;
        }
        if (_lines.Count < maxLines && line.Count > 0) _lines.Add(line);
        Height = _lines.Count * _lineHeight;
    }

    public double HeightForLines(int count) => Math.Min(count, _lines.Count) * _lineHeight;

    internal string PlainText() => string.Join((char)10, _lines.Select(line => string.Concat(line.Select(t => (t.SpaceBefore ? " " : "") + t.Text))));

    public void Draw(SKCanvas canvas, float x, float top, int maxLines = int.MaxValue)
    {
        var y = top;
        foreach (var line in _lines.Take(maxLines))
        {
            var cursor = x;
            foreach (var (text, font, spaceBefore) in line)
            {
                if (spaceBefore) cursor += (float)font.Width(" ");
                var metrics = font.Font.Metrics;
                canvas.DrawText(text, cursor, y - metrics.Ascent, font.Font, font.Paint);
                cursor += (float)font.Width(text);
            }
            y += (float)_lineHeight;
        }
    }
}

internal sealed class WallLabelBox : IDisposable
{
    private readonly TextFont _artistFont, _titleFont, _dateFont, _bodyFont, _creditFont;
    private readonly LaidOutText _artist, _body, _credit;
    private readonly RichText _title;
    private readonly LabelMaterial _material;
    private readonly SKColor _ink;
    private readonly double _padding, _scale;
    public SizeD Size { get; }
    public double CompactHeight { get; }

    public WallLabelBox(Caption caption, double width, LabelMaterial material, bool darkWall, double scale)
    {
        _material = material;
        _scale = scale;
        _ink = material switch
        {
            LabelMaterial.IvoryCard => new SKColor(35, 30, 23),
            LabelMaterial.Acrylic => new SKColor(233, 230, 224),
            _ => darkWall ? new SKColor(236, 231, 221) : new SKColor(30, 29, 27),
        };
        var cjk = string.Join(" ", caption.Artist, caption.Title, caption.Date, caption.Summary, caption.Credit).Any(c => c >= '\u4e00' && c <= '\u9fff');
        _padding = material is LabelMaterial.IvoryCard or LabelMaterial.Acrylic ? 18 * scale : 0;
        var ruleInset = material == LabelMaterial.Rule ? 13 * scale : 0;
        var textWidth = width - _padding * 2 - ruleInset;
        var secondary = _ink.WithAlpha(215);
        _artistFont = new TextFont(11.5 * scale, semiBold: true, color: _ink, cjk: cjk);
        _titleFont = new TextFont(15.5 * scale, serif: !cjk, italic: true, color: _ink, cjk: cjk);
        _dateFont = new TextFont(15.5 * scale, serif: !cjk, italic: false, color: _ink, cjk: cjk);
        _bodyFont = new TextFont(10.5 * scale, color: secondary, lineSpacing: 2.5 * scale, cjk: cjk);
        _creditFont = new TextFont(8.5 * scale, semiBold: true, color: _ink.WithAlpha(153), letterSpacing: .8 * scale, cjk: cjk);
        _artist = WallText.Layout(caption.Artist ?? "", _artistFont, textWidth, 2);
        _title = new RichText([(caption.Title, _titleFont), (caption.Date is { Length: > 0 } d ? ", " + d : "", _dateFont)], textWidth, 3);
        _body = WallText.Layout(caption.Summary ?? "", _bodyFont, textWidth, 8);
        _credit = WallText.Layout((caption.Credit ?? "").ToUpperInvariant(), _creditFont, textWidth, 2);
        var content = (_artist.Lines.Count > 0 ? _artist.Height + 3 * scale : 0) + _title.Height +
            (_body.Lines.Count > 0 ? 10 * scale + _body.Height : 0) + (_credit.Lines.Count > 0 ? 10 * scale + _credit.Height : 0);
        Size = new SizeD(width, content + _padding * 2);
        CompactHeight = (_artist.Lines.Count > 0 ? _artist.Height + 3 * scale : 0) + _title.HeightForLines(2) + _padding * 2;
    }

    public void Draw(SKCanvas canvas, RectD rect, double canvasHeight, bool compact = false)
    {
        var r = rect.ToTop(canvasHeight);
        if (_material == LabelMaterial.IvoryCard)
        {
            using var card = new SKPaint { Color = new SKColor(237, 227, 204), IsAntialias = true, ImageFilter = SKImageFilter.CreateDropShadow(0, 2, 4, 4, new SKColor(0, 0, 0, 90)) };
            canvas.DrawRect(r, card);
        }
        else if (_material == LabelMaterial.Acrylic)
        {
            using var card = new SKPaint { Color = new SKColor(42, 43, 46, 235), IsAntialias = true, ImageFilter = SKImageFilter.CreateDropShadow(0, 3, 5, 5, new SKColor(0, 0, 0, 128)) };
            canvas.DrawRect(r, card);
        }
        else if (_material == LabelMaterial.Rule)
        {
            using var rule = new SKPaint { Color = _ink.WithAlpha(66) };
            canvas.DrawRect(r.Left, r.Top, 1.5f, r.Height, rule);
        }
        var x = r.Left + (float)_padding + (_material == LabelMaterial.Rule ? 13 : 0);
        var y = r.Top + (float)_padding;
        if (_artist.Lines.Count > 0) { _artist.Draw(canvas, x, y); y += (float)(_artist.Height + 3 * _scale); }
        var titleLines = compact ? 2 : int.MaxValue;
        _title.Draw(canvas, x, y, titleLines); y += (float)_title.HeightForLines(titleLines);
        if (compact) return;
        if (_body.Lines.Count > 0) { y += (float)(10 * _scale); _body.Draw(canvas, x, y); y += (float)_body.Height; }
        if (_credit.Lines.Count > 0 && _credit.Lines[0].Length > 0) { y += (float)(10 * _scale); _credit.Draw(canvas, x, y); }
    }

    public void Dispose()
    {
        _artistFont.Dispose(); _titleFont.Dispose(); _dateFont.Dispose(); _bodyFont.Dispose(); _creditFont.Dispose();
    }
}

public static class GalleryRenderer
{
    public static void Render(SKCanvas canvas, SKBitmap art, CanvasSpec canvasSpec, GalleryStyle style, Lighting lighting, Caption caption, CaptionPosition position, double scale)
        => Render(canvas, art, canvasSpec, style, lighting, caption, position, scale, null);

    internal static void Render(SKCanvas canvas, SKBitmap art, CanvasSpec canvasSpec, GalleryStyle style, Lighting lighting, Caption caption, CaptionPosition position, double scale, Curator.Hanging? scene, WallFinish finish = WallFinish.Recommended)
    {
        var bounds = new RectD(0, 0, canvasSpec.Size.Width, canvasSpec.Size.Height);
        var palette = new Palette(art);
        var recipe = Recipe.Make(style, palette);
        var k = Math.Clamp(scale, 0.5, 1.3);
        var maxW = Math.Min(recipe.MaxW * k, .96);
        var maxH = Math.Min(recipe.MaxH * k, .96);
        if (lighting is Lighting.Auto) lighting = style.DefaultLighting();
        var u = Math.Max(.65, Math.Min(1.6, Math.Min(bounds.Width, bounds.Height) / 982));
        var wallRect = new RectD(0, canvasSpec.BottomInset, bounds.Width, bounds.Height - canvasSpec.BottomInset - canvasSpec.TopInset);
        var dark = recipe.Wall.Luminance < .18;

        var labelWidth = Math.Min(Math.Max(wallRect.Width * .16, 210), 290) * Math.Min(u, 1.15);
        var custom = scene?.Section;
        if (custom != null) finish = custom.Finish;
        var textured = scene?.Mural != null || custom?.Wallpaper != null || custom?.Beams.Length > 0 || finish is WallFinish.Bleed or WallFinish.Damask or WallFinish.Travertine;
        var material = textured ? (dark ? LabelMaterial.Acrylic : LabelMaterial.IvoryCard) : recipe.Label;
        using var label = position == CaptionPosition.Off ? null : new WallLabelBox(caption, labelWidth, material, dark, u);
        var metrics = label == null ? null : new Hanger.LabelMetrics(label.Size.Width, label.Size.Height, label.CompactHeight);
        var aspect = (double)art.Width / art.Height;

        Surround SurroundFor(double? shortSide)
        {
            var frame = recipe.Frame.Sum(b => shortSide is { } side
                ? Math.Clamp(b.Width * side, b.MinPt * u, b.MaxPt * u) / side
                : b.Width);
            var sideAll = frame + recipe.FloaterGap + recipe.Mat;
            return new Surround(sideAll, sideAll, frame + recipe.FloaterGap + recipe.Mat * recipe.MatBottom, sideAll);
        }

        var headroom = lighting is Lighting.Spot or Lighting.DarkSpot or Lighting.Framing or Lighting.Hybrid ? 58 * u : lighting == Lighting.PictureLight ? 30 * u : 0;
        var hangWall = new RectD(wallRect.MinX, wallRect.MinY, wallRect.Width, wallRect.Height - headroom);
        var hanging = Hanger.Hang(hangWall, aspect, SurroundFor(null), maxW, maxH, metrics, position);
        hanging = Hanger.Hang(hangWall, aspect, SurroundFor(Math.Min(hanging.Picture.Width, hanging.Picture.Height)), maxW, maxH, metrics, position);
        var shortSide = Math.Min(hanging.Picture.Width, hanging.Picture.Height);

        DrawWall(canvas, bounds, recipe, u);
        var picture = hanging.Picture.ToTop(bounds.Height);
        var wall = bounds.ToTop(bounds.Height);
        if (finish == WallFinish.Damask)
        {
            DrawMural(canvas, bounds, "damask", dark ? .76 : .46);
            if (lighting == Lighting.PictureLight)
            {
                var amber = new SKColor(255, 195, 104);
                foreach (var x in new[] { picture.Left, picture.Right })
                    LightingRenderer.EllipseScreen(canvas, x, picture.Top, wall.Width * .25f, wall.Height * .75f,
                        (0, amber.WithAlpha(107)), (1, amber.WithAlpha(0)));
            }
        }
        else if (finish == WallFinish.Travertine)
        {
            DrawMural(canvas, bounds, "travertine", dark ? .34 : .85);
            if (lighting == Lighting.Vault)
            {
                var silver = new SKColor(239, 247, 255);
                foreach (var x in new[] { .16f, .5f, .84f })
                    LightingRenderer.EllipseScreen(canvas, wall.Width * x, 0, wall.Width * .185f, wall.Height * .73f,
                        (0, silver.WithAlpha(168)), (.48f, silver.WithAlpha(54)), (1, silver.WithAlpha(0)));
            }
        }
        else if (custom?.Wallpaper is { } path) DrawWallpaper(canvas, bounds, path, custom.Opacity);
        else if (scene?.Mural is { } name) DrawMural(canvas, bounds, name, scene.Opacity);
        else if (finish == WallFinish.Bleed) DrawEdges(canvas, wall, picture, art, dark);
        if (custom != null)
        {
            foreach (var beam in custom.Beams)
            {
                var rgb = Rgb.Hex(Convert.ToUInt32(beam.Color[1..], 16));
                var stops = beam.Curve.Select((alpha, i) => ((float)i / (beam.Curve.Length - 1), rgb.Color(alpha))).ToArray();
                LightingRenderer.EllipseGradient(canvas, wall.Width * (float)beam.X, wall.Height * (float)beam.Y,
                    wall.Width * (float)beam.Rx, wall.Height * (float)beam.Ry,
                    beam.Blend == "screen" ? SKBlendMode.Screen : SKBlendMode.Multiply, stops);
            }
        }
        DrawShadow(canvas, hanging.Outer, shortSide, bounds.Height);
        DrawFrameAndArt(canvas, art, hanging, recipe, u, bounds.Height);
        LightingRenderer.Draw(canvas, bounds, wallRect, hanging.Outer, lighting, u, IsDark(recipe.Wall));
        if (label != null && hanging.Label is { } lr) label.Draw(canvas, lr, bounds.Height, hanging.CompactLabel);
    }

    // Keep the centre behind the frame. Only the outer 19% stretches onto the exposed wall.
    private static void DrawEdges(SKCanvas canvas, SKRect wall, SKRect picture, SKBitmap art, bool dark)
    {
        var scale = 640f / Math.Max(wall.Width, wall.Height);
        using var small = new SKBitmap(Math.Max(1, (int)(wall.Width * scale)), Math.Max(1, (int)(wall.Height * scale)));
        using var layer = new SKCanvas(small);
        using var image = SKImage.FromBitmap(art);
        float[] xs = [0, picture.Left * scale, picture.Right * scale, small.Width];
        float[] ys = [0, picture.Top * scale, picture.Bottom * scale, small.Height];
        float[] band = [0, .19f, .81f, 1];
        var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
        for (var i = 0; i < 3; ++i)
        for (var j = 0; j < 3; ++j)
        {
            var src = new SKRect(band[i] * art.Width, band[j] * art.Height, band[i+1] * art.Width, band[j+1] * art.Height);
            var dst = new SKRect(xs[i]-1, ys[j]-1, xs[i+1]+1, ys[j+1]+1);
            layer.DrawImage(image, src, dst, sampling);
        }
        using var wash = new SKBitmap(small.Info);
        using var blur = SKImageFilter.CreateBlur(3.2f, 3.2f, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { ImageFilter = blur };
        using (var soft = new SKCanvas(wash)) soft.DrawBitmap(small, 0, 0, paint);
        paint.ImageFilter = null;
        paint.Color = SKColors.White.WithAlpha((byte)(dark ? 97 : 128));
        canvas.DrawBitmap(wash, wall, sampling, paint);
    }

    private static void DrawMural(SKCanvas canvas, RectD bounds, string muralName, double opacity)
    {
        var root = muralName.StartsWith("ts-", StringComparison.Ordinal) ? AlbumPack.Root : Path.Combine(AppContext.BaseDirectory, "Assets", "Resources");
        DrawWallpaper(canvas, bounds, Path.Combine(root, "Atmospheres", muralName + ".jpg"), opacity);
    }

    private static void DrawWallpaper(SKCanvas canvas, RectD bounds, string path, double opacity)
    {
        if (!File.Exists(path)) return;
        using var mural = SKBitmap.Decode(path);
        if (mural == null) return;
        var scale = Math.Max(bounds.Width / mural.Width, bounds.Height / mural.Height);
        var w = (float)(mural.Width * scale);
        var h = (float)(mural.Height * scale);
        var x = ((float)bounds.Width - w) / 2;
        var y = ((float)bounds.Height - h) / 2;
        using var paint = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(opacity * 255)) };
        canvas.DrawBitmap(mural, new SKRect(x, y, x + w, y + h), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
    }

    private static LabelMaterial LabelMaterialFor(GalleryStyle style) => style switch
    {
        GalleryStyle.Floater => LabelMaterial.Rule,
        GalleryStyle.Salon or GalleryStyle.Slats or GalleryStyle.Linen or GalleryStyle.Brinjal or GalleryStyle.Oxblood or GalleryStyle.Forest or GalleryStyle.Walnut => LabelMaterial.IvoryCard,
        GalleryStyle.Darkroom or GalleryStyle.Brick => LabelMaterial.Acrylic,
        _ => LabelMaterial.Print,
    };

    private static void DrawWall(SKCanvas canvas, RectD bounds, Recipe recipe, double u)
    {
        var rect = bounds.ToTop(bounds.Height);
        using var basePaint = new SKPaint { Color = recipe.Wall.Color() };
        canvas.DrawRect(rect, basePaint);
        DrawPattern(canvas, rect, recipe, u);
        DrawNoise(canvas, rect, recipe);
    }

    private static SKBitmap NoiseBitmap(int width, int height, ulong seed, double spread)
    {
        var bmp = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var state = seed;
        double Sample()
        {
            unchecked { state = state * 6364136223846793005UL + 1442695040888963407UL; }
            return ((state >> 33) & 0xffff) / 65535.0;
        }
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var v = (byte)Math.Clamp(128 + (Sample() + Sample() - 1) * spread, 0, 255);
            bmp.SetPixel(x, y, new SKColor(v, v, v));
        }
        return bmp;
    }

    private static SKBitmap ScaledBitmap(SKBitmap source, int width, int height, bool blur = false)
    {
        var scaled = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(scaled))
        using (var paint = new SKPaint { IsAntialias = true })
        {
            if (blur) paint.ImageFilter = SKImageFilter.CreateBlur(9, 9);
            canvas.DrawBitmap(source, new SKRect(0, 0, width, height), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        }
        return scaled;
    }

    private static SKBitmap? _grain;
    private static SKBitmap GrainTexture()
    {
        if (_grain != null) return _grain;
        using var large = NoiseBitmap(256, 256, 7, 150);
        _grain = new SKBitmap(128, 128, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(_grain))
        using (var paint = new SKPaint { IsAntialias = false })
            canvas.DrawBitmap(large, new SKRect(0, 0, 128, 128), new SKSamplingOptions(SKFilterMode.Nearest), paint);
        return _grain;
    }

    private static SKBitmap? _cloud;
    private static SKBitmap CloudTexture()
    {
        if (_cloud != null) return _cloud;
        const int sw = 48, sh = 30, w = 480, h = 300;
        using var small = NoiseBitmap(sw, sh, 11, 140);
        var source = new byte[sw, sh];
        for (var y = 0; y < sh; y++) for (var x = 0; x < sw; x++) source[x, y] = small.GetPixel(x, y).Red;

        var scaled = new double[w, h];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var sx = x * (sw - 1.0) / (w - 1);
            var sy = y * (sh - 1.0) / (h - 1);
            var x0 = (int)sx; var y0 = (int)sy;
            var x1 = Math.Min(sw - 1, x0 + 1); var y1 = Math.Min(sh - 1, y0 + 1);
            var fx = sx - x0; var fy = sy - y0;
            scaled[x, y] = source[x0, y0] * (1 - fx) * (1 - fy) + source[x1, y0] * fx * (1 - fy)
                         + source[x0, y1] * (1 - fx) * fy + source[x1, y1] * fx * fy;
        }

        const double sigma = 9;
        var radius = (int)Math.Ceiling(sigma * 3);
        var kernel = Enumerable.Range(-radius, radius * 2 + 1).Select(i => Math.Exp(-i * i / (2 * sigma * sigma))).ToArray();
        var sum = kernel.Sum();
        for (var i = 0; i < kernel.Length; i++) kernel[i] /= sum;
        var horizontal = new double[w, h];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var v = 0.0;
            for (var k = -radius; k <= radius; k++) v += scaled[Math.Clamp(x + k, 0, w - 1), y] * kernel[k + radius];
            horizontal[x, y] = v;
        }
        var output = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var v = 0.0;
            for (var k = -radius; k <= radius; k++) v += horizontal[x, Math.Clamp(y + k, 0, h - 1)] * kernel[k + radius];
            var gray = (byte)Math.Clamp(v, 0, 255);
            output.SetPixel(x, y, new SKColor(gray, gray, gray));
        }
        _cloud = output;
        return _cloud;
    }

    private static void DrawNoise(SKCanvas canvas, SKRect rect, Recipe recipe)
    {
        using var cloudPaint = new SKPaint
        {
            BlendMode = SKBlendMode.SoftLight,
            Color = new SKColor(255, 255, 255, (byte)Math.Clamp(recipe.Cloud * 255, 0, 255)),
        };
        canvas.DrawBitmap(CloudTexture(), rect, new SKSamplingOptions(SKCubicResampler.Mitchell), cloudPaint);
        using var grainPaint = new SKPaint
        {
            BlendMode = SKBlendMode.Overlay,
            Color = new SKColor(255, 255, 255, (byte)Math.Clamp(recipe.Grain * 255, 0, 255)),
            Shader = SKShader.CreateBitmap(GrainTexture(), SKShaderTileMode.Repeat, SKShaderTileMode.Repeat),
        };
        canvas.DrawRect(rect, grainPaint);
    }

    private static void DrawPattern(SKCanvas canvas, SKRect rect, Recipe recipe, double u)
    {
        var random = new Random(1234);
        var uf = (float)u;
        switch (recipe.Pattern)
        {
            case WallPattern.Brick:
            {
                var bw = 58f * uf; var bh = 19f * uf; var joint = 3f * uf;
                using var mortar = new SKPaint { Color = new SKColor(185, 167, 150) };
                canvas.DrawRect(rect, mortar);
                var row = 0;
                for (var y = rect.Top; y < rect.Bottom; y += bh, row++)
                for (var x = rect.Left - (row % 2 == 0 ? 0 : bw / 2); x < rect.Right; x += bw)
                {
                    var tint = recipe.Wall.Mix(Rgb.Hex(0x5E2E24), random.NextDouble() * .35).Scaled(.82 + random.NextDouble() * .30);
                    using var paint = new SKPaint { Color = tint.Color() };
                    canvas.DrawRect(x + joint / 2, y + joint / 2, bw - joint, bh - joint, paint);
                }
                break;
            }
            case WallPattern.Slats:
            {
                var sw = 30f * uf; var gap = 5f * uf;
                using var back = new SKPaint { Color = new SKColor(42, 28, 18) };
                canvas.DrawRect(rect, back);
                for (var x = rect.Left; x < rect.Right; x += sw)
                {
                    var tone = recipe.Wall.Scaled(.90 + random.NextDouble() * .18);
                    using var paint = new SKPaint { Color = tone.Color() };
                    canvas.DrawRect(x, rect.Top, sw - gap, rect.Height, paint);
                    using var grain = new SKPaint { Color = tone.Scaled(.82).Color().WithAlpha(89) };
                    for (var line = 0; line < 5; line++)
                    {
                        var gx = x + (float)random.NextDouble() * (sw - gap);
                        canvas.DrawRect(gx, rect.Top, .8f * uf, rect.Height, grain);
                    }
                    using var shade = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(x, 0), new SKPoint(x + sw - gap, 0), [new SKColor(255,255,255,25), new SKColor(0,0,0,0), new SKColor(0,0,0,55)], SKShaderTileMode.Clamp) };
                    canvas.DrawRect(x, rect.Top, sw - gap, rect.Height, shade);
                }
                break;
            }
            case WallPattern.Planks:
            {
                var bh = 26f * uf;
                for (var y = rect.Top; y < rect.Bottom; y += bh)
                {
                    using var paint = new SKPaint { Color = recipe.Wall.Scaled(.95 + random.NextDouble() * .08).Color() };
                    canvas.DrawRect(rect.Left, y, rect.Width, Math.Min(bh - 1.2f * uf, rect.Bottom - y), paint);
                    using var grain = new SKPaint { Color = recipe.Wall.Scaled(.9).Color().WithAlpha(77) };
                    for (var line = 0; line < 4; line++) canvas.DrawRect(rect.Left, y + (float)random.NextDouble() * bh, rect.Width, .6f * uf, grain);
                    using var seam = new SKPaint { Color = recipe.Wall.Scaled(.72).Color() };
                    canvas.DrawRect(rect.Left, y + bh - 1.2f * uf, rect.Width, 1.2f * uf, seam);
                }
                break;
            }
            case WallPattern.Panels:
            {
                var pw = 210f * uf; var ph = 300f * uf; var rail = 16f * uf;
                using var dark = new SKPaint { Color = recipe.Wall.Scaled(.86).Color() };
                canvas.DrawRect(rect, dark);
                for (var x = rect.Left; x < rect.Right; x += pw)
                for (var y = rect.Top; y < rect.Bottom; y += ph)
                {
                    var panel = SKRect.Create(x + rail, y + rail, pw - rail * 2, ph - rail * 2);
                    using var paint = new SKPaint { Color = recipe.Wall.Scaled(.96 + random.NextDouble() * .08).Color() };
                    canvas.DrawRect(panel, paint);
                    using var light = new SKPaint { Color = new SKColor(255,255,255,18) };
                    canvas.DrawRect(panel.Left, panel.Top, panel.Width, 2, light);
                    using var shade = new SKPaint { Color = new SKColor(0,0,0,55) };
                    canvas.DrawRect(panel.Left, panel.Bottom - 2, panel.Width, 2, shade);
                }
                break;
            }
            case WallPattern.Travertine:
            {
                var slabW = 300f * uf; var slabH = 150f * uf;
                for (var i = 0; i < (int)(rect.Height / (7 * u)); i++)
                {
                    var sy = rect.Top + (float)random.NextDouble() * rect.Height;
                    var warm = random.NextDouble() > .45;
                    using var streak = new SKPaint { Color = (warm ? new SKColor(185,168,136) : new SKColor(255,255,255)).WithAlpha((byte)(13 + random.NextDouble() * 20)) };
                    canvas.DrawRect(rect.Left, sy, rect.Width, (float)(1 + random.NextDouble() * 5) * uf, streak);
                }
                for (var i = 0; i < (int)(rect.Width * rect.Height / (900 * u * u)); i++)
                {
                    var px = rect.Left + (float)random.NextDouble() * rect.Width;
                    var py = rect.Top + (float)random.NextDouble() * rect.Height;
                    var pw0 = (float)(1.5 + random.NextDouble() * 5) * uf;
                    using var pore = new SKPaint { Color = new SKColor(140,124,98).WithAlpha((byte)(26 + random.NextDouble() * 31)) };
                    canvas.DrawOval(px, py, pw0, pw0 * .45f, pore);
                }
                using var joint = new SKPaint { Color = new SKColor(156,142,118,55), Style = SKPaintStyle.Stroke, StrokeWidth = .8f * uf };
                var row = 0;
                for (var y = rect.Top; y < rect.Bottom; y += slabH, row++)
                {
                    canvas.DrawLine(rect.Left, y, rect.Right, y, joint);
                    for (var x = rect.Left + (row % 2 == 0 ? 0 : slabW / 2); x < rect.Right; x += slabW) canvas.DrawLine(x, y, x, y + slabH, joint);
                }
                break;
            }
            case WallPattern.Fabric:
            {
                var step = 2.2f * uf;
                for (var x = rect.Left; x < rect.Right; x += step)
                {
                    var light = random.NextDouble() > .5;
                    using var thread = new SKPaint { Color = (light ? new SKColor(255,255,255) : new SKColor(0,0,0)).WithAlpha((byte)(6 + random.NextDouble() * 9)), StrokeWidth = .6f * uf };
                    canvas.DrawLine(x, rect.Top, x, rect.Bottom, thread);
                }
                for (var y = rect.Top; y < rect.Bottom; y += step)
                {
                    var light = random.NextDouble() > .5;
                    using var thread = new SKPaint { Color = (light ? new SKColor(255,255,255) : new SKColor(0,0,0)).WithAlpha((byte)(5 + random.NextDouble() * 8)), StrokeWidth = .6f * uf };
                    canvas.DrawLine(rect.Left, y, rect.Right, y, thread);
                }
                break;
            }
            case WallPattern.Washi:
            {
                var count = (int)(rect.Width * rect.Height / (2600 * u * u));
                for (var i = 0; i < count; i++)
                {
                    var x = rect.Left + (float)random.NextDouble() * rect.Width;
                    var y = rect.Top + (float)random.NextDouble() * rect.Height;
                    var len = (float)(14 + random.NextDouble() * 46) * uf;
                    var ang = (float)(random.NextDouble() * Math.PI);
                    var light = random.NextDouble() > .5;
                    using var fibre = new SKPaint { Color = (light ? new SKColor(255,255,255) : new SKColor(184,172,148)).WithAlpha((byte)(51 + random.NextDouble() * 64)), StrokeWidth = (float)(.4 + random.NextDouble() * .7) * uf, StrokeCap = SKStrokeCap.Round, IsAntialias = true, Style = SKPaintStyle.Stroke };
                    using var path = new SKPath();
                    path.MoveTo(x, y);
                    path.QuadTo(x + MathF.Cos(ang + .4f) * len * .5f, y + MathF.Sin(ang + .4f) * len * .5f, x + MathF.Cos(ang) * len, y + MathF.Sin(ang) * len);
                    canvas.DrawPath(path, fibre);
                }
                break;
            }
            case WallPattern.Formwork:
            {
                using var line = new SKPaint { Color = new SKColor(110,109,104,42), StrokeWidth = 1.2f * uf };
                for (var i = 1; i < 4; i++) canvas.DrawLine(rect.Left + rect.Width * i / 4, rect.Top, rect.Left + rect.Width * i / 4, rect.Bottom, line);
                for (var j = 1; j < 3; j++) canvas.DrawLine(rect.Left, rect.Top + rect.Height * j / 3, rect.Right, rect.Top + rect.Height * j / 3, line);
                break;
            }
        }
    }

    private static void DrawShadow(SKCanvas canvas, RectD outer, double pictureWidth, double height)
    {
        var rect = outer.ToTop(height);
        using var paint = new SKPaint { Color = new SKColor(0, 0, 0, 70), ImageFilter = SKImageFilter.CreateBlur((float)(pictureWidth * .012), (float)(pictureWidth * .012)) };
        rect.Offset((float)(pictureWidth * .006), (float)(pictureWidth * .012));
        canvas.DrawRoundRect(rect, 4, 4, paint);
    }

    private static void DrawFrameAndArt(SKCanvas canvas, SKBitmap art, Hanging hanging, Recipe recipe, double u, double canvasHeight)
    {
        var outer = hanging.Outer.ToTop(canvasHeight);
        var artR = hanging.Picture.ToTop(canvasHeight);
        var shortSide = Math.Min(hanging.Picture.Width, hanging.Picture.Height);
        var rect = outer;
        foreach (var band in recipe.Frame)
        {
            var width = (float)Math.Clamp(band.Width * shortSide, band.MinPt * u, band.MaxPt * u);
            var inner = SKRect.Create(rect.Left + width, rect.Top + width, rect.Width - width * 2, rect.Height - width * 2);
            DrawMoulding(canvas, rect, inner, band);
            rect = inner;
        }
        if (recipe.Frame.Count != 0)
        {
            using var outline = new SKPaint { Color = new SKColor(0, 0, 0, 115), Style = SKPaintStyle.Stroke, StrokeWidth = .6f, IsAntialias = true };
            canvas.DrawRect(outer.Left + .3f, outer.Top + .3f, outer.Width - .6f, outer.Height - .6f, outline);
            using var topLight = new SKPaint { Color = new SKColor(255, 255, 255, 46), IsAntialias = true };
            canvas.DrawRect(outer.Left + 1, outer.Top + .4f, outer.Width - 2, 1, topLight);
        }
        if (recipe.Mat > 0)
        {
            using var matPaint = new SKPaint { Color = recipe.MatColor.Color(), IsAntialias = true };
            canvas.DrawRect(rect, matPaint);
            using var bevel = new SKPaint { Color = new SKColor(0, 0, 0, 34), Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
            canvas.DrawRect(artR.Left - 1, artR.Top - 1, artR.Width + 2, artR.Height + 2, bevel);
        }
        else if (recipe.FloaterGap > 0)
        {
            using var reveal = new SKPaint { Color = new SKColor(18, 16, 14), IsAntialias = true };
            canvas.DrawRect(rect, reveal);
        }
        else if (recipe.Frame.Count == 0 && recipe.PanelDepth > 0)
        {
            using var panel = new SKPaint { Color = new SKColor(43,42,40), IsAntialias = true };
            canvas.DrawRect(rect, panel);
        }
        canvas.DrawBitmap(art, artR, new SKSamplingOptions(SKCubicResampler.Mitchell));
    }

    private static bool IsDark(Rgb rgb)
    {
        static double Channel(double v) => v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        return .2126 * Channel(rgb.R) + .7152 * Channel(rgb.G) + .0722 * Channel(rgb.B) < .18;
    }

    private static void DrawMoulding(SKCanvas canvas, SKRect outer, SKRect inner, FrameBand band)
    {
        DrawSide(1.18,
            outer.Left, outer.Top, outer.Right, outer.Top, inner.Left, inner.Top, inner.Right, inner.Top,
            new SKPoint(0, outer.Top), new SKPoint(0, inner.Top));
        DrawSide(.78,
            outer.Left, outer.Bottom, outer.Right, outer.Bottom, inner.Left, inner.Bottom, inner.Right, inner.Bottom,
            new SKPoint(0, outer.Bottom), new SKPoint(0, inner.Bottom));
        DrawSide(1.0,
            outer.Left, outer.Top, outer.Left, outer.Bottom, inner.Left, inner.Top, inner.Left, inner.Bottom,
            new SKPoint(outer.Left, 0), new SKPoint(inner.Left, 0));
        DrawSide(.92,
            outer.Right, outer.Top, outer.Right, outer.Bottom, inner.Right, inner.Top, inner.Right, inner.Bottom,
            new SKPoint(outer.Right, 0), new SKPoint(inner.Right, 0));

        void DrawSide(double light, float x0, float y0, float x1, float y1, float ix0, float iy0, float ix1, float iy1, SKPoint gradientStart, SKPoint gradientEnd)
        {
            using var path = new SKPath();
            path.MoveTo(x0, y0); path.LineTo(x1, y1); path.LineTo(ix1, iy1); path.LineTo(ix0, iy0); path.Close();
            var baseColor = band.Color.Scaled(light);
            var crest = baseColor.Scaled(1 + band.Gloss);
            using var paint = new SKPaint
            {
                IsAntialias = true,
                Shader = SKShader.CreateLinearGradient(gradientStart, gradientEnd,
                    [baseColor.Scaled(.82).Color(), crest.Color(), baseColor.Color(), baseColor.Scaled(.70).Color()],
                    [0, .38f, .7f, 1], SKShaderTileMode.Clamp),
            };
            canvas.DrawPath(path, paint);
        }
    }
}

internal static class LightingRenderer
{
    public static void Draw(SKCanvas canvas, RectD wall, RectD displayWall, RectD artOuter, Lighting lighting, double scale, bool dark)
    {
        var h = wall.Height;
        var ar = artOuter.ToTop(h);
        var ceiling = (float)(h - displayWall.MaxY);
        switch (lighting)
        {
            case Lighting.Wash: Wash(canvas, wall, ar, scale, dark, ceiling, (float)displayWall.Height); break;
            case Lighting.Spot: Spot(canvas, wall, ar, scale, 1, null, new SKColor(255,226,184), dark, ceiling); break;
            case Lighting.PictureLight:
            {
                var wallRect = wall.ToTop(h);
                var pool = ar; pool.Inflate(ar.Width * .30f + 40 * (float)scale, ar.Height * .30f + 40 * (float)scale);
                using var shade = CreateMask(wallRect, 80 * (float)scale, true, m =>
                {
                    using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
                    m.DrawOval(pool, paint);
                });
                PaintThroughMask(canvas, wallRect, wallRect, shade, new SKColor(30,25,20,(byte)(255 * (dark ? .50 : .36))), SKBlendMode.Multiply);
                var reach = ar.Top + ar.Height * .72f;
                using var cone = CreateMask(wallRect, 14 * (float)scale, false, m =>
                {
                    var hoodW = Math.Clamp(ar.Width * .46f, 96 * (float)scale, 420 * (float)scale);
                    var room = Math.Max(0, ar.Top - ceiling);
                    var arm = Math.Max(6 * (float)scale, Math.Min(Math.Min(ar.Height * .075f, room - 22 * (float)scale), 52 * (float)scale));
                    var top = ar.Top - arm;
                    using var path = new SKPath();
                    path.MoveTo(ar.MidX - hoodW / 2 + 8 * (float)scale, top);
                    path.LineTo(ar.MidX + hoodW / 2 - 8 * (float)scale, top);
                    path.LineTo(ar.Right + ar.Width * .06f, reach);
                    path.LineTo(ar.Left - ar.Width * .06f, reach);
                    path.Close();
                    m.Save();
                    m.ClipPath(path);
                    using var paint = new SKPaint
                    {
                        Shader = SKShader.CreateLinearGradient(new SKPoint(0, top), new SKPoint(0, reach),
                            [SKColors.White, new SKColor(255, 255, 255, 0)], SKShaderTileMode.Clamp),
                    };
                    m.DrawRect(wallRect, paint);
                    m.Restore();
                });
                PaintThroughMask(canvas, wallRect, ar, cone, new SKColor(255,226,184,140), SKBlendMode.SoftLight);
                PaintThroughMask(canvas, wallRect, ar, cone, new SKColor(255,226,184,26), SKBlendMode.Screen);
                PaintThroughMask(canvas, wallRect, wallRect, cone, new SKColor(255,226,184,(byte)(255 * (dark ? .22 : .16))), SKBlendMode.Screen, ar);
                DrawPictureLamp(canvas, ar, scale, ceiling);
                break;
            }
            case Lighting.Skylight: DrawSkylight(canvas, wall, ar, scale, dark); break;
            case Lighting.Framing:
            {
                var wallRect = wall.ToTop(h);
                using var outside = CreateMask(wallRect, 3 * (float)scale, true, m =>
                {
                    var r = ar; r.Inflate(2 * (float)scale, 2 * (float)scale);
                    using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
                    m.DrawRect(r, paint);
                });
                using var inside = InvertMask(outside);
                var frameEdge = dark ? new SKColor(3, 3, 3) : new SKColor(21, 18, 15);
                PaintThroughMask(canvas, wallRect, wallRect, outside, frameEdge.WithAlpha((byte)(255 * (dark ? .80f : .74f))), SKBlendMode.Multiply);
                PaintThroughMask(canvas, wallRect, ar, inside, new SKColor(255,236,219,77), SKBlendMode.SoftLight);
                PaintThroughMask(canvas, wallRect, ar, inside, new SKColor(255,236,219,13), SKBlendMode.Screen);
                DrawTrack(canvas, [(float)ar.MidX], scale, ceiling);
                break;
            }
            case Lighting.Vault: VaultLight(canvas, wall, scale, dark, 1, ceiling); break;
            case Lighting.DarkSpot: Spot(canvas, wall, ar, scale, .78f, dark ? .84f : .74f, new SKColor(255,215,179), dark, ceiling); break;
            case Lighting.SideWindow: SideWindowLight(canvas, wall, ar, scale, dark); break;
            case Lighting.Luminous: LuminousLight(canvas, wall, scale, dark, ceiling); break;
            case Lighting.Candle: CandleLight(canvas, wall, ar, scale, dark); break;
            case Lighting.Cove: CoveLight(canvas, wall, scale, dark, ceiling); break;
            case Lighting.Hybrid: VaultLight(canvas, wall, scale, dark, .55, ceiling); Spot(canvas, wall, ar, scale, 1.05f, dark ? .40f : .30f, new SKColor(255,236,219), dark, ceiling); break;
        }
    }

    private static int SpotCount(RectD outer)
    {
        var aspect = outer.Width / outer.Height;
        return aspect > 2.3 ? 3 : aspect > 1.35 ? 2 : 1;
    }

    private static void DrawTrack(SKCanvas canvas, IEnumerable<float> xs, double u, float ceiling)
    {
        var list = xs.ToArray();
        if (list.Length == 0) return;
        var uf = (float)u;
        var top = ceiling + 4 * uf;
        using var body = new SKPaint { Color = new SKColor(28, 28, 30), IsAntialias = true };
        using var rim = new SKPaint { Color = new SKColor(255, 255, 255, 42) };
        var x0 = list.Min() - 70 * uf; var x1 = list.Max() + 70 * uf;
        canvas.DrawRect(x0, top, x1 - x0, 5 * uf, body);
        canvas.DrawRect(x0, top + 4.2f * uf, x1 - x0, .8f * uf, rim);
        foreach (var x in list)
        {
            canvas.DrawRect(x - 1.5f * uf, top + 5 * uf, 3 * uf, 9 * uf, body);
            using var path = new SKPath();
            path.MoveTo(x - 8 * uf, top + 9 * uf);
            path.LineTo(x + 8 * uf, top + 9 * uf);
            path.LineTo(x + 10 * uf, top + 39 * uf);
            path.LineTo(x - 10 * uf, top + 39 * uf);
            path.Close();
            canvas.DrawPath(path, body);
            canvas.Save();
            canvas.ClipPath(path);
            using var canShade = new SKPaint
            {
                Shader = SKShader.CreateLinearGradient(new SKPoint(x - 10 * uf, 0), new SKPoint(x + 10 * uf, 0),
                    [new SKColor(255,255,255,13), new SKColor(255,255,255,61), new SKColor(255,255,255,5), new SKColor(0,0,0,51)],
                    [0, .32f, .6f, 1], SKShaderTileMode.Clamp),
            };
            canvas.DrawRect(x - 10 * uf, top + 9 * uf, 20 * uf, 30 * uf, canShade);
            canvas.Restore();
            using var lens = new SKPaint { Color = new SKColor(255, 244, 222), IsAntialias = true };
            canvas.DrawOval(x, top + 39 * uf, 8.5f * uf, 2.5f * uf, lens);
            EllipseScreen(canvas, x, top + 39 * uf, 26 * uf, 13 * uf, (0, new SKColor(255, 226, 184, 140)), (.4f, new SKColor(255, 226, 184, 31)), (1, new SKColor(255, 226, 184, 0)));
        }
    }

    private static void DrawPictureLamp(SKCanvas canvas, SKRect outer, double u, float ceiling)
    {
        var uf = (float)u;
        var hoodW = Math.Clamp(outer.Width * .46f, 96 * uf, 420 * uf);
        var hoodH = 11 * uf;
        var room = Math.Max(0, outer.Top - ceiling);
        var arm = Math.Max(6 * uf, Math.Min(Math.Min(outer.Height * .075f, room - 22 * uf), 52 * uf));
        var x = outer.MidX;
        var hoodY = outer.Top - arm - hoodH;
        using var brass = new SKPaint { Color = new SKColor(184, 146, 74), IsAntialias = true };
        using var dark = new SKPaint { Color = new SKColor(126, 94, 43), IsAntialias = true };
        canvas.DrawRect(x - 2 * uf, hoodY + 10 * uf, 4 * uf, arm + 4 * uf, dark);
        var hoodRect = new SKRoundRect(new SKRect(x - hoodW / 2, hoodY, x + hoodW / 2, hoodY + hoodH), 5 * uf, 5 * uf);
        using var hoodPaint = new SKPaint { Color = brass.Color, IsAntialias = true };
        canvas.DrawRoundRect(hoodRect, hoodPaint);
        canvas.Save();
        canvas.ClipRoundRect(hoodRect);
        using var hoodShade = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, hoodY), new SKPoint(0, hoodY + hoodH),
                [Scale(brass.Color, 1.35f), brass.Color, Scale(brass.Color, .62f)], [0, .45f, 1], SKShaderTileMode.Decal),
        };
        canvas.DrawRect(x - hoodW / 2, hoodY, hoodW, hoodH, hoodShade);
        canvas.Restore();
        using var strip = new SKPaint { Color = new SKColor(255, 241, 214) };
        canvas.DrawRect(x - hoodW / 2 + 6 * uf, hoodY + hoodH - .6f * uf, hoodW - 12 * uf, 1.8f * uf, strip);
        EllipseScreen(canvas, x, hoodY, hoodW * .62f, 34 * uf, new SKColor(255, 226, 184, 56), new SKColor(255, 226, 184, 0));
    }

    private static void DrawSkylight(SKCanvas canvas, RectD wall, SKRect outer, double u, bool dark)
    {
        var wallRect = wall.ToTop(wall.Height);
        var width = wallRect.Width; var height = wallRect.Height;
        using (var daylight = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(width * .7f, height),
                [new SKColor(238,243,255,76), new SKColor(238,243,255,20), new SKColor(238,243,255,0)],
                [0, .45f, 1], SKShaderTileMode.Decal),
            BlendMode = SKBlendMode.Screen,
        }) canvas.DrawRect(wallRect, daylight);
        using (var diagonalShade = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(width, height),
                [new SKColor(0,0,0,0), new SKColor(26,28,32,82)],
                [.3f, 1], SKShaderTileMode.Decal),
            BlendMode = SKBlendMode.Multiply,
        }) canvas.DrawRect(wallRect, diagonalShade);
        var pw = Math.Max(outer.Width * .55f, width * .20f);
        var ph = Math.Max(outer.Height * .75f, height * .42f);
        var originX = outer.Left - pw * .55f;
        var originY = outer.Top - ph * .10f;
        var skew = pw * .55f;
        var gap = 9 * (float)u;
        using var panes = CreateMask(wallRect, 16 * (float)u, false, m =>
        {
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            for (var i = 0; i < 2; i++)
            for (var j = 0; j < 3; j++)
            {
                var x0 = i * pw / 2; var y0 = j * ph / 3;
                var w = pw / 2 - gap; var hh = ph / 3 - gap;
                SKPoint Pt(float x, float y) => new(originX + x + skew * (y / ph), originY + y);
                using var path = new SKPath();
                path.MoveTo(Pt(x0, y0)); path.LineTo(Pt(x0 + w, y0)); path.LineTo(Pt(x0 + w, y0 + hh)); path.LineTo(Pt(x0, y0 + hh)); path.Close();
                m.DrawPath(path, paint);
            }
        });
        using var shade = InvertMask(panes);
        PaintThroughMask(canvas, wallRect, wallRect, shade, new SKColor(42,45,51,(byte)(255 * (dark ? .30f : .24f))), SKBlendMode.Multiply);
        PaintThroughMask(canvas, wallRect, wallRect, panes, new SKColor(238,243,255,(byte)(255 * (dark ? .30 : .36))), SKBlendMode.Screen, outer);
        PaintThroughMask(canvas, wallRect, outer, panes, new SKColor(238,243,255,140), SKBlendMode.SoftLight);
        PaintThroughMask(canvas, wallRect, outer, panes, new SKColor(238,243,255,26), SKBlendMode.Screen);
    }



    private static void SideWindowLight(SKCanvas canvas, RectD wall, SKRect art, double scale, bool dark)
    {
        var wallRect = wall.ToTop(wall.Height);
        var w = wallRect.Width; var h = wallRect.Height;
        using (var light = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, h * .15f), new SKPoint(w, h * .65f),
                [new SKColor(250,250,255,(byte)(255 * (dark ? .26f : .32f))), new SKColor(250,250,255,20), new SKColor(250,250,255,0)],
                [0, .5f, 1], SKShaderTileMode.Decal),
            BlendMode = SKBlendMode.Screen,
        }) canvas.DrawRect(wallRect, light);
        using (var shade = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, h / 2), new SKPoint(w, h / 2),
                [new SKColor(0,0,0,0), new SKColor(34,37,44,(byte)(255 * (dark ? .42f : .32f)))],
                [.25f, 1], SKShaderTileMode.Decal),
            BlendMode = SKBlendMode.Multiply,
        }) canvas.DrawRect(wallRect, shade);
        using var left = CreateMask(wallRect, 80 * (float)scale, false, m =>
        {
            using var paint = new SKPaint { Color = SKColors.White };
            m.DrawRect(new SKRect(0, 0, art.MidX, h), paint);
        });
        PaintThroughMask(canvas, wallRect, art, left, new SKColor(250,250,255,77), SKBlendMode.SoftLight);
    }

    private static void CandleLight(SKCanvas canvas, RectD wall, SKRect art, double scale, bool dark)
    {
        var wallRect = wall.ToTop(wall.Height);
        var centerX = art.Left + art.Width * .30f;
        var centerY = art.Bottom - art.Height * .30f;
        var r = Math.Max(art.Width, art.Height) * .95f;
        var pool = new SKRect(centerX - r, centerY - r * .9f, centerX + r, centerY + r * .9f);
        using var shade = CreateMask(wallRect, 120 * (float)scale, true, m =>
        {
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            m.DrawOval(pool, paint);
        });
        PaintThroughMask(canvas, wallRect, wallRect, shade, dark ? new SKColor(5,3,2,224) : new SKColor(26,18,10,209), SKBlendMode.Multiply);
        var glowRect = pool; glowRect.Inflate(-r * .3f, -r * .3f);
        using var glow = CreateMask(wallRect, 90 * (float)scale, false, m =>
        {
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            m.DrawOval(glowRect, paint);
        });
        PaintThroughMask(canvas, wallRect, wallRect, glow, new SKColor(255,206,158,(byte)(255 * (dark ? .22 : .18))), SKBlendMode.Screen, art);
        PaintThroughMask(canvas, wallRect, art, glow, new SKColor(255,206,158,89), SKBlendMode.SoftLight);
        DrawCandle(canvas, art, scale);
    }

    private static void DrawCandle(SKCanvas canvas, SKRect outer, double u)
    {
        var uf = (float)u;
        var x = Math.Max(40 * uf, outer.Left - 70 * uf);
        var y = outer.Bottom - outer.Height * .22f;
        using var brass = new SKPaint { Color = new SKColor(184, 146, 74), IsAntialias = true };
        using var wax = new SKPaint { Color = new SKColor(243, 234, 216), IsAntialias = true };
        canvas.DrawRect(x - 9 * uf, y + 22 * uf, 18 * uf, 4 * uf, brass);
        canvas.DrawRect(x - 2 * uf, y + 24 * uf, 4 * uf, 14 * uf, brass);
        canvas.DrawRect(x - 3.5f * uf, y, 7 * uf, 22 * uf, wax);
        EllipseScreen(canvas, x, y - 6 * uf, 60 * uf, 60 * uf,
            (0, new SKColor(255, 206, 158, 140)), (.3f, new SKColor(255, 206, 158, 38)), (1, new SKColor(255, 206, 158, 0)));
        EllipseGradient(canvas, x, y - 6 * uf, 3 * uf, 7 * uf, SKBlendMode.SrcOver,
            (0, new SKColor(255, 246, 218)), (.7f, new SKColor(255, 179, 71)), (1, new SKColor(255, 140, 26, 0)));
    }


    private static void ShadeOutsideRect(SKCanvas canvas, RectD wall, SKRect inner, SKColor color, double scale)
    {
        var rect = wall.ToTop(wall.Height);
        using var paint = new SKPaint { Color = color, IsAntialias = true, ImageFilter = SKImageFilter.CreateBlur(2.5f * (float)scale, 2.5f * (float)scale) };
        canvas.Save();
        canvas.ClipRect(inner, SKClipOperation.Difference);
        canvas.DrawRect(rect, paint);
        canvas.Restore();
    }

    private static void ShadeOutsideEllipse(SKCanvas canvas, RectD wall, SKRect art, float spread, SKColor color, double scale)
    {
        var rect = wall.ToTop(wall.Height);
        var rx = (art.Width * .50f + 40 * (float)scale) * spread;
        var ry = (art.Height * .56f + 40 * (float)scale) * spread;
        var cy = art.MidY + art.Height * .14f;
        using var path = new SKPath { FillType = SKPathFillType.EvenOdd };
        path.AddRect(rect);
        path.AddOval(new SKRect(art.MidX - rx, cy - ry, art.MidX + rx, cy + ry));
        using var paint = new SKPaint { Color = color, IsAntialias = true, ImageFilter = SKImageFilter.CreateBlur(34 * (float)scale, 34 * (float)scale), BlendMode = SKBlendMode.Multiply };
        canvas.DrawPath(path, paint);
    }


    private static void Spot(SKCanvas canvas, RectD wall, SKRect art, double scale, float spread, float? shadeAlpha, SKColor tint, bool dark, float ceiling)
    {
        var wallRect = wall.ToTop(wall.Height);
        var n = SpotCount(new RectD(art.Left, art.Top, art.Width, art.Height));
        var xs = Enumerable.Range(0, n).Select(i => art.Left + art.Width * (i + .5f) / n).ToArray();
        var rx = (art.Width / n * .50f + 40 * (float)scale) * spread;
        var ry = (art.Height * .56f + 40 * (float)scale) * spread;
        var cy = art.MidY - art.Height * .14f;
        using var shade = CreateMask(wallRect, 70 * (float)scale, true, m =>
        {
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            foreach (var x in xs) m.DrawOval(new SKRect(x - rx, cy - ry, x + rx, cy + ry), paint);
        });
        PaintThroughMask(canvas, wallRect, wallRect, shade, dark ? new SKColor(4,4,4,(byte)(255 * (shadeAlpha ?? .66f))) : new SKColor(30,25,20,(byte)(255 * (shadeAlpha ?? .56f))), SKBlendMode.Multiply);
        using var core = CreateMask(wallRect, 46 * (float)scale, false, m =>
        {
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            foreach (var x in xs)
            {
                var crx = rx * .82f; var cry = ry * .82f;
                m.DrawOval(new SKRect(x - crx, cy - cry, x + crx, cy + cry), paint);
            }
        });
        PaintThroughMask(canvas, wallRect, wallRect, core, tint.WithAlpha((byte)(255 * (dark ? .30 : .24))), SKBlendMode.Screen, art);
        PaintThroughMask(canvas, wallRect, art, core, tint.WithAlpha(153), SKBlendMode.SoftLight);
        PaintThroughMask(canvas, wallRect, art, core, tint.WithAlpha(23), SKBlendMode.Screen);
        var lensY = ceiling + 50 * (float)scale;
        using var beams = CreateMask(wallRect, 9 * (float)scale, false, m =>
        {
            foreach (var x in xs)
            {
                var bottomY = Math.Min(art.MidY, art.Bottom - art.Height * .35f);
                var half = Math.Min(rx * .85f, art.Width / n * .5f + 30 * (float)scale);
                using var path = new SKPath();
                path.MoveTo(x - 7 * (float)scale, lensY);
                path.LineTo(x + 7 * (float)scale, lensY);
                path.LineTo(x + half, bottomY);
                path.LineTo(x - half, bottomY);
                path.Close();
                m.Save();
                m.ClipPath(path);
                using var beamPaint = new SKPaint
                {
                    Shader = SKShader.CreateLinearGradient(new SKPoint(0, lensY), new SKPoint(0, bottomY), [SKColors.White, new SKColor(255,255,255,0)], SKShaderTileMode.Clamp)
                };
                m.DrawRect(wallRect, beamPaint);
                m.Restore();
            }
        });
        PaintThroughMask(canvas, wallRect, wallRect, beams, tint.WithAlpha((byte)(255 * (dark ? .16 : .15))), SKBlendMode.Screen);
        DrawTrack(canvas, xs, scale, ceiling);
    }

    private static SKBitmap CreateMask(SKRect bounds, float blur, bool invert, Action<SKCanvas> draw)
    {
        const float k = .25f;
        var w = Math.Max(1, (int)(bounds.Width * k));
        var h = Math.Max(1, (int)(bounds.Height * k));
        var bitmap = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(0, 0, 0, 0));
            canvas.Scale(k);
            canvas.Translate(-bounds.Left, -bounds.Top);
            draw(canvas);
        }
        if (invert)
        {
            var inverted = InvertMask(bitmap);
            bitmap.Dispose();
            bitmap = inverted;
        }
        var blurred = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas2 = new SKCanvas(blurred);
        using var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(blur * k, blur * k, SKShaderTileMode.Clamp) };
        canvas2.DrawBitmap(bitmap, 0, 0, paint);
        bitmap.Dispose();
        return blurred;
    }

    private static SKBitmap InvertMask(SKBitmap mask)
    {
        var inverted = new SKBitmap(mask.Width, mask.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var source = mask.GetPixelSpan();
        var target = inverted.GetPixelSpan();
        for (var i = 0; i < source.Length; i += 4)
        {
            var alpha = (byte)(255 - source[i + 3]);
            target[i] = alpha; target[i + 1] = alpha; target[i + 2] = alpha; target[i + 3] = alpha;
        }
        return inverted;
    }

    private static void PaintThroughMask(SKCanvas canvas, SKRect wall, SKRect clip, SKBitmap mask, SKColor color, SKBlendMode blend, SKRect? excluding = null)
    {
        canvas.Save();
        canvas.ClipRect(clip);
        if (excluding is { } ex) canvas.ClipRect(ex, SKClipOperation.Difference);
        using var colored = new SKBitmap(mask.Width, mask.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var source = mask.GetPixelSpan();
        var target = colored.GetPixelSpan();
        for (var i = 0; i < source.Length; i += 4)
        {
            var alpha = (source[i + 3] * color.Alpha + 127) / 255;
            target[i] = (byte)((color.Red * alpha + 127) / 255);
            target[i + 1] = (byte)((color.Green * alpha + 127) / 255);
            target[i + 2] = (byte)((color.Blue * alpha + 127) / 255);
            target[i + 3] = (byte)alpha;
        }
        using var paint = new SKPaint { BlendMode = blend, IsAntialias = true };
        canvas.DrawBitmap(colored, wall, new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        canvas.Restore();
    }

    private static void Wash(SKCanvas canvas, RectD wall, SKRect outer, double scale, bool dark, float ceilingY, float wallHeight)
    {
        var wallRect = wall.ToTop(wall.Height);
        var width = wallRect.Width;
        var height = wallRect.Height;
        var uf = (float)scale;
        var count = Math.Max(3, (int)Math.Round(width / (300 * scale)));
        var step = width / count;
        var xs = Enumerable.Range(0, count).Select(i => step * (i + .5f)).ToArray();
        using var scallops = CreateMask(wallRect, 26 * uf, false, m =>
        {
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            foreach (var x in xs)
            {
                var r = new SKRect(x - step * .62f, ceilingY - wallHeight * .20f, x + step * .62f, ceilingY + wallHeight * 1.05f);
                m.DrawOval(r, paint);
            }
        });
        var soft = new SKColor(255, 239, 212);
        PaintThroughMask(canvas, wallRect, wallRect, scallops, soft.WithAlpha((byte)(255 * (dark ? .16 : .20))), SKBlendMode.Screen, outer);
        PaintThroughMask(canvas, wallRect, outer, scallops, soft.WithAlpha(56), SKBlendMode.SoftLight);
        using (var p = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, height),
                [new SKColor(0, 0, 0, 0), (dark ? new SKColor(5,5,5) : new SKColor(34,29,24)).WithAlpha((byte)(255 * (dark ? .38 : .26)))],
                [.35f, 1], SKShaderTileMode.Decal),
            BlendMode = SKBlendMode.Multiply,
        }) canvas.DrawRect(wallRect, p);
        foreach (var x in xs)
        {
            var trimY = ceilingY - .5f * uf;
            using var trimPaint = new SKPaint { Color = new SKColor(dark ? (byte)42 : (byte)201, dark ? (byte)42 : (byte)197, dark ? (byte)44 : (byte)190), IsAntialias = true };
            using var lampPaint = new SKPaint { Color = new SKColor(255, 242, 218), IsAntialias = true };
            canvas.DrawOval(new SKRect(x - 13 * uf, trimY, x + 13 * uf, trimY + 4.5f * uf), trimPaint);
            canvas.DrawOval(new SKRect(x - 8 * uf, trimY + 1.2f * uf, x + 8 * uf, trimY + 3.3f * uf), lampPaint);
            EllipseScreen(canvas, x, ceilingY + 3 * uf, 34 * uf, 16 * uf, (0, soft.WithAlpha(115)), (.5f, soft.WithAlpha(20)), (1, soft.WithAlpha(0)));
        }
    }

    private static void LinearEx(SKCanvas canvas, SKRect rect, SKPoint start, SKPoint end, SKColor[] colors, float[] positions, SKBlendMode blend)
    {
        using var paint = new SKPaint { Shader = SKShader.CreateLinearGradient(start, end, colors, positions, SKShaderTileMode.Decal), BlendMode = blend };
        canvas.DrawRect(rect, paint);
    }

    private static SKColor Scale(SKColor color, float factor) => new(
        (byte)Math.Min(255, Math.Round(color.Red * factor)),
        (byte)Math.Min(255, Math.Round(color.Green * factor)),
        (byte)Math.Min(255, Math.Round(color.Blue * factor)),
        color.Alpha);

    private static void EllipseScreen(SKCanvas canvas, float x, float y, float rx, float ry, SKColor inner, SKColor outer) =>
        EllipseScreen(canvas, x, y, rx, ry, (0, inner), (1, outer));

    internal static void EllipseScreen(SKCanvas canvas, float x, float y, float rx, float ry, params (float Position, SKColor Color)[] stops) =>
        EllipseGradient(canvas, x, y, rx, ry, SKBlendMode.Screen, stops);

    internal static void EllipseGradient(SKCanvas canvas, float x, float y, float rx, float ry, SKBlendMode blend, params (float Position, SKColor Color)[] stops)
    {
        canvas.Save();
        canvas.Translate(x, y);
        canvas.Scale(1, ry / rx);
        using var paint = new SKPaint
        {
            Shader = SKShader.CreateRadialGradient(new SKPoint(0, 0), rx,
                stops.Select(s => s.Color).ToArray(), stops.Select(s => s.Position).ToArray(), SKShaderTileMode.Decal),
            BlendMode = blend,
        };
        canvas.DrawPaint(paint);
        canvas.Restore();
    }

    private static void VaultLight(SKCanvas canvas, RectD wall, double scale, bool dark, double strength, float ceiling)
    {
        var rect = wall.ToTop(wall.Height);
        var day = new SKColor(255, 247, 240);
        LinearEx(canvas, rect, new SKPoint(0, 0), new SKPoint(0, rect.Bottom),
            [day.WithAlpha((byte)(255 * (dark ? .20 : .26) * strength)), day.WithAlpha((byte)(255 * .06 * strength)), day.WithAlpha(0)], [0, .45f, 1], SKBlendMode.Screen);
        LinearEx(canvas, rect, new SKPoint(0, 0), new SKPoint(0, rect.Bottom),
            [new SKColor(0,0,0,0), new SKColor(30,28,26).WithAlpha((byte)(255 * (dark ? .30 : .20) * strength))], [.4f, 1], SKBlendMode.Multiply);
        EllipseScreen(canvas, rect.MidX, ceiling, rect.Width * .7f, 60 * (float)scale, day.WithAlpha((byte)(255 * .22 * strength)), day.WithAlpha(0));
    }

    private static void LuminousLight(SKCanvas canvas, RectD wall, double scale, bool dark, float ceiling)
    {
        var rect = wall.ToTop(wall.Height);
        var white = new SKColor(255, 255, 253);
        using (var fill = new SKPaint { Color = white.WithAlpha((byte)(255 * (dark ? .05 : .07))), BlendMode = SKBlendMode.Screen }) canvas.DrawRect(rect, fill);
        LinearEx(canvas, rect, new SKPoint(0, ceiling), new SKPoint(0, ceiling + 140 * (float)scale), [white.WithAlpha(51), white.WithAlpha(0)], [0, 1], SKBlendMode.Screen);
        LinearEx(canvas, rect, new SKPoint(0, 0), new SKPoint(0, rect.Bottom), [new SKColor(0,0,0,0), new SKColor(30,28,26).WithAlpha(31)], [.6f, 1], SKBlendMode.Multiply);
        using var lip = new SKPaint { Color = white.WithAlpha(217) };
        canvas.DrawRect(0, ceiling, rect.Width, 3 * (float)scale, lip);
    }

    private static void CoveLight(SKCanvas canvas, RectD wall, double scale, bool dark, float ceiling)
    {
        var rect = wall.ToTop(wall.Height);
        var warm = new SKColor(255, 220, 190);
        LinearEx(canvas, rect, new SKPoint(0, ceiling), new SKPoint(0, rect.Height * .8f),
            [warm.WithAlpha((byte)(255 * (dark ? .30 : .28))), warm.WithAlpha(20), warm.WithAlpha(0)], [0, .5f, 1], SKBlendMode.Screen);
        LinearEx(canvas, rect, new SKPoint(0, 0), new SKPoint(0, rect.Bottom),
            [new SKColor(0,0,0,0), (dark ? new SKColor(5,5,5) : new SKColor(34,29,24)).WithAlpha((byte)(255 * (dark ? .36 : .26)))], [.4f, 1], SKBlendMode.Multiply);
        using var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 64) };
        canvas.DrawRect(0, ceiling + 12 * (float)scale, rect.Width, 2 * (float)scale, shadow);
        EllipseScreen(canvas, rect.MidX, ceiling + 6 * (float)scale, rect.Width * .75f, 30 * (float)scale, warm.WithAlpha(89), warm.WithAlpha(0));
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
        using var p = new SKPaint { Shader = SKShader.CreateRadialGradient(new SKPoint(x, y), radius, [a, b], SKShaderTileMode.Clamp), BlendMode = SKBlendMode.Screen };
        canvas.DrawPaint(p);
    }
    private static void Vignette(SKCanvas canvas, RectD wall, byte alpha)
    {
        using var p = new SKPaint { Shader = SKShader.CreateRadialGradient(new SKPoint((float)(wall.Width / 2), (float)(wall.Height / 2)), (float)(wall.Width * .72), [new SKColor(0, 0, 0, 0), new SKColor(0, 0, 0, alpha)], SKShaderTileMode.Clamp) };
        canvas.DrawPaint(p);
    }
}

