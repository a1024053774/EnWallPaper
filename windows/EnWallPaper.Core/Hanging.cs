namespace EnWallPaper.Core;

/// Frame + mat thickness around the picture, as fractions of the picture's short side.
public sealed record Surround(double Top, double Left, double Bottom, double Right)
{
    public static Surround Uniform(double v) => new(v, v, v, v);
    public static readonly Surround None = Uniform(0);
}

/// Where everything lands on the wall, in points (origin bottom-left, like the macOS renderer).
public sealed record Hanging(RectD Picture, RectD Outer, RectD? Label, bool CompactLabel, LabelSide Side);

public enum LabelSide { Left, Right, Below, None }

/// Hangs a picture on the visible wall and finds room for its label. Ported line-for-line from macOS Hanger.
public static class Hanger
{
    public sealed record LabelMetrics(double Width, double FullHeight, double CompactHeight);

    public static Hanging Hang(RectD wall, double aspect, Surround surround, double maxWidth, double maxHeight,
                               LabelMetrics? label, CaptionPosition position, double opticalLift = 0.04)
    {
        var margin = Math.Max(28, Math.Min(wall.Width, wall.Height) * 0.05);
        var gap = Math.Max(32, wall.Width * 0.03);
        var inner = wall.Inset(margin, margin);

        // Outer frame size per unit of picture height (both grow linearly with it).
        var shortSide = Math.Min(aspect, 1);
        var perW = aspect + (surround.Left + surround.Right) * shortSide;
        var perH = 1 + (surround.Top + surround.Bottom) * shortSide;
        double Fit(double w, double h) => Math.Max(0, Math.Min(Math.Min(w / perW, h / perH), Math.Min(inner.Width * maxWidth / perW, inner.Height * maxHeight / perH)));

        if (label == null || position == CaptionPosition.Off)
        {
            return Place(Fit(inner.Width, inner.Height), inner, LabelSide.None, null, false, position, gap, aspect, surround, perW, perH, opticalLift);
        }

        var preferred = position switch
        {
            CaptionPosition.TopLeft or CaptionPosition.BottomLeft => LabelSide.Left,
            CaptionPosition.TopRight or CaptionPosition.BottomRight => LabelSide.Right,
            _ => LabelSide.Below,
        };
        var alternative = preferred == LabelSide.Below ? LabelSide.Right : LabelSide.Below;
        double Size(LabelSide side, double labelH) => side == LabelSide.Below
            ? Fit(inner.Width, inner.Height - labelH - gap)
            : Fit(inner.Width - label.Width - gap, inner.Height);

        var side = preferred;
        var compact = false;
        var h = Size(preferred, label.FullHeight);
        var alt = Size(alternative, label.FullHeight);
        if (h < alt * 0.8) { side = alternative; h = alt; }       // the preferred side squeezes the picture too much
        if (h * perH < inner.Height * 0.5)                          // still small: shorten the label
        {
            compact = true;
            var a = Size(preferred, label.CompactHeight);
            var b = Size(alternative, label.CompactHeight);
            if (a >= b * 0.8) { side = preferred; h = a; } else { side = alternative; h = b; }
        }
        return Place(h, inner, side, label, compact, position, gap, aspect, surround, perW, perH, opticalLift);
    }

    private static Hanging Place(double h, RectD inner, LabelSide side, LabelMetrics? label, bool compact, CaptionPosition position,
                                 double gap, double aspect, Surround surround, double perW, double perH, double lift)
    {
        var outerSize = new SizeD(h * perW, h * perH);
        var labelSize = label == null ? new SizeD(0, 0) : new SizeD(label.Width, compact ? label.CompactHeight : label.FullHeight);

        // Centre the frame on the wall; galleries hang slightly above centre (optical centre).
        var outerX = inner.MidX - outerSize.Width / 2;
        var outerY = inner.MidY - outerSize.Height / 2 + inner.Height * lift;
        RectD? labelRect = null;
        switch (side)
        {
            case LabelSide.Left:
            case LabelSide.Right:
            {
                // Keep the frame centred if the label fits beside it; otherwise slide the pair together.
                var need = labelSize.Width + gap;
                if (side == LabelSide.Right && outerX + outerSize.Width + need > inner.MaxX) outerX = inner.MaxX - need - outerSize.Width;
                if (side == LabelSide.Left && outerX - need < inner.MinX) outerX = inner.MinX + need;
                var x = side == LabelSide.Right ? outerX + outerSize.Width + gap : outerX - gap - labelSize.Width;
                var top = position is CaptionPosition.TopLeft or CaptionPosition.TopRight;
                var y = top ? outerY + outerSize.Height - labelSize.Height : outerY;
                labelRect = new RectD(x, y, labelSize.Width, labelSize.Height);
                break;
            }
            case LabelSide.Below:
            {
                var total = outerSize.Height + gap + labelSize.Height;
                // Clamp the frame and label together so the lifted group cannot slide onto the label.
                var groupY = Math.Min(inner.MidY - total / 2 + inner.Height * lift * 0.5, inner.MaxY - total);
                outerY = groupY + labelSize.Height + gap;
                labelRect = new RectD(outerX + outerSize.Width / 2 - labelSize.Width / 2, groupY, labelSize.Width, labelSize.Height);
                break;
            }
        }

        // Clamp everything into the visible wall.
        outerY = Math.Min(Math.Max(outerY, inner.MinY), inner.MaxY - outerSize.Height);
        if (labelRect is { } l)
        {
            var y = Math.Min(Math.Max(l.MinY, inner.MinY), inner.MaxY - l.Height);
            var x = Math.Min(Math.Max(l.MinX, inner.MinX), inner.MaxX - l.Width);
            labelRect = new RectD(x, y, l.Width, l.Height);
        }
        var outer = new RectD(outerX, outerY, outerSize.Width, outerSize.Height);
        var shortSide = Math.Min(aspect, 1) * h;
        var picture = new RectD(outer.MinX + surround.Left * shortSide, outer.MinY + surround.Bottom * shortSide, aspect * h, h);
        return new Hanging(picture, outer, labelRect, compact, side);
    }
}
