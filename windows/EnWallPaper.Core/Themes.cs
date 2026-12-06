using SkiaSharp;

namespace EnWallPaper.Core;

public enum WallTone { Light, Dark }

public enum GalleryStyle
{
    Floater, WhiteCube, Salon, Darkroom, Concrete, Washi, Brick, Slats, Midnight,
    Gallery, Linen, Sage, Stone, Dove, Oak, Slate, Oxblood, Forest, Brinjal, Rijks, Walnut
}

public enum Lighting
{
    Auto, Off, Wash, Spot, PictureLight, Skylight,
    Framing, Vault, DarkSpot, SideWindow, Luminous, Candle, Cove, Hybrid
}

public readonly record struct Rgb(double R, double G, double B)
{
    public static Rgb Hex(uint hex) => new(((hex >> 16) & 0xFF) / 255.0, ((hex >> 8) & 0xFF) / 255.0, (hex & 0xFF) / 255.0);
    public SKColor Color(double alpha = 1) => new((byte)Math.Round(R * 255), (byte)Math.Round(G * 255), (byte)Math.Round(B * 255), (byte)Math.Round(alpha * 255));
    public Rgb Scaled(double k) => new(Math.Min(1, R * k), Math.Min(1, G * k), Math.Min(1, B * k));
    public Rgb Mix(Rgb other, double t) => new(R + (other.R - R) * t, G + (other.G - G) * t, B + (other.B - B) * t);

    /// WCAG relative luminance.
    public double Luminance
    {
        get
        {
            static double C(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            return 0.2126 * C(R) + 0.7152 * C(G) + 0.0722 * C(B);
        }
    }

    public double Hue
    {
        get
        {
            var mx = Math.Max(R, Math.Max(G, B)); var mn = Math.Min(R, Math.Min(G, B)); var d = mx - mn;
            if (d <= 0.0001) return 0;
            double h;
            if (mx == R) h = (G - B) / d;
            else if (mx == G) h = (B - R) / d + 2;
            else h = (R - G) / d + 4;
            h *= 60;
            return h < 0 ? h + 360 : h;
        }
    }

    public double Saturation
    {
        get
        {
            var mx = Math.Max(R, Math.Max(G, B));
            return mx == 0 ? 0 : (mx - Math.Min(R, Math.Min(G, B))) / mx;
        }
    }
}

/// The few colours a miniature of a wall needs; the full drawing recipe uses the same colours.
public sealed record StyleLook(uint Wall, uint? Frame, uint? Mat, double FrameW, double MatW, (uint Top, uint Bottom) Floor)
{
    public bool Dark => Rgb.Hex(Wall).Luminance < 0.18;
}

public static class GalleryStyles
{
    public static WallTone Tone(this GalleryStyle style) => style switch
    {
        GalleryStyle.WhiteCube or GalleryStyle.Floater or GalleryStyle.Washi or GalleryStyle.Concrete or GalleryStyle.Gallery
            or GalleryStyle.Linen or GalleryStyle.Sage or GalleryStyle.Stone or GalleryStyle.Dove or GalleryStyle.Oak => WallTone.Light,
        _ => WallTone.Dark,
    };

    public static IReadOnlyList<GalleryStyle> Styles(WallTone tone) => Enum.GetValues<GalleryStyle>().Where(s => s.Tone() == tone).ToArray();

    /// The wall of the other tone that keeps the same character.
    public static GalleryStyle Counterpart(this GalleryStyle style) => style switch
    {
        GalleryStyle.Salon => GalleryStyle.Linen,
        GalleryStyle.Oxblood => GalleryStyle.Linen,
        GalleryStyle.Darkroom => GalleryStyle.WhiteCube,
        GalleryStyle.Midnight => GalleryStyle.Floater,
        GalleryStyle.Brick => GalleryStyle.Concrete,
        GalleryStyle.Slats => GalleryStyle.Stone,
        GalleryStyle.Slate => GalleryStyle.Gallery,
        GalleryStyle.Forest => GalleryStyle.Sage,
        GalleryStyle.WhiteCube => GalleryStyle.Darkroom,
        GalleryStyle.Floater => GalleryStyle.Midnight,
        GalleryStyle.Washi => GalleryStyle.Slats,
        GalleryStyle.Concrete => GalleryStyle.Brick,
        GalleryStyle.Gallery => GalleryStyle.Slate,
        GalleryStyle.Linen => GalleryStyle.Salon,
        GalleryStyle.Sage => GalleryStyle.Forest,
        GalleryStyle.Stone => GalleryStyle.Slats,
        GalleryStyle.Dove => GalleryStyle.Brinjal,
        GalleryStyle.Oak => GalleryStyle.Walnut,
        GalleryStyle.Brinjal => GalleryStyle.Dove,
        GalleryStyle.Rijks => GalleryStyle.Gallery,
        GalleryStyle.Walnut => GalleryStyle.Oak,
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };

    public static GalleryStyle AdaptedTo(this GalleryStyle style, WallTone tone) => style.Tone() == tone ? style : style.Counterpart();

    public static Lighting DefaultLighting(this GalleryStyle style) => style switch
    {
        GalleryStyle.Floater or GalleryStyle.WhiteCube or GalleryStyle.Washi or GalleryStyle.Gallery or GalleryStyle.Sage or GalleryStyle.Dove => Lighting.Wash,
        GalleryStyle.Darkroom or GalleryStyle.Midnight or GalleryStyle.Brick or GalleryStyle.Slate or GalleryStyle.Oxblood => Lighting.Spot,
        GalleryStyle.Salon or GalleryStyle.Slats or GalleryStyle.Linen or GalleryStyle.Forest => Lighting.PictureLight,
        GalleryStyle.Concrete => Lighting.Skylight,
        GalleryStyle.Stone or GalleryStyle.Oak => Lighting.Vault,
        GalleryStyle.Brinjal => Lighting.DarkSpot,
        GalleryStyle.Rijks => Lighting.Hybrid,
        GalleryStyle.Walnut => Lighting.Candle,
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };

    public static StyleLook Look(this GalleryStyle style) => style switch
    {
        GalleryStyle.Floater => new(0xDDD8CF, 0x3B2D23, null, 7, 0, (0x8A6A4C, 0x5A4330)),
        GalleryStyle.WhiteCube => new(0xEFECE6, 0xCDB894, 0xFBFAF6, 4, 18, (0xB9B4AA, 0x8F8A80)),
        GalleryStyle.Washi => new(0xE8E1D2, 0xC9A97A, 0xF5F0E4, 4, 12, (0xB8A27E, 0x8C7656)),
        GalleryStyle.Concrete => new(0xB6B5B0, null, null, 0, 0, (0x8E8D88, 0x6A6965)),
        GalleryStyle.Gallery => new(0xCFCCC3, 0x2B2B2D, 0xF7F6F2, 4, 14, (0x9C8F7C, 0x6E6455)),
        GalleryStyle.Linen => new(0xCFC3AF, 0xC9A24A, null, 11, 0, (0x8A6A4C, 0x5A4330)),
        GalleryStyle.Sage => new(0xC2C9BF, 0xB89255, null, 8, 0, (0x8C7A60, 0x5E5040)),
        GalleryStyle.Stone => new(0xE2D8C5, 0x6B5236, 0xF4EFE4, 5, 12, (0xBFB3A0, 0x958A78)),
        GalleryStyle.Dove => new(0xBBB1AB, 0xCDB27A, null, 7, 0, (0x8E7E70, 0x645850)),
        GalleryStyle.Oak => new(0xD4BC9A, 0x1D1D1F, 0xF7F4EC, 4, 14, (0xA48A68, 0x7A6448)),
        GalleryStyle.Brinjal => new(0x513438, 0xCDB27A, null, 8, 0, (0x3A2622, 0x1E1412)),
        GalleryStyle.Rijks => new(0x424346, 0xC9A24A, null, 11, 0, (0x4A3A2C, 0x241C15)),
        GalleryStyle.Walnut => new(0x3A2B22, 0xC9A24A, null, 11, 0, (0x2A1E16, 0x140E0A)),
        GalleryStyle.Salon => new(0x263A2E, 0xC9A24A, null, 12, 0, (0x5A3B25, 0x2E1E13)),
        GalleryStyle.Darkroom => new(0x1B1C1E, 0x2A2A2D, 0xF3F1EC, 4, 20, (0x2A2A2C, 0x111112)),
        GalleryStyle.Midnight => new(0x172338, 0xB89255, null, 4, 0, (0x1A1F2A, 0x0B0E14)),
        GalleryStyle.Brick => new(0x8C4B3B, 0x1D1D1F, 0xF4F1EA, 4, 16, (0x4A3A30, 0x2A211B)),
        GalleryStyle.Slats => new(0xA77B4F, 0x1D1D1F, 0xF3EEE2, 4, 14, (0x3A2A1C, 0x22180F)),
        GalleryStyle.Slate => new(0x3D4E57, 0xB89255, null, 10, 0, (0x3A2E24, 0x1E1812)),
        GalleryStyle.Oxblood => new(0x5B2224, 0xC9A24A, null, 12, 0, (0x4A2E1E, 0x24160E)),
        GalleryStyle.Forest => new(0x293D34, 0xC9A24A, null, 11, 0, (0x4A3524, 0x241A11)),
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };
}


internal readonly record struct FrameBand(double Width, Rgb Color, double Gloss, double MinPt, double MaxPt);

internal enum WallPattern { Plain, Formwork, Brick, Slats, Washi, Fabric, Travertine, Planks, Panels }

internal sealed class Recipe
{
    public required Rgb Wall { get; init; }
    public required IReadOnlyList<FrameBand> Frame { get; init; }
    public double FloaterGap { get; init; }
    public double Mat { get; init; }
    public double MatBottom { get; init; } = 1;
    public Rgb MatColor { get; init; } = Rgb.Hex(0xF6F3EC);
    public double PanelDepth { get; init; }
    public required double Cloud { get; init; }
    public required double Grain { get; init; }
    public WallPattern Pattern { get; init; } = WallPattern.Plain;
    public required LabelMaterial Label { get; init; }
    public required double MaxW { get; init; }
    public required double MaxH { get; init; }

    private static FrameBand B(double width, uint color, double gloss, double min, double max) => new(width, Rgb.Hex(color), gloss, min, max);
    private static readonly IReadOnlyList<FrameBand> Gilt =
    [
        B(.016, 0x6B4E1F, .30, 5, 12), B(.024, 0xC9A24A, .45, 8, 18), B(.018, 0x8A6828, -.30, 6, 13),
        B(.012, 0xDDBE6C, .40, 4, 9), B(.006, 0x4A3616, .10, 2, 4),
    ];
    private static readonly IReadOnlyList<FrameBand> SlimGilt =
    [
        B(.010, 0x6B4E1F, .30, 3, 7), B(.016, 0xC9A24A, .45, 5, 11), B(.006, 0x4A3616, .10, 2, 4),
    ];
    private static IReadOnlyList<FrameBand> SlimChampagneGilt() => SlimGilt.Select(b => b with { Color = b.Color.Mix(Rgb.Hex(0xE8D9B0), .35) }).ToArray();

    public static Recipe Make(GalleryStyle style, Palette p)
    {
        var look = style.Look();
        return style switch
        {
            GalleryStyle.Floater => new Recipe { Wall = p.Chroma < .08 ? Rgb.Hex(0xDDD8CF) : Rgb.Hex(0xDDD8CF).Mix(p.Average, .10), Frame = [B(.022, 0x3B2D23, .22, 8, 15)], FloaterGap = .013, Cloud = .11, Grain = .065, Label = LabelMaterial.Rule, MaxW = .70, MaxH = .80 },
            GalleryStyle.WhiteCube => new Recipe { Wall = Rgb.Hex(0xEFECE6), Frame = [B(.012, 0xCDB894, .16, 5, 9)], Mat = .15, MatBottom = 1.18, Cloud = .05, Grain = .035, Label = LabelMaterial.Print, MaxW = .66, MaxH = .82 },
            GalleryStyle.Salon => new Recipe { Wall = SalonWall(p.DominantHue), Frame = Gilt, Cloud = .10, Grain = .09, Label = LabelMaterial.IvoryCard, MaxW = .64, MaxH = .78 },
            GalleryStyle.Darkroom => new Recipe { Wall = Rgb.Hex(0x1B1C1E), Frame = [B(.009, 0x2A2A2D, .35, 4, 7)], Mat = .17, MatBottom = 1.22, MatColor = Rgb.Hex(0xF3F1EC), Cloud = .06, Grain = .05, Label = LabelMaterial.Acrylic, MaxW = .64, MaxH = .80 },
            GalleryStyle.Concrete => new Recipe { Wall = Rgb.Hex(0xB6B5B0), Frame = [], PanelDepth = 7, Cloud = .22, Grain = .11, Pattern = WallPattern.Formwork, Label = LabelMaterial.Print, MaxW = .74, MaxH = .82 },
            GalleryStyle.Washi => new Recipe { Wall = Rgb.Hex(0xE8E1D2), Frame = [B(.010, 0xC9A97A, .12, 4, 8)], Mat = .10, MatBottom = 1.10, MatColor = Rgb.Hex(0xF5F0E4), Cloud = .07, Grain = .05, Pattern = WallPattern.Washi, Label = LabelMaterial.Print, MaxW = .66, MaxH = .80 },
            GalleryStyle.Brick => new Recipe { Wall = Rgb.Hex(0x8C4B3B), Frame = [B(.010, 0x1D1D1F, .30, 4, 8)], Mat = .13, MatBottom = 1.15, MatColor = Rgb.Hex(0xF4F1EA), Cloud = .10, Grain = .10, Pattern = WallPattern.Brick, Label = LabelMaterial.Acrylic, MaxW = .64, MaxH = .78 },
            GalleryStyle.Slats => new Recipe { Wall = Rgb.Hex(0xA77B4F), Frame = [B(.010, 0x1D1D1F, .30, 4, 8)], Mat = .12, MatBottom = 1.15, MatColor = Rgb.Hex(0xF3EEE2), Cloud = .05, Grain = .07, Pattern = WallPattern.Slats, Label = LabelMaterial.IvoryCard, MaxW = .64, MaxH = .78 },
            GalleryStyle.Midnight => new Recipe { Wall = Rgb.Hex(0x172338), Frame = [B(.012, 0x14161C, .25, 5, 9), B(.005, 0xB89255, .45, 2, 4)], FloaterGap = .012, Cloud = .10, Grain = .06, Label = LabelMaterial.Print, MaxW = .66, MaxH = .78 },
            GalleryStyle.Gallery => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = [B(.008, 0x2B2B2D, .30, 4, 7)], Mat = .14, MatBottom = 1.15, MatColor = Rgb.Hex(0xF7F6F2), Cloud = .05, Grain = .035, Label = LabelMaterial.Print, MaxW = .66, MaxH = .80 },
            GalleryStyle.Linen => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = Gilt, Cloud = .06, Grain = .05, Pattern = WallPattern.Fabric, Label = LabelMaterial.IvoryCard, MaxW = .64, MaxH = .78 },
            GalleryStyle.Sage => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = SlimGilt, Cloud = .08, Grain = .05, Label = LabelMaterial.Print, MaxW = .66, MaxH = .80 },
            GalleryStyle.Stone => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = [B(.012, 0x6B5236, .20, 5, 9)], Mat = .11, MatBottom = 1.12, MatColor = Rgb.Hex(0xF4EFE4), Cloud = .12, Grain = .07, Pattern = WallPattern.Travertine, Label = LabelMaterial.Print, MaxW = .66, MaxH = .80 },
            GalleryStyle.Slate => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = Gilt, Cloud = .09, Grain = .07, Label = LabelMaterial.Print, MaxW = .64, MaxH = .78 },
            GalleryStyle.Dove => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = SlimChampagneGilt(), Cloud = .07, Grain = .05, Label = LabelMaterial.Print, MaxW = .66, MaxH = .80 },
            GalleryStyle.Oak => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = [B(.009, 0x1D1D1F, .30, 4, 7)], Mat = .14, MatBottom = 1.15, MatColor = Rgb.Hex(0xF7F4EC), Cloud = .04, Grain = .05, Pattern = WallPattern.Planks, Label = LabelMaterial.Print, MaxW = .64, MaxH = .78 },
            GalleryStyle.Brinjal => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = SlimGilt, Cloud = .08, Grain = .06, Label = LabelMaterial.IvoryCard, MaxW = .62, MaxH = .76 },
            GalleryStyle.Rijks => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = Gilt, Cloud = .07, Grain = .06, Label = LabelMaterial.Print, MaxW = .64, MaxH = .78 },
            GalleryStyle.Walnut => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = Gilt, Cloud = .05, Grain = .06, Pattern = WallPattern.Panels, Label = LabelMaterial.IvoryCard, MaxW = .62, MaxH = .76 },
            GalleryStyle.Oxblood => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = Gilt, Cloud = .08, Grain = .07, Pattern = WallPattern.Fabric, Label = LabelMaterial.IvoryCard, MaxW = .64, MaxH = .78 },
            GalleryStyle.Forest => new Recipe { Wall = Rgb.Hex(look.Wall), Frame = Gilt, Cloud = .10, Grain = .08, Label = LabelMaterial.IvoryCard, MaxW = .64, MaxH = .78 },
            _ => throw new ArgumentOutOfRangeException(nameof(style)),
        };
    }

    private static Rgb SalonWall(double hue) =>
        hue < 50 || hue >= 330 ? Rgb.Hex(0x263A2E) : hue < 170 ? Rgb.Hex(0x5A2024) : hue < 280 ? Rgb.Hex(0x4A2A22) : Rgb.Hex(0x1F2B3C);
}

internal sealed class Palette
{
    public Rgb Average { get; }
    public double DominantHue { get; }
    public double Chroma { get; }

    public Palette(SKBitmap image)
    {
        const int n = 32;
        var bins = new double[12];
        double sr = 0, sg = 0, sb = 0, sat = 0;
        for (var y = 0; y < n; y++)
        for (var x = 0; x < n; x++)
        {
            var px = image.GetPixel(Math.Min(image.Width - 1, x * image.Width / n), Math.Min(image.Height - 1, y * image.Height / n));
            var c = new Rgb(px.Red / 255.0, px.Green / 255.0, px.Blue / 255.0);
            sr += c.R; sg += c.G; sb += c.B;
            var s = c.Saturation; var v = Math.Max(c.R, Math.Max(c.G, c.B));
            sat += s;
            if (s > .15 && v > .15) bins[(int)(c.Hue / 30) % 12] += s * v;
        }
        var count = n * n;
        Average = new Rgb(sr / count, sg / count, sb / count);
        Chroma = sat / count;
        var best = 0;
        for (var i = 1; i < bins.Length; i++) if (bins[i] > bins[best]) best = i;
        DominantHue = best * 30 + 15;
    }
}
