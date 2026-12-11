import AppKit
import CoreImage
import Accelerate

/// Gallery lighting as a pass over the finished scene: the light lands on the wall, the frame and the painting alike,
/// the room falls off outside it, and the fixture that makes it (track spots, wall washers, a brass picture lamp,
/// a skylight's window patch) is drawn where it would hang.
enum Lights {
    /// CIContext is immutable after creation and intended to be shared; keeping one avoids repeated setup for inverted masks.
    static let ciContext = CIContext()

    struct Scene {
        let bounds: CGRect      // whole screen
        let wall: CGRect        // between menu bar and Dock
        let outer: CGRect       // frame's outer edge
        let picture: CGRect
        let u: CGFloat
        let dark: Bool
    }

    static let warm = RGB(hex: 0xFFE2B8)    // ~2700K
    static let soft = RGB(hex: 0xFFEFD4)    // ~2900K
    static let sky = RGB(hex: 0xEEF3FF)

    static func apply(_ light: Lighting, _ s: Scene, ctx: CGContext) {
        switch light {
        case .off, .auto: return
        case .spot: spot(s, ctx)
        case .wash: wash(s, ctx)
        case .pictureLight: lamp(s, ctx)
        case .skylight: skylight(s, ctx)
        case .framing: framing(s, ctx)
        case .vault: vault(s, ctx)
        case .darkSpot: spot(s, ctx, spread: 0.78, shade: s.dark ? 0.84 : 0.74, tint: RGB(hex: 0xFFD7B3))
        case .sideWindow: sideWindow(s, ctx)
        case .luminous: luminous(s, ctx)
        case .candle: candle(s, ctx)
        case .cove: cove(s, ctx)
        case .hybrid:
            vault(s, ctx, strength: 0.55)
            spot(s, ctx, spread: 1.05, shade: s.dark ? 0.40 : 0.30, tint: RGB(hex: 0xFFECDB))
        }
    }

    /// Fixtures sit just under the menu bar; this keeps the track clear of a label hung high.
    static func ceiling(_ s: Scene) -> CGFloat { s.wall.maxY }

    // MARK: track spots

    /// Number of spots aimed at the work: one for upright or square works, two or three along a long one.
    static func spotCount(_ r: CGRect) -> Int {
        let a = r.width / r.height
        return a > 2.3 ? 3 : a > 1.35 ? 2 : 1
    }

    /// Track spots. `spread` widens or tightens the pools, `shade` is how far the room outside them falls (the dark-room
    /// variant is tighter and darker), `tint` the light's colour.
    static func spot(_ s: Scene, _ ctx: CGContext, spread: CGFloat = 1, shade shadeAlpha: CGFloat? = nil, tint: RGB = warm) {
        let warm = tint
        let u = s.u, o = s.outer
        let n = spotCount(o)
        let xs = (0..<n).map { o.minX + o.width * (CGFloat($0) + 0.5) / CGFloat(n) }
        let rx = (o.width / CGFloat(n) * 0.50 + 40 * u) * spread, ry = (o.height * 0.56 + 40 * u) * spread
        let cy = o.midY + o.height * 0.14
        let pools = xs.map { CGRect(x: $0 - rx, y: cy - ry, width: rx * 2, height: ry * 2) }

        // 1. The room falls into shade outside the pools — wall, frame and painting alike.
        let edge = s.dark ? RGB(hex: 0x040404) : RGB(hex: 0x1E1914)
        let shade = mask(s.bounds, blur: 70 * u, invert: true) { m in for p in pools { m.fillEllipse(in: p) } }
        paint(ctx, s.bounds, mask: shade, color: edge.cg(shadeAlpha ?? (s.dark ? 0.66 : 0.56)), blend: .multiply)

        // 2. Warm light on the wall around the frame, and a hot spot on the painting itself.
        let core = mask(s.bounds, blur: 46 * u) { m in for p in pools { m.fillEllipse(in: p.insetBy(dx: rx * 0.18, dy: ry * 0.18)) } }
        paint(ctx, s.bounds, mask: core, color: warm.cg(s.dark ? 0.30 : 0.24), blend: .screen, excluding: o)
        paint(ctx, o, mask: core, maskRect: s.bounds, color: warm.cg(0.60), blend: .softLight)
        paint(ctx, o, mask: core, maskRect: s.bounds, color: warm.cg(0.09), blend: .screen)

        // 3. Beams through the air from each lens, then the fixtures on their track.
        let lensY = ceiling(s) - 50 * u
        let beams = mask(s.bounds, blur: 9 * u) { m in
            for x in xs {
                let top = CGPoint(x: x, y: lensY), bottomY = max(o.midY, o.minY + o.height * 0.35)
                let half = min(rx * 0.85, o.width / CGFloat(n) * 0.5 + 30 * u)
                fade(m, [CGPoint(x: top.x - 7 * u, y: top.y), CGPoint(x: top.x + 7 * u, y: top.y),
                         CGPoint(x: x + half, y: bottomY), CGPoint(x: x - half, y: bottomY)],
                     from: top.y, to: bottomY)
            }
        }
        paint(ctx, s.bounds, mask: beams, color: warm.cg(s.dark ? 0.16 : 0.15), blend: .screen)
        drawTrack(s, xs: xs, ctx: ctx)
    }

    // MARK: framing projector

    /// A projector whose shutters cut the beam to the frame: the work glows, the wall around it is about three stops
    /// darker, and almost no light spills.
    static func framing(_ s: Scene, _ ctx: CGContext) {
        let u = s.u, o = s.outer
        let tint = RGB(hex: 0xFFECDB)
        let edge = s.dark ? RGB(hex: 0x030303) : RGB(hex: 0x15120F)
        let outside = mask(s.bounds, blur: 3 * u, invert: true) { m in m.fill(o.insetBy(dx: -2 * u, dy: -2 * u)) }
        paint(ctx, s.bounds, mask: outside, color: edge.cg(s.dark ? 0.80 : 0.74), blend: .multiply)
        paint(ctx, o, mask: invertMask(outside), maskRect: s.bounds, color: tint.cg(0.30), blend: .softLight)
        paint(ctx, o, mask: invertMask(outside), maskRect: s.bounds, color: tint.cg(0.05), blend: .screen)
        drawTrack(s, xs: [o.midX], ctx: ctx)
    }

    // MARK: vault daylight

    /// Daylight filtered through a vault or louvres (Kimbell, Beyeler): a broad silvery light from above that fades
    /// gently down the wall, no patch, no fixture.
    static func vault(_ s: Scene, _ ctx: CGContext, strength k: CGFloat = 1) {
        let b = s.bounds
        let day = RGB(hex: 0xFFF7F0)
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                           colors: [day.cg((s.dark ? 0.20 : 0.26) * k), day.cg(0.06 * k), day.cg(0)] as CFArray, locations: [0, 0.45, 1])!
        ctx.saveGState(); ctx.setBlendMode(.screen)
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: b.maxY), end: CGPoint(x: 0, y: 0), options: [])
        ctx.restoreGState()
        let shade = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                               colors: [RGB(0, 0, 0).cg(0), RGB(hex: 0x1E1C1A).cg((s.dark ? 0.30 : 0.20) * k)] as CFArray, locations: [0.4, 1])!
        ctx.saveGState(); ctx.setBlendMode(.multiply)
        ctx.drawLinearGradient(shade, start: CGPoint(x: 0, y: b.maxY), end: CGPoint(x: 0, y: 0), options: [])
        ctx.restoreGState()
        // The reflector's glow along the ceiling line.
        Gallery.ellipse(ctx, center: CGPoint(x: b.midX, y: ceiling(s)), rx: b.width * 0.7, ry: 60 * s.u, blend: .screen,
                        stops: [(0, day.cg(0.22 * k)), (1, day.cg(0))])
    }

    // MARK: side window

    /// North light from a tall window to the left (the Mauritshuis cabinets): a cool, soft wash fading across the room
    /// from left to right, with no hard window bars.
    static func sideWindow(_ s: Scene, _ ctx: CGContext) {
        let b = s.bounds
        let north = RGB(hex: 0xFAFAFF)
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                           colors: [north.cg(s.dark ? 0.26 : 0.32), north.cg(0.08), north.cg(0)] as CFArray, locations: [0, 0.5, 1])!
        ctx.saveGState(); ctx.setBlendMode(.screen)
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: b.maxY * 0.85), end: CGPoint(x: b.width, y: b.height * 0.35), options: [])
        ctx.restoreGState()
        let shade = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                               colors: [RGB(0, 0, 0).cg(0), RGB(hex: 0x22252C).cg(s.dark ? 0.42 : 0.32)] as CFArray, locations: [0.25, 1])!
        ctx.saveGState(); ctx.setBlendMode(.multiply)
        ctx.drawLinearGradient(shade, start: CGPoint(x: 0, y: b.midY), end: CGPoint(x: b.width, y: b.midY), options: [])
        ctx.restoreGState()
        paint(ctx, s.outer, mask: mask(b, blur: 80 * s.u) { m in m.fill(CGRect(x: 0, y: 0, width: s.outer.midX, height: b.height)) },
              maskRect: b, color: north.cg(0.30), blend: .softLight)
    }

    // MARK: luminous ceiling

    /// A ceiling of etched glass (Kunsthaus Bregenz): even, shadowless white light; only the very top of the wall is a
    /// touch brighter.
    static func luminous(_ s: Scene, _ ctx: CGContext) {
        let b = s.bounds, u = s.u
        let white = RGB(hex: 0xFFFFFD)
        ctx.saveGState(); ctx.setBlendMode(.screen); ctx.setFillColor(white.cg(s.dark ? 0.05 : 0.07)); ctx.fill(b); ctx.restoreGState()
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                           colors: [white.cg(0.20), white.cg(0)] as CFArray, locations: [0, 1])!
        ctx.saveGState(); ctx.setBlendMode(.screen)
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: ceiling(s)), end: CGPoint(x: 0, y: ceiling(s) - 140 * u), options: [])
        ctx.restoreGState()
        let edge = RGB(hex: 0x1E1C1A)
        let floor = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [edge.cg(0), edge.cg(0.12)] as CFArray, locations: [0.6, 1])!
        ctx.saveGState(); ctx.setBlendMode(.multiply)
        ctx.drawLinearGradient(floor, start: CGPoint(x: 0, y: b.maxY), end: CGPoint(x: 0, y: 0), options: [])
        ctx.restoreGState()
        // The glowing ceiling edge itself.
        ctx.setFillColor(white.cg(0.85)); ctx.fill(CGRect(x: 0, y: ceiling(s) - 3 * u, width: b.width, height: 3 * u))
    }

    // MARK: candle

    /// A historic house after dark: a warm low light from a sconce to the lower left of the frame, the room deep in shadow.
    static func candle(_ s: Scene, _ ctx: CGContext) {
        let u = s.u, o = s.outer
        let flame = RGB(hex: 0xFFCE9E)
        let sconce = CGPoint(x: max(s.wall.minX + 40 * u, o.minX - 70 * u), y: o.minY + o.height * 0.22)
        let center = CGPoint(x: o.minX + o.width * 0.30, y: o.minY + o.height * 0.30)
        let r = max(o.width, o.height) * 0.95
        let pool = CGRect(x: center.x - r, y: center.y - r * 0.9, width: r * 2, height: r * 1.8)
        let edge = s.dark ? RGB(hex: 0x050302) : RGB(hex: 0x1A120A)
        paint(ctx, s.bounds, mask: mask(s.bounds, blur: 120 * u, invert: true) { m in m.fillEllipse(in: pool) },
              color: edge.cg(s.dark ? 0.82 : 0.76), blend: .multiply)
        let glow = mask(s.bounds, blur: 90 * u) { m in m.fillEllipse(in: pool.insetBy(dx: r * 0.3, dy: r * 0.3)) }
        paint(ctx, s.bounds, mask: glow, color: flame.cg(s.dark ? 0.22 : 0.18), blend: .screen, excluding: o)
        paint(ctx, o, mask: glow, maskRect: s.bounds, color: flame.cg(0.55), blend: .softLight)
        // Brass sconce and flame.
        let brass = RGB(hex: 0xB8924A)
        ctx.saveGState()
        ctx.setShadow(offset: CGSize(width: 2 * u, height: -3 * u), blur: 6 * u, color: RGB(0, 0, 0).cg(0.45))
        ctx.setFillColor(brass.scaled(0.8).cg()); ctx.fill(CGRect(x: sconce.x - 9 * u, y: sconce.y - 26 * u, width: 18 * u, height: 4 * u))
        ctx.setFillColor(brass.cg()); ctx.fill(CGRect(x: sconce.x - 2 * u, y: sconce.y - 38 * u, width: 4 * u, height: 14 * u))
        ctx.setFillColor(RGB(hex: 0xF3EAD8).cg()); ctx.fill(CGRect(x: sconce.x - 3.5 * u, y: sconce.y - 22 * u, width: 7 * u, height: 22 * u))
        ctx.restoreGState()
        Gallery.ellipse(ctx, center: CGPoint(x: sconce.x, y: sconce.y + 6 * u), rx: 60 * u, ry: 60 * u, blend: .screen,
                        stops: [(0, flame.cg(0.55)), (0.3, flame.cg(0.15)), (1, flame.cg(0))])
        Gallery.ellipse(ctx, center: CGPoint(x: sconce.x, y: sconce.y + 6 * u), rx: 3 * u, ry: 7 * u, blend: .normal,
                        stops: [(0, RGB(hex: 0xFFF6DA).cg()), (0.7, RGB(hex: 0xFFB347).cg()), (1, RGB(hex: 0xFF8C1A).cg(0))])
    }

    // MARK: cove

    /// Hidden coves light the vault, and the light falls back evenly (Neues Museum, the Sistine Chapel's LED4Art): warm,
    /// brightest at the top, no hot spot.
    static func cove(_ s: Scene, _ ctx: CGContext) {
        let b = s.bounds, u = s.u
        let warmBounce = RGB(hex: 0xFFDCBE)
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                           colors: [warmBounce.cg(s.dark ? 0.30 : 0.28), warmBounce.cg(0.08), warmBounce.cg(0)] as CFArray, locations: [0, 0.5, 1])!
        ctx.saveGState(); ctx.setBlendMode(.screen)
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: ceiling(s)), end: CGPoint(x: 0, y: b.height * 0.2), options: [])
        ctx.restoreGState()
        let edge = s.dark ? RGB(hex: 0x050505) : RGB(hex: 0x221D18)
        let floor = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [edge.cg(0), edge.cg(s.dark ? 0.36 : 0.26)] as CFArray, locations: [0.4, 1])!
        ctx.saveGState(); ctx.setBlendMode(.multiply)
        ctx.drawLinearGradient(floor, start: CGPoint(x: 0, y: b.maxY), end: CGPoint(x: 0, y: 0), options: [])
        ctx.restoreGState()
        // The cove's lit lip under the ceiling.
        ctx.setFillColor(RGB(0, 0, 0).cg(0.25)); ctx.fill(CGRect(x: 0, y: ceiling(s) - 14 * u, width: b.width, height: 2 * u))
        Gallery.ellipse(ctx, center: CGPoint(x: b.midX, y: ceiling(s) - 6 * u), rx: b.width * 0.75, ry: 30 * u, blend: .screen,
                        stops: [(0, warmBounce.cg(0.35)), (1, warmBounce.cg(0))])
    }

    static func drawTrack(_ s: Scene, xs: [CGFloat], ctx: CGContext) {
        let u = s.u, top = ceiling(s)
        let body = s.dark ? RGB(hex: 0x17171A) : RGB(hex: 0x1C1C1E)
        let rim = RGB(1, 1, 1).cg(s.dark ? 0.16 : 0.22)
        let x0 = (xs.first ?? 0) - 70 * u, x1 = (xs.last ?? 0) + 70 * u
        let track = CGRect(x: x0, y: top - 9 * u, width: x1 - x0, height: 5 * u)
        ctx.saveGState()
        ctx.setShadow(offset: CGSize(width: 0, height: -3 * u), blur: 6 * u, color: RGB(0, 0, 0).cg(0.30))
        ctx.setFillColor(body.cg()); ctx.fill(track)
        ctx.restoreGState()
        ctx.setFillColor(rim); ctx.fill(CGRect(x: track.minX, y: track.maxY - 0.8 * u, width: track.width, height: 0.8 * u))
        for x in xs {
            // Stem, then a cylinder tilted toward the wall: drawn as a tapered body with a glowing lens.
            ctx.setFillColor(body.cg()); ctx.fill(CGRect(x: x - 1.5 * u, y: track.minY - 9 * u, width: 3 * u, height: 9 * u))
            let can = CGRect(x: x - 10 * u, y: track.minY - 39 * u, width: 20 * u, height: 30 * u)
            let p = CGMutablePath()
            p.move(to: CGPoint(x: can.minX + 2 * u, y: can.maxY))
            p.addLine(to: CGPoint(x: can.maxX - 2 * u, y: can.maxY))
            p.addLine(to: CGPoint(x: can.maxX, y: can.minY))
            p.addLine(to: CGPoint(x: can.minX, y: can.minY))
            p.closeSubpath()
            ctx.saveGState()
            ctx.setShadow(offset: CGSize(width: 0, height: -4 * u), blur: 8 * u, color: RGB(0, 0, 0).cg(0.35))
            ctx.addPath(p); ctx.setFillColor(body.cg()); ctx.fillPath()
            ctx.restoreGState()
            ctx.saveGState(); ctx.addPath(p); ctx.clip()
            let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                               colors: [RGB(1, 1, 1).cg(0.05), RGB(1, 1, 1).cg(0.24), RGB(1, 1, 1).cg(0.02), RGB(0, 0, 0).cg(0.2)] as CFArray,
                               locations: [0, 0.32, 0.6, 1])!
            ctx.drawLinearGradient(g, start: CGPoint(x: can.minX, y: 0), end: CGPoint(x: can.maxX, y: 0), options: [])
            ctx.restoreGState()
            let lens = CGRect(x: can.minX + 1.5 * u, y: can.minY - 2.5 * u, width: can.width - 3 * u, height: 5 * u)
            Gallery.ellipse(ctx, center: CGPoint(x: lens.midX, y: lens.midY), rx: 26 * u, ry: 13 * u, blend: .screen,
                            stops: [(0, warm.cg(0.55)), (0.4, warm.cg(0.12)), (1, warm.cg(0))])
            ctx.setFillColor(RGB(hex: 0xFFF4DE).cg()); ctx.fillEllipse(in: lens)
        }
    }

    // MARK: wall washers

    static func wash(_ s: Scene, _ ctx: CGContext) {
        let u = s.u, top = ceiling(s)
        let k = max(3, Int((s.bounds.width / (300 * u)).rounded()))
        let step = s.bounds.width / CGFloat(k)
        let xs = (0..<k).map { step * (CGFloat($0) + 0.5) }
        // Scallops: each recessed washer throws a soft parabola down the wall.
        let scallops = mask(s.bounds, blur: 26 * u) { m in
            for x in xs {
                let r = CGRect(x: x - step * 0.62, y: top - s.wall.height * 1.05, width: step * 1.24, height: s.wall.height * 1.25)
                m.fillEllipse(in: r)
            }
        }
        paint(ctx, s.bounds, mask: scallops, color: soft.cg(s.dark ? 0.16 : 0.20), blend: .screen, excluding: s.outer)
        paint(ctx, s.outer, mask: scallops, maskRect: s.bounds, color: soft.cg(0.22), blend: .softLight)
        // Gentle falloff toward the floor, over everything.
        let edge = s.dark ? RGB(hex: 0x050505) : RGB(hex: 0x221D18)
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [edge.cg(0), edge.cg(s.dark ? 0.38 : 0.26)] as CFArray,
                           locations: [0.35, 1])!
        ctx.saveGState(); ctx.setBlendMode(.multiply)
        // The first 35% of this top-to-bottom gradient is fully transparent; clipping it away is exact, not an approximation.
        ctx.clip(to: CGRect(x: 0, y: 0, width: s.bounds.width, height: s.bounds.height * 0.65))
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: s.bounds.maxY), end: CGPoint(x: 0, y: 0), options: [])
        ctx.restoreGState()
        // Recessed trims flush with the ceiling line.
        for x in xs {
            let trim = CGRect(x: x - 13 * u, y: top - 4 * u, width: 26 * u, height: 4.5 * u)
            ctx.setFillColor(RGB(hex: s.dark ? 0x2A2A2C : 0xC9C5BE).cg()); ctx.fillEllipse(in: trim)
            ctx.setFillColor(RGB(hex: 0xFFF2DA).cg()); ctx.fillEllipse(in: trim.insetBy(dx: 5 * u, dy: 1.2 * u))
            Gallery.ellipse(ctx, center: CGPoint(x: x, y: top - 3 * u), rx: 34 * u, ry: 16 * u, blend: .screen,
                            stops: [(0, soft.cg(0.45)), (0.5, soft.cg(0.08)), (1, soft.cg(0))])
        }
    }

    // MARK: brass picture lamp

    static func lamp(_ s: Scene, _ ctx: CGContext) {
        let u = s.u, o = s.outer
        let hoodW = min(max(o.width * 0.46, 96 * u), 420 * u)
        let room = ceiling(s) - o.maxY
        let arm = max(6 * u, min(o.height * 0.075, room - 22 * u, 52 * u))
        let hood = CGRect(x: o.midX - hoodW / 2, y: o.maxY + arm, width: hoodW, height: 11 * u)

        // Room shade, lighter than a spot: the lamp lights the work, not the room.
        let edge = s.dark ? RGB(hex: 0x040404) : RGB(hex: 0x1E1914)
        let shade = mask(s.bounds, blur: 80 * u, invert: true) { m in
            m.fillEllipse(in: o.insetBy(dx: -o.width * 0.30 - 40 * u, dy: -o.height * 0.30 - 40 * u))
        }
        paint(ctx, s.bounds, mask: shade, color: edge.cg(s.dark ? 0.50 : 0.36), blend: .multiply)

        // Light pours down from the hood over the top of the painting and fades by its middle.
        let reach = o.maxY - o.height * 0.72
        let cone = mask(s.bounds, blur: 14 * u) { m in
            fade(m, [CGPoint(x: hood.minX + 8 * u, y: hood.minY), CGPoint(x: hood.maxX - 8 * u, y: hood.minY),
                     CGPoint(x: o.maxX + o.width * 0.06, y: reach), CGPoint(x: o.minX - o.width * 0.06, y: reach)],
                 from: hood.minY, to: reach)
        }
        paint(ctx, o, mask: cone, maskRect: s.bounds, color: warm.cg(0.55), blend: .softLight)
        paint(ctx, o, mask: cone, maskRect: s.bounds, color: warm.cg(0.10), blend: .screen)
        paint(ctx, s.bounds, mask: cone, color: warm.cg(s.dark ? 0.22 : 0.16), blend: .screen, excluding: o)
        // A little light escapes upward onto the wall behind the hood.
        Gallery.ellipse(ctx, center: CGPoint(x: hood.midX, y: hood.maxY), rx: hoodW * 0.62, ry: 34 * u, blend: .screen,
                        stops: [(0, warm.cg(s.dark ? 0.22 : 0.16)), (1, warm.cg(0))])

        // Brass arm and hood.
        let brass = RGB(hex: 0xB8924A)
        ctx.saveGState()
        ctx.setShadow(offset: CGSize(width: 0, height: -5 * u), blur: 9 * u, color: RGB(0, 0, 0).cg(0.38))
        ctx.setFillColor(brass.scaled(0.75).cg())
        ctx.fill(CGRect(x: o.midX - 2 * u, y: o.maxY - 3 * u, width: 4 * u, height: arm + 4 * u))
        let hp = CGPath(roundedRect: hood, cornerWidth: 5 * u, cornerHeight: 5 * u, transform: nil)
        ctx.addPath(hp); ctx.setFillColor(brass.cg()); ctx.fillPath()
        ctx.restoreGState()
        ctx.saveGState(); ctx.addPath(CGPath(roundedRect: hood, cornerWidth: 5 * u, cornerHeight: 5 * u, transform: nil)); ctx.clip()
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                           colors: [brass.scaled(1.35).cg(), brass.cg(), brass.scaled(0.62).cg()] as CFArray, locations: [0, 0.45, 1])!
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: hood.maxY), end: CGPoint(x: 0, y: hood.minY), options: [])
        ctx.restoreGState()
        ctx.setFillColor(RGB(hex: 0xFFF1D6).cg()); ctx.fill(CGRect(x: hood.minX + 6 * u, y: hood.minY - 1.2 * u, width: hood.width - 12 * u, height: 1.8 * u))
    }

    // MARK: skylight

    static func skylight(_ s: Scene, _ ctx: CGContext) {
        let u = s.u, b = s.bounds, o = s.outer
        // Daylight from the upper left, cooler and softer than lamps.
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [sky.cg(0.30), sky.cg(0.08), RGB(0, 0, 0).cg(0)] as CFArray,
                           locations: [0, 0.45, 1])!
        ctx.saveGState(); ctx.setBlendMode(.screen)
        ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: b.height), end: CGPoint(x: b.width * 0.7, y: 0), options: [])
        ctx.restoreGState()
        let shade = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: [RGB(0, 0, 0).cg(0), RGB(hex: 0x1A1C20).cg(0.32)] as CFArray,
                               locations: [0.3, 1])!
        ctx.saveGState(); ctx.setBlendMode(.multiply)
        ctx.drawLinearGradient(shade, start: CGPoint(x: 0, y: b.height), end: CGPoint(x: b.width, y: 0), options: [])
        ctx.restoreGState()

        // The window's light patch, slanting down to the right and crossing the work's upper-left corner.
        let pw = max(o.width * 0.55, b.width * 0.20), ph = max(o.height * 0.75, b.height * 0.42)
        let origin = CGPoint(x: o.minX - pw * 0.55, y: o.maxY + ph * 0.10)
        let skew = pw * 0.55, gap = 9 * u
        let panes = mask(b, blur: 16 * u) { m in
            for i in 0..<2 { for j in 0..<3 {
                let x0 = CGFloat(i) * pw / 2, y0 = CGFloat(j) * ph / 3
                let w = pw / 2 - gap, h = ph / 3 - gap
                func pt(_ x: CGFloat, _ y: CGFloat) -> CGPoint {
                    CGPoint(x: origin.x + x + skew * (y / ph), y: origin.y - y)
                }
                let path = CGMutablePath()
                path.addLines(between: [pt(x0, y0), pt(x0 + w, y0), pt(x0 + w, y0 + h), pt(x0, y0 + h)])
                path.closeSubpath()
                m.addPath(path); m.fillPath()
            } }
        }
        // Outside the patch the room is in the shade of the roof; inside it, daylight.
        let shadeMask = invertMask(panes)
        paint(ctx, b, mask: shadeMask, color: RGB(hex: 0x2A2D33).cg(s.dark ? 0.30 : 0.24), blend: .multiply)
        paint(ctx, b, mask: panes, color: sky.cg(s.dark ? 0.30 : 0.36), blend: .screen, excluding: o)
        paint(ctx, o, mask: panes, maskRect: b, color: sky.cg(0.55), blend: .softLight)
        paint(ctx, o, mask: panes, maskRect: b, color: sky.cg(0.10), blend: .screen)
    }

    // MARK: helpers

    /// A soft grey mask the size of `rect` at quarter resolution: white where `draw` paints, blurred.
    static func mask(_ rect: CGRect, blur: CGFloat, invert: Bool = false, _ draw: (CGContext) -> Void) -> CGImage {
        // Large blurs do not need a quarter-resolution mask: once the blur radius is tens of pixels, the mask carries
        // only very low frequencies. Scale the working resolution so the blurred radius stays roughly constant, while
        // tight beams keep the old detail ceiling. This cuts the cost of broad room lighting without changing its design.
        let k = min(0.25, max(0.06, 8 / max(blur, 1)))
        let w = max(1, Int(rect.width * k)), h = max(1, Int(rect.height * k))
        // Light masks are single-byte grayscale. A vImage tent convolution approximates the visual effect of the
        // original Gaussian blur without paying CoreImage graph/render setup for every mask in a wallpaper render.
        var px = [UInt8](repeating: invert ? 255 : 0, count: w * h)
        let gray = CGColorSpaceCreateDeviceGray()
        let m = CGContext(data: &px, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w,
                          space: gray, bitmapInfo: CGImageAlphaInfo.none.rawValue)!
        m.scaleBy(x: k, y: k); m.translateBy(x: -rect.minX, y: -rect.minY)
        m.setFillColor(gray: invert ? 0 : 1, alpha: 1)
        draw(m)
        m.flush()

        let sigma = blur * k
        // Match the variance of the original Gaussian. A triangular kernel of radius r has variance r(r+1)/6;
        // halving the radius would make every broad pool much harder-edged than the design.
        let radius = max(1, Int((((1 + 24 * sigma * sigma).squareRoot() - 1) / 2).rounded()))
        tentBlur(&px, width: w, height: h, radius: radius)
        let provider = CGDataProvider(data: Data(px) as CFData)!
        return CGImage(width: w, height: h, bitsPerComponent: 8, bitsPerPixel: 8, bytesPerRow: w,
                       space: gray, bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.none.rawValue),
                       provider: provider, decode: nil, shouldInterpolate: true, intent: .defaultIntent)!
    }

    /// One tent-convolution pass over a tightly packed 8-bit grayscale buffer. A tent kernel already has the soft,
    /// centre-weighted profile these lighting masks need, so one accelerated pass is enough.
    static func tentBlur(_ px: inout [UInt8], width: Int, height: Int, radius: Int) {
        var tmp = [UInt8](repeating: 0, count: px.count)
        let side = UInt32(max(3, radius * 2 + 1))
        var succeeded = false
        px.withUnsafeMutableBytes { srcPtr in
            tmp.withUnsafeMutableBytes { dstPtr in
                var src = vImage_Buffer(data: srcPtr.baseAddress, height: vImagePixelCount(height), width: vImagePixelCount(width), rowBytes: width)
                var dst = vImage_Buffer(data: dstPtr.baseAddress, height: vImagePixelCount(height), width: vImagePixelCount(width), rowBytes: width)
                let query = vImageTentConvolve_Planar8(&src, &dst, nil, 0, 0, side, side, 0,
                                                       vImage_Flags(kvImageGetTempBufferSize | kvImageEdgeExtend))
                guard query >= 0, let temp = malloc(query) else { return }
                defer { free(temp) }
                succeeded = vImageTentConvolve_Planar8(&src, &dst, temp, 0, 0, side, side, 0, vImage_Flags(kvImageEdgeExtend)) == kvImageNoError
            }
        }
        if succeeded { px = tmp }
    }

    static func invertMask(_ m: CGImage) -> CGImage {
        let input = CIImage(cgImage: m)
        let out = input.applyingFilter("CIColorInvert")
        return ciContext.createCGImage(out, from: input.extent, format: .L8, colorSpace: CGColorSpaceCreateDeviceGray())!
    }

    /// Fills a polygon with white fading to black from `from` (y) to `to` (y), inside a mask context.
    static func fade(_ m: CGContext, _ pts: [CGPoint], from: CGFloat, to: CGFloat) {
        m.saveGState()
        let p = CGMutablePath(); p.addLines(between: pts); p.closeSubpath()
        m.addPath(p); m.clip()
        let g = CGGradient(colorSpace: CGColorSpaceCreateDeviceGray(), colorComponents: [1, 1, 0, 1], locations: [0, 1], count: 2)!
        m.drawLinearGradient(g, start: CGPoint(x: 0, y: from), end: CGPoint(x: 0, y: to), options: [])
        m.restoreGState()
    }

    /// Fills `area` with `color` through `mask` (which covers `maskRect`), optionally leaving `excluding` untouched.
    static func paint(_ ctx: CGContext, _ area: CGRect, mask: CGImage, maskRect: CGRect? = nil, color: CGColor,
                      blend: CGBlendMode, excluding: CGRect? = nil) {
        ctx.saveGState()
        ctx.clip(to: area)
        if let ex = excluding {
            let p = CGMutablePath(); p.addRect(area.union(ex)); p.addRect(ex)
            ctx.addPath(p); ctx.clip(using: .evenOdd)
        }
        ctx.clip(to: maskRect ?? area, mask: mask)
        ctx.setBlendMode(blend)
        ctx.setFillColor(color); ctx.fill(area)
        ctx.restoreGState()
    }
}
