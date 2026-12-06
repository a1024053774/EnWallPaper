import CoreGraphics

/// Frame + mat thickness around the picture, as fractions of the picture's short side.
public struct Surround: Sendable {
    public var top: CGFloat, left: CGFloat, bottom: CGFloat, right: CGFloat
    public init(top: CGFloat, left: CGFloat, bottom: CGFloat, right: CGFloat) {
        self.top = top; self.left = left; self.bottom = bottom; self.right = right
    }
    public static func uniform(_ v: CGFloat) -> Surround { .init(top: v, left: v, bottom: v, right: v) }
    public static let none = Surround.uniform(0)
}

/// Where everything lands on the wall, in points (origin bottom-left, like CoreGraphics).
public struct Hanging: Sendable {
    public var picture: CGRect      // the artwork itself
    public var outer: CGRect        // outer edge of frame (== picture when unframed)
    public var label: CGRect?       // wall label, never overlapping `outer`
    public var compactLabel: Bool   // only artist + title fit
    public var labelSide: LabelSide
}

public enum LabelSide: Sendable { case left, right, below, none }

/// Hangs a picture on the visible wall (between menu bar and Dock) and finds room for its label.
///
/// The user's label position is read relative to the picture, as in a museum:
/// left corners → left of the frame, right corners → right of the frame, top/bottom → aligned with the
/// frame's top/bottom edge, bottom-centre → under the frame. If that side is too cramped (portrait picture
/// on a narrow screen, panorama on a wide one) the label moves to the other placement that keeps the picture
/// larger, and if even that leaves the picture under half the wall, the label shrinks to artist + title.
public enum Hanger {
    public struct LabelMetrics: Sendable {
        public var width: CGFloat
        public var fullHeight: CGFloat
        public var compactHeight: CGFloat
        public init(width: CGFloat, fullHeight: CGFloat, compactHeight: CGFloat) {
            self.width = width; self.fullHeight = fullHeight; self.compactHeight = compactHeight
        }
    }

    public static func hang(wall: CGRect, aspect: CGFloat, surround: Surround, maxWidth: CGFloat, maxHeight: CGFloat,
                            label: LabelMetrics?, position: CaptionPosition, opticalLift: CGFloat = 0.04) -> Hanging {
        let margin = max(28, min(wall.width, wall.height) * 0.05)
        let gap = max(32, wall.width * 0.03)
        let inner = wall.insetBy(dx: margin, dy: margin)

        // Outer frame size per unit of picture height (both grow linearly with it).
        let short = min(aspect, 1)
        let perW = aspect + (surround.left + surround.right) * short
        let perH = 1 + (surround.top + surround.bottom) * short
        func fit(_ w: CGFloat, _ h: CGFloat) -> CGFloat {
            max(0, min(w / perW, h / perH, inner.width * maxWidth / perW, inner.height * maxHeight / perH))
        }

        guard let label, position != .off else {
            return place(h: fit(inner.width, inner.height), in: inner, side: .none, label: nil, compact: false,
                         position: position, gap: gap, aspect: aspect, surround: surround, perW: perW, perH: perH, lift: opticalLift)
        }

        let preferred: LabelSide = {
            switch position {
            case .topLeft, .bottomLeft: return .left
            case .topRight, .bottomRight: return .right
            default: return .below
            }
        }()
        let alternative: LabelSide = preferred == .below ? .right : .below
        func size(_ side: LabelSide, _ labelH: CGFloat) -> CGFloat {
            side == .below ? fit(inner.width, inner.height - labelH - gap) : fit(inner.width - label.width - gap, inner.height)
        }

        var side = preferred, compact = false
        var h = size(preferred, label.fullHeight)
        let alt = size(alternative, label.fullHeight)
        if h < alt * 0.8 { side = alternative; h = alt }          // the preferred side squeezes the picture too much
        if h * perH < inner.height * 0.5 {                       // still small: shorten the label
            compact = true
            let a = size(preferred, label.compactHeight), b = size(alternative, label.compactHeight)
            if a >= b * 0.8 { side = preferred; h = a } else { side = alternative; h = b }
        }
        return place(h: h, in: inner, side: side, label: label, compact: compact, position: position,
                     gap: gap, aspect: aspect, surround: surround, perW: perW, perH: perH, lift: opticalLift)
    }

    static func place(h: CGFloat, in inner: CGRect, side: LabelSide, label: LabelMetrics?, compact: Bool, position: CaptionPosition,
                      gap: CGFloat, aspect: CGFloat, surround: Surround, perW: CGFloat, perH: CGFloat, lift: CGFloat) -> Hanging {
        let outerSize = CGSize(width: h * perW, height: h * perH)
        let labelSize = label.map { CGSize(width: $0.width, height: compact ? $0.compactHeight : $0.fullHeight) } ?? .zero

        // Centre the frame on the wall; galleries hang slightly above centre (optical centre).
        var outer = CGRect(x: inner.midX - outerSize.width / 2,
                           y: inner.midY - outerSize.height / 2 + inner.height * lift, width: outerSize.width, height: outerSize.height)
        var labelRect: CGRect?
        switch side {
        case .left, .right:
            // Keep the frame centred if the label fits beside it; otherwise slide the pair together.
            let need = labelSize.width + gap
            if side == .right, outer.maxX + need > inner.maxX { outer.origin.x = inner.maxX - need - outer.width }
            if side == .left, outer.minX - need < inner.minX { outer.origin.x = inner.minX + need }
            let x = side == .right ? outer.maxX + gap : outer.minX - gap - labelSize.width
            let top = position == .topLeft || position == .topRight
            let y = top ? outer.maxY - labelSize.height : outer.minY
            labelRect = CGRect(x: x, y: y, width: labelSize.width, height: labelSize.height)
        case .below:
            let total = outer.height + gap + labelSize.height
            // Clamp the frame and label together: clamping them one by one later would slide the frame onto the label
            // when the lifted group pokes past the top (a tall picture on a portrait screen at a large size).
            let groupY = min(inner.midY - total / 2 + inner.height * lift * 0.5, inner.maxY - total)
            outer.origin.y = groupY + labelSize.height + gap
            labelRect = CGRect(x: outer.midX - labelSize.width / 2, y: groupY, width: labelSize.width, height: labelSize.height)
        case .none:
            break
        }
        // Clamp everything into the visible wall.
        outer.origin.y = min(max(outer.minY, inner.minY), inner.maxY - outer.height)
        if var l = labelRect {
            l.origin.y = min(max(l.minY, inner.minY), inner.maxY - l.height)
            l.origin.x = min(max(l.minX, inner.minX), inner.maxX - l.width)
            labelRect = l
        }
        let short = min(aspect, 1) * h
        let picture = CGRect(x: outer.minX + surround.left * short, y: outer.minY + surround.bottom * short,
                             width: aspect * h, height: h)
        return Hanging(picture: picture, outer: outer, label: labelRect, compactLabel: compact, labelSide: side)
    }
}
