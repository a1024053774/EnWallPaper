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
