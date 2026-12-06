namespace EnWallPaper.Core;

/// Geometry in the same coordinate convention as the macOS renderer: origin bottom-left, y grows upward.
public readonly record struct RectD(double X, double Y, double Width, double Height)
{
    public double MinX => X;
    public double MinY => Y;
    public double MaxX => X + Width;
    public double MaxY => Y + Height;
    public double MidX => X + Width / 2;
    public double MidY => Y + Height / 2;
    public SizeD Size => new(Width, Height);

    public RectD Inset(double dx, double dy) => new(X + dx, Y + dy, Math.Max(0, Width - dx * 2), Math.Max(0, Height - dy * 2));
    public RectD Offset(double dx, double dy) => new(X + dx, Y + dy, Width, Height);
    public RectD Union(RectD o)
    {
        var x0 = Math.Min(MinX, o.MinX); var y0 = Math.Min(MinY, o.MinY);
        var x1 = Math.Max(MaxX, o.MaxX); var y1 = Math.Max(MaxY, o.MaxY);
        return new RectD(x0, y0, x1 - x0, y1 - y0);
    }

    public bool Intersects(RectD o) => MinX < o.MaxX && MaxX > o.MinX && MinY < o.MaxY && MaxY > o.MinY;
    public bool Contains(double x, double y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
}

public readonly record struct SizeD(double Width, double Height);
public readonly record struct PointD(double X, double Y);
