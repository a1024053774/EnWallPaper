import AppKit
import CoreImage

// Gallery hanging: wall, frame/mat, lighting and wall label, all drawn with CoreGraphics.
// Style parameters follow the two Neon design specs in design/neon-A and design/neon-B (museum practice:
// 30° track lighting at 2700–3000K, bottom-weighted mats, floater frames, deep walls for old masters).

public enum GalleryStyle: String, Codable, CaseIterable, Identifiable, Sendable {
    case floater      // warm greige limewash, walnut floater frame
    case whiteCube    // warm white plaster, thin oak frame, bottom-weighted mat
    case salon        // deep wall picked from the painting, gilded frame
    case darkroom     // charcoal wall, black metal frame, wide white mat
    case concrete     // board-formed concrete, frameless panel
    case washi        // pale paper wall with fibres, thin hinoki frame (Japanese prints)
    case brick        // painted-out loft brick, black frame, white mat
    case slats        // warm oak slat wall, black frame, ivory mat
    case midnight     // deep night blue, brass liner, floating (Van Gogh's nights, Klimt's gold)
    // Walls below follow research/agy/R-1 (named museum walls; colours are approximations of the paints cited there).
    case gallery      // Rijksmuseum light grey (Sikkens RIJKS licht grijs), thin black frame, white mat
    case linen        // Barnes Foundation linen wall covering, gilded frame: old masters in a light room
    case sage         // Prado pale grey-green, slim gilt frame
    case stone        // Kimbell travertine, walnut frame and mat, vault daylight
    case dove         // National Portrait Gallery "Dove Tale" warm grey, champagne-gilt frame (portraits)
    case oak          // pale white-oak planks, black frame, wide white mat
    case slate        // Met "Hague Blue" grey-blue, gilt frame
    case oxblood      // Louvre Salles Rouges crimson damask, gilded frame
    case forest       // Frick velvet green, gilded frame
    case brinjal      // National Portrait Gallery "Brinjal" aubergine, pale gilt frame (windowless rooms)
    case rijks        // Rijksmuseum black-grey (Sikkens RIJKS zwart grijs), gilt frame, mixed daylight
    case walnut       // Frick walnut panelling, gilt frame, candle-warm light
    public var id: String { rawValue }

    public var defaultLighting: Lighting {
        switch self {
        case .floater, .whiteCube, .washi, .gallery, .sage, .dove: return .wash
        case .darkroom, .midnight, .brick, .slate, .oxblood: return .spot
        case .salon, .slats, .linen, .forest: return .pictureLight
        case .concrete: return .skylight
        case .stone, .oak: return .vault
        case .brinjal: return .darkSpot
        case .rijks: return .hybrid
        case .walnut: return .candle
        }
    }
}

public enum Lighting: String, Codable, CaseIterable, Identifiable, Sendable {
    case auto, off, wash, spot, pictureLight, skylight
    // From research/agy/R-2 (museum lighting practice): framing projector, vault daylight (Kimbell, Beyeler), low-light
    // dark room (Rothko rooms, works on paper), north side window (Mauritshuis), luminous ceiling (Kunsthaus Bregenz),
    // historic-house candlelight, indirect cove uplight, daylight wash plus warm accent (Rijksmuseum).
    case framing, vault, darkSpot, sideWindow, luminous, candle, cove, hybrid
    public var id: String { rawValue }
}

// MARK: - colour helpers

struct RGB {
    var r: CGFloat, g: CGFloat, b: CGFloat
    init(_ r: CGFloat, _ g: CGFloat, _ b: CGFloat) { self.r = r; self.g = g; self.b = b }
    init(hex: UInt32) { self.init(CGFloat((hex >> 16) & 0xFF) / 255, CGFloat((hex >> 8) & 0xFF) / 255, CGFloat(hex & 0xFF) / 255) }
    func cg(_ a: CGFloat = 1) -> CGColor { CGColor(srgbRed: r, green: g, blue: b, alpha: a) }
    func ns(_ a: CGFloat = 1) -> NSColor { NSColor(srgbRed: r, green: g, blue: b, alpha: a) }
    func scaled(_ k: CGFloat) -> RGB { RGB(min(1, r * k), min(1, g * k), min(1, b * k)) }
    func mix(_ o: RGB, _ t: CGFloat) -> RGB { RGB(r + (o.r - r) * t, g + (o.g - g) * t, b + (o.b - b) * t) }
    /// WCAG relative luminance.
    var luminance: CGFloat {
        func c(_ v: CGFloat) -> CGFloat { v <= 0.03928 ? v / 12.92 : pow((v + 0.055) / 1.055, 2.4) }
        return 0.2126 * c(r) + 0.7152 * c(g) + 0.0722 * c(b)
    }
    var hue: CGFloat {
        let mx = max(r, g, b), mn = min(r, g, b), d = mx - mn
        guard d > 0.0001 else { return 0 }
        var h: CGFloat
        if mx == r { h = (g - b) / d } else if mx == g { h = (b - r) / d + 2 } else { h = (r - g) / d + 4 }
        h *= 60
        return h < 0 ? h + 360 : h
    }
    var saturation: CGFloat { let mx = max(r, g, b); return mx == 0 ? 0 : (mx - min(r, g, b)) / mx }
}

/// Average colour and saturation-weighted dominant hue of a picture, from a 32×32 thumbnail.
struct Palette {
    var average: RGB
    var dominantHue: CGFloat
    var chroma: CGFloat

    init(_ image: CGImage) {
        let n = 32
        var px = [UInt8](repeating: 0, count: n * n * 4)
        let ctx = CGContext(data: &px, width: n, height: n, bitsPerComponent: 8, bytesPerRow: n * 4,
                            space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        ctx.interpolationQuality = .medium
        ctx.draw(image, in: CGRect(x: 0, y: 0, width: n, height: n))
        var sum = RGB(0, 0, 0), bins = [CGFloat](repeating: 0, count: 12), sat: CGFloat = 0
        for i in stride(from: 0, to: px.count, by: 4) {
            let c = RGB(CGFloat(px[i]) / 255, CGFloat(px[i + 1]) / 255, CGFloat(px[i + 2]) / 255)
            sum = RGB(sum.r + c.r, sum.g + c.g, sum.b + c.b)
            let s = c.saturation, v = max(c.r, c.g, c.b)
            sat += s
            if s > 0.15 && v > 0.15 { bins[Int(c.hue / 30) % 12] += s * v }
        }
        let count = CGFloat(n * n)
        average = RGB(sum.r / count, sum.g / count, sum.b / count)
        chroma = sat / count
        dominantHue = CGFloat(bins.indices.max { bins[$0] < bins[$1] }!) * 30 + 15
    }
}

// MARK: - per-style recipe

struct Recipe {
    var wall: RGB
    var frame: [Band]            // outer → inner
    var floaterGap: CGFloat = 0  // fraction of short side, dark reveal channel
    var mat: CGFloat = 0         // fraction of short side (sides/top)
    var matBottom: CGFloat = 1   // bottom mat multiplier
    var matColor = RGB(hex: 0xF6F3EC)
    var panelDepth: CGFloat = 0  // frameless panel side thickness, pt
    var cloud: CGFloat           // low-frequency wall texture alpha
    var grain: CGFloat           // fine grain alpha
    var pattern: WallPattern = .plain
    var label: LabelMaterial
    var maxW: CGFloat, maxH: CGFloat

    struct Band { var width: CGFloat; var color: RGB; var gloss: CGFloat; var minPt: CGFloat; var maxPt: CGFloat }
    enum LabelMaterial { case print, rule, ivoryCard, acrylic }
    enum WallPattern { case plain, formwork, brick, slats, washi, fabric, travertine, planks, panels }

    /// Five-band gilded moulding: outer edge, gilt face, a shadowed cove, a bright bead, a dark sight-edge liner.
    static let gilt: [Band] = [
        .init(width: 0.016, color: RGB(hex: 0x6B4E1F), gloss: 0.30, minPt: 5, maxPt: 12),
        .init(width: 0.024, color: RGB(hex: 0xC9A24A), gloss: 0.45, minPt: 8, maxPt: 18),
        .init(width: 0.018, color: RGB(hex: 0x8A6828), gloss: -0.30, minPt: 6, maxPt: 13),   // cove, lit from below
        .init(width: 0.012, color: RGB(hex: 0xDDBE6C), gloss: 0.40, minPt: 4, maxPt: 9),
        .init(width: 0.006, color: RGB(hex: 0x4A3616), gloss: 0.10, minPt: 2, maxPt: 4),     // sight-edge liner
    ]
    /// A slimmer gilt frame for cabinet pictures.
    static let slimGilt: [Band] = [
        .init(width: 0.010, color: RGB(hex: 0x6B4E1F), gloss: 0.30, minPt: 3, maxPt: 7),
        .init(width: 0.016, color: RGB(hex: 0xC9A24A), gloss: 0.45, minPt: 5, maxPt: 11),
        .init(width: 0.006, color: RGB(hex: 0x4A3616), gloss: 0.10, minPt: 2, maxPt: 4),
    ]

    static func make(_ style: GalleryStyle, palette p: Palette) -> Recipe {
        switch style {
        case .floater:
            let base = RGB(hex: 0xDDD8CF)
            return Recipe(wall: p.chroma < 0.08 ? base : base.mix(p.average, 0.10),
                          frame: [.init(width: 0.022, color: RGB(hex: 0x3B2D23), gloss: 0.22, minPt: 8, maxPt: 15)],
                          floaterGap: 0.013, cloud: 0.11, grain: 0.065, label: .rule, maxW: 0.70, maxH: 0.80)
        case .whiteCube:
            return Recipe(wall: RGB(hex: 0xEFECE6),
                          frame: [.init(width: 0.012, color: RGB(hex: 0xCDB894), gloss: 0.16, minPt: 5, maxPt: 9)],
                          mat: 0.15, matBottom: 1.18, cloud: 0.05, grain: 0.035, label: .print, maxW: 0.66, maxH: 0.82)
        case .salon:
            // Deep museum walls set against the painting's dominant hue.
            let h = p.dominantHue
            let wall: RGB = (h < 50 || h >= 330) ? RGB(hex: 0x263A2E)          // warm reds/browns → forest green
                : (h < 170) ? RGB(hex: 0x5A2024)                                // yellows/greens → damask red
                : (h < 280) ? RGB(hex: 0x4A2A22)                                // blues → oxblood umber
                : RGB(hex: 0x1F2B3C)                                            // violets → prussian blue
            return Recipe(wall: wall, frame: gilt, cloud: 0.10, grain: 0.09, label: .ivoryCard, maxW: 0.64, maxH: 0.78)
        case .darkroom:
            return Recipe(wall: RGB(hex: 0x1B1C1E),
                          frame: [.init(width: 0.009, color: RGB(hex: 0x2A2A2D), gloss: 0.35, minPt: 4, maxPt: 7)],
                          mat: 0.17, matBottom: 1.22, matColor: RGB(hex: 0xF3F1EC), cloud: 0.06, grain: 0.05,
                          label: .acrylic, maxW: 0.64, maxH: 0.80)
        case .concrete:
            return Recipe(wall: RGB(hex: 0xB6B5B0), frame: [], panelDepth: 7, cloud: 0.22, grain: 0.11, pattern: .formwork,
                          label: .print, maxW: 0.74, maxH: 0.82)
        case .washi:
            return Recipe(wall: RGB(hex: 0xE8E1D2),
                          frame: [.init(width: 0.010, color: RGB(hex: 0xC9A97A), gloss: 0.12, minPt: 4, maxPt: 8)],
                          mat: 0.10, matBottom: 1.10, matColor: RGB(hex: 0xF5F0E4), cloud: 0.07, grain: 0.05, pattern: .washi,
                          label: .print, maxW: 0.66, maxH: 0.80)
        case .brick:
            return Recipe(wall: RGB(hex: 0x8C4B3B),
                          frame: [.init(width: 0.010, color: RGB(hex: 0x1D1D1F), gloss: 0.30, minPt: 4, maxPt: 8)],
                          mat: 0.13, matBottom: 1.15, matColor: RGB(hex: 0xF4F1EA), cloud: 0.10, grain: 0.10, pattern: .brick,
                          label: .acrylic, maxW: 0.64, maxH: 0.78)
        case .slats:
            return Recipe(wall: RGB(hex: 0xA77B4F),
                          frame: [.init(width: 0.010, color: RGB(hex: 0x1D1D1F), gloss: 0.30, minPt: 4, maxPt: 8)],
                          mat: 0.12, matBottom: 1.15, matColor: RGB(hex: 0xF3EEE2), cloud: 0.05, grain: 0.07, pattern: .slats,
                          label: .ivoryCard, maxW: 0.64, maxH: 0.78)
        case .midnight:
            return Recipe(wall: RGB(hex: 0x172338),
                          frame: [.init(width: 0.012, color: RGB(hex: 0x14161C), gloss: 0.25, minPt: 5, maxPt: 9),
                                  .init(width: 0.005, color: RGB(hex: 0xB89255), gloss: 0.45, minPt: 2, maxPt: 4)],
                          floaterGap: 0.012, cloud: 0.10, grain: 0.06, label: .print, maxW: 0.66, maxH: 0.78)
        case .gallery:
            return Recipe(wall: RGB(hex: style.look.wall),
                          frame: [.init(width: 0.008, color: RGB(hex: 0x2B2B2D), gloss: 0.30, minPt: 4, maxPt: 7)],
                          mat: 0.14, matBottom: 1.15, matColor: RGB(hex: 0xF7F6F2), cloud: 0.05, grain: 0.035,
                          label: .print, maxW: 0.66, maxH: 0.80)
        case .linen:
            return Recipe(wall: RGB(hex: style.look.wall), frame: gilt, cloud: 0.06, grain: 0.05, pattern: .fabric,
                          label: .ivoryCard, maxW: 0.64, maxH: 0.78)
        case .sage:
            return Recipe(wall: RGB(hex: style.look.wall), frame: slimGilt, cloud: 0.08, grain: 0.05,
                          label: .print, maxW: 0.66, maxH: 0.80)
        case .stone:
            return Recipe(wall: RGB(hex: style.look.wall),
                          frame: [.init(width: 0.012, color: RGB(hex: 0x6B5236), gloss: 0.20, minPt: 5, maxPt: 9)],
                          mat: 0.11, matBottom: 1.12, matColor: RGB(hex: 0xF4EFE4), cloud: 0.12, grain: 0.07, pattern: .travertine,
                          label: .print, maxW: 0.66, maxH: 0.80)
        case .slate:
            return Recipe(wall: RGB(hex: style.look.wall), frame: gilt, cloud: 0.09, grain: 0.07,
                          label: .print, maxW: 0.64, maxH: 0.78)
        case .dove:
            return Recipe(wall: RGB(hex: style.look.wall), frame: slimGilt.map { var b = $0; b.color = b.color.mix(RGB(hex: 0xE8D9B0), 0.35); return b },
                          cloud: 0.07, grain: 0.05, label: .print, maxW: 0.66, maxH: 0.80)
        case .oak:
            return Recipe(wall: RGB(hex: style.look.wall),
                          frame: [.init(width: 0.009, color: RGB(hex: 0x1D1D1F), gloss: 0.30, minPt: 4, maxPt: 7)],
                          mat: 0.14, matBottom: 1.15, matColor: RGB(hex: 0xF7F4EC), cloud: 0.04, grain: 0.05, pattern: .planks,
                          label: .print, maxW: 0.64, maxH: 0.78)
        case .brinjal:
            return Recipe(wall: RGB(hex: style.look.wall), frame: slimGilt, cloud: 0.08, grain: 0.06,
                          label: .ivoryCard, maxW: 0.62, maxH: 0.76)
        case .rijks:
            return Recipe(wall: RGB(hex: style.look.wall), frame: gilt, cloud: 0.07, grain: 0.06,
                          label: .print, maxW: 0.64, maxH: 0.78)
        case .walnut:
            return Recipe(wall: RGB(hex: style.look.wall), frame: gilt, cloud: 0.05, grain: 0.06, pattern: .panels,
                          label: .ivoryCard, maxW: 0.62, maxH: 0.76)
        case .oxblood:
            return Recipe(wall: RGB(hex: style.look.wall), frame: gilt, cloud: 0.08, grain: 0.07, pattern: .fabric,
                          label: .ivoryCard, maxW: 0.64, maxH: 0.78)
        case .forest:
            return Recipe(wall: RGB(hex: style.look.wall), frame: gilt, cloud: 0.10, grain: 0.08,
                          label: .ivoryCard, maxW: 0.64, maxH: 0.78)
        }
    }
}

// MARK: - texture tiles (deterministic)

enum Texture {
    static func noise(_ w: Int, _ h: Int, seed: UInt64, spread: Double) -> CGImage {
        var s = seed
        var px = [UInt8](repeating: 0, count: w * h)
        for i in px.indices {
            // Two uniform samples averaged: cheap, roughly bell-shaped grain.
            s = s &* 6364136223846793005 &+ 1442695040888963407
            let a = Double((s >> 33) & 0xFFFF) / 65535
            s = s &* 6364136223846793005 &+ 1442695040888963407
            let b = Double((s >> 33) & 0xFFFF) / 65535
            px[i] = UInt8(max(0, min(255, 128 + ((a + b) - 1) * spread)))
        }
        let ctx = CGContext(data: &px, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w,
                            space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue)!
        return ctx.makeImage()!
    }
    static let grain = noise(256, 256, seed: 7, spread: 150)
    /// Soft plaster mottling: coarse noise enlarged, then Gaussian-blurred so no blocks show.
    static let cloud: CGImage = {
        let small = noise(48, 30, seed: 11, spread: 140)
        let w = 480, h = 300
        let ctx = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0,
                            space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue)!
        ctx.interpolationQuality = .high
        ctx.draw(small, in: CGRect(x: 0, y: 0, width: w, height: h))
        let input = CIImage(cgImage: ctx.makeImage()!).clampedToExtent()
        let blurred = input.applyingGaussianBlur(sigma: 9).cropped(to: CGRect(x: 0, y: 0, width: w, height: h))
        return CIContext().createCGImage(blurred, from: blurred.extent, format: .L8, colorSpace: CGColorSpaceCreateDeviceGray())!
    }()
}

// MARK: - renderer

enum Gallery {
    static func render(image: CGImage, in ctx: CGContext, bounds: CGRect, canvas: Canvas, style: GalleryStyle,
                       lighting requested: Lighting, scale: CGFloat = 1, caption: Caption?, position: CaptionPosition,
                       hanging: Curator.Hanging? = nil) {
        let palette = Palette(image)
        var r = Recipe.make(style, palette: palette)
        // The size setting scales the style's limits; the hanger still keeps the work and label inside the wall.
        let k = min(max(scale, 0.5), 1.3)
        r.maxW = min(r.maxW * k, 0.96); r.maxH = min(r.maxH * k, 0.96)
        let light = requested == .auto ? style.defaultLighting : requested
        let u = max(0.65, min(1.6, min(bounds.width, bounds.height) / 982))
        let wallRect = CGRect(x: 0, y: canvas.bottomInset, width: bounds.width,
                              height: bounds.height - canvas.bottomInset - canvas.topInset)
        let dark = r.wall.luminance < 0.18
        let ink = dark ? RGB(hex: 0xECE7DD) : RGB(hex: 0x1E1D1B)

        // A printed label can disappear over shaded paper or the harbour water.
        if hanging != nil && !dark { r.label = .ivoryCard }

        // Label is measured first so the hanging can make room for it.
        let label = caption.map { WallLabel($0, width: min(max(wallRect.width * 0.16, 210), 290) * min(u, 1.15), ink: ink,
                                            material: r.label, scale: u) }
        let aspect = CGFloat(image.width) / CGFloat(image.height)

        // Pass 1: nominal surround as fractions, then clamp to points and hang again.
        func surround(short: CGFloat?) -> Surround {
            let frame = r.frame.reduce(CGFloat(0)) { acc, b in
                acc + (short.map { min(max(b.width * $0, b.minPt * u), b.maxPt * u) / $0 } ?? b.width)
            }
            let side = frame + r.floaterGap + r.mat
            return Surround(top: side, left: side, bottom: frame + r.floaterGap + r.mat * r.matBottom, right: side)
        }
        let metrics = label.map { Hanger.LabelMetrics(width: $0.width, fullHeight: $0.height(compact: false), compactHeight: $0.height(compact: true)) }
        // Hanging fixtures need headroom under the menu bar; the work and its label hang below them.
        let headroom: CGFloat = [.spot, .darkSpot, .framing, .hybrid].contains(light) ? 58 * u : light == .pictureLight ? 30 * u : 0
        let hangWall = CGRect(x: wallRect.minX, y: wallRect.minY, width: wallRect.width, height: wallRect.height - headroom)
        var hang = Hanger.hang(wall: hangWall, aspect: aspect, surround: surround(short: nil), maxWidth: r.maxW, maxHeight: r.maxH,
                               label: metrics, position: position)
        hang = Hanger.hang(wall: hangWall, aspect: aspect, surround: surround(short: min(hang.picture.width, hang.picture.height)),
                           maxWidth: r.maxW, maxHeight: r.maxH, label: metrics, position: position)
        let short = min(hang.picture.width, hang.picture.height)

        drawWall(r, light: light, ctx: ctx, bounds: bounds, frame: hang.outer, u: u)
        // Keep artwork-specific ink out of the shared base-wall cache. Only the
        // background is printed, so the frame casts its shadow onto the pattern.
        if let hanging, let root = Bundled.url("masterpieces")?.deletingLastPathComponent(),
           let mural = try? ImageStore.cgImage(at: root.appendingPathComponent("Atmospheres/\(hanging.mural).jpg")) {
            ctx.saveGState()
            ctx.setAlpha(hanging.opacity)
            let ratio = max(bounds.width / CGFloat(mural.width), bounds.height / CGFloat(mural.height))
            let w = CGFloat(mural.width) * ratio, h = CGFloat(mural.height) * ratio
            ctx.draw(mural, in: CGRect(x: bounds.midX - w / 2, y: bounds.midY - h / 2, width: w, height: h))
            ctx.restoreGState()
        }
        drawShadow(of: hang.outer, light: light, depth: r.panelDepth, ctx: ctx, u: u, dark: dark)
        let inside = drawFrame(r, outer: hang.outer, short: short, ctx: ctx, u: u)
        drawMatAndPicture(r, image: image, opening: inside, picture: hang.picture, ctx: ctx, u: u)
        Lights.apply(light, .init(bounds: bounds, wall: wallRect, outer: hang.outer, picture: hang.picture, u: u, dark: dark), ctx: ctx)
        if let label, let rect = hang.label {
            label.draw(in: rect, compact: hang.compactLabel, ctx: ctx)
        }
    }

    // MARK: wall + light

    /// Strictly bounded LRU for finished wall bitmaps. NSCache's cost/count limits are advisory, which is not a
    /// strong enough memory guarantee for full-screen Retina bitmaps.
    private final class WallCache: @unchecked Sendable {
        struct Entry { var image: CGImage; var cost: Int }
        private let lock = NSLock()
        private var entries: [String: Entry] = [:]
        private var order: [String] = []      // oldest first
        private var bytes = 0
        private let limit = 64 << 20

        func image(for key: String) -> CGImage? {
            lock.lock(); defer { lock.unlock() }
            guard let hit = entries[key] else { return nil }
            order.removeAll { $0 == key }; order.append(key)
            return hit.image
        }

        func insert(_ image: CGImage, key: String, cost: Int) {
            guard cost <= limit else { return }   // do not keep very large 6K/8K walls resident merely for a repaint
            lock.lock(); defer { lock.unlock() }
            if let old = entries.removeValue(forKey: key) {
                bytes -= old.cost
                order.removeAll { $0 == key }
            }
            while bytes + cost > limit, let oldest = order.first {
                order.removeFirst()
                if let old = entries.removeValue(forKey: oldest) { bytes -= old.cost }
            }
            entries[key] = Entry(image: image, cost: cost)
            order.removeAll { $0 == key }; order.append(key)
            bytes += cost
        }
    }
    private static let wallCache = WallCache()

    static func drawWall(_ r: Recipe, light: Lighting, ctx: CGContext, bounds: CGRect, frame: CGRect, u: CGFloat) {
        // Full-screen soft-light/overlay texture compositing is the largest matte-render cost. The wall itself is
        // deterministic for a given palette, canvas scale and pattern, so cache the finished wall and redraw it as
        // one bitmap. Wall colours are quantized to half-RGB-steps before rendering; the difference is below visual
        // threshold but lets similar paintings share the expensive texture pass.
        func q(_ v: CGFloat) -> CGFloat { (v * 512).rounded() / 512 }
        var recipe = r
        recipe.wall = RGB(q(r.wall.r), q(r.wall.g), q(r.wall.b))
        let scale = max(ctx.ctm.a, 0.25)
        let key = "\(Int((bounds.width * scale).rounded()))x\(Int((bounds.height * scale).rounded()))|\(scale)|\(q(recipe.wall.r)),\(q(recipe.wall.g)),\(q(recipe.wall.b))|\(recipe.cloud),\(recipe.grain)|\(recipe.pattern)|\(u)"
        if let cached = wallCache.image(for: key) {
            ctx.draw(cached, in: bounds)
            return
        }
        let w = max(1, Int((bounds.width * scale).rounded())), h = max(1, Int((bounds.height * scale).rounded()))
        guard let off = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0,
                                  space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else {
            drawWallContent(recipe, ctx: ctx, bounds: bounds, u: u)
            return
        }
        off.scaleBy(x: scale, y: scale)
        drawWallContent(recipe, ctx: off, bounds: CGRect(origin: .zero, size: bounds.size), u: u)
        guard let image = off.makeImage() else { return }
        wallCache.insert(image, key: key, cost: w * h * 4)
        ctx.draw(image, in: bounds)
    }

    private static func drawWallContent(_ r: Recipe, ctx: CGContext, bounds: CGRect, u: CGFloat) {
        ctx.setFillColor(r.wall.cg()); ctx.fill(bounds)
        pattern(r, ctx: ctx, bounds: bounds, u: u)
        ctx.saveGState()
        ctx.interpolationQuality = .high
        ctx.setBlendMode(.softLight); ctx.setAlpha(r.cloud)
        ctx.draw(Texture.cloud, in: bounds)
        ctx.setBlendMode(.overlay); ctx.setAlpha(r.grain)
        ctx.interpolationQuality = .none
        ctx.draw(Texture.grain, in: CGRect(x: 0, y: 0, width: 256 / 2, height: 256 / 2), byTiling: true)
        ctx.restoreGState()

        if r.pattern == .formwork {
            // Board-formed concrete: faint panel joints and tie holes.
            let cols = 4, rows = 3
            let pw = bounds.width / CGFloat(cols), ph = bounds.height / CGFloat(rows)
            ctx.saveGState()
            ctx.setStrokeColor(RGB(hex: 0x6E6D68).cg(0.16)); ctx.setLineWidth(1.2 * u)
            for i in 1..<cols { ctx.move(to: CGPoint(x: pw * CGFloat(i), y: 0)); ctx.addLine(to: CGPoint(x: pw * CGFloat(i), y: bounds.height)) }
            for j in 1..<rows { ctx.move(to: CGPoint(x: 0, y: ph * CGFloat(j))); ctx.addLine(to: CGPoint(x: bounds.width, y: ph * CGFloat(j))) }
            ctx.strokePath()
            for i in 0..<cols { for j in 0..<rows {
                for (fx, fy) in [(0.2, 0.25), (0.8, 0.25), (0.2, 0.75), (0.8, 0.75)] {
                    let c = CGPoint(x: pw * (CGFloat(i) + fx), y: ph * (CGFloat(j) + fy))
                    let rad = 4.5 * u
                    let g = CGGradient(colorsSpace: nil, colors: [RGB(hex: 0x5E5D58).cg(0.38), RGB(hex: 0x5E5D58).cg(0)] as CFArray, locations: [0.4, 1])!
                    ctx.drawRadialGradient(g, startCenter: c, startRadius: 0, endCenter: c, endRadius: rad, options: [])
                }
            } }
            ctx.restoreGState()
        }

    }

    static func ellipse(_ ctx: CGContext, center: CGPoint, rx: CGFloat, ry: CGFloat, blend: CGBlendMode,
                        stops: [(CGFloat, CGColor)], pad: Bool = false) {
        let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: stops.map(\.1) as CFArray, locations: stops.map(\.0))!
        ctx.saveGState()
        ctx.setBlendMode(blend)
        ctx.translateBy(x: center.x, y: center.y)
        ctx.scaleBy(x: rx, y: ry)
        ctx.drawRadialGradient(g, startCenter: .zero, startRadius: 0, endCenter: .zero, endRadius: 1,
                               options: pad ? [.drawsAfterEndLocation] : [])
        ctx.restoreGState()
    }

    static func drawShadow(of outer: CGRect, light: Lighting, depth: CGFloat, ctx: CGContext, u: CGFloat, dark: Bool) {
        let a: CGFloat = dark ? 0.55 : 1
        let (main, mainBlur, mainAlpha): (CGSize, CGFloat, CGFloat) = {
            switch light {
            case .skylight: return (CGSize(width: 12 * u, height: -12 * u), 26 * u, 0.24)
            case .spot: return (CGSize(width: 0, height: -18 * u), 30 * u, 0.32)
            case .off, .auto: return (CGSize(width: 0, height: -6 * u), 18 * u, 0.16)
            case .wash: return (CGSize(width: 0, height: -14 * u), 32 * u, 0.25)
            case .pictureLight: return (CGSize(width: 0, height: -16 * u), 22 * u, 0.30)
            case .framing: return (CGSize(width: 0, height: -4 * u), 8 * u, 0.22)          // beam cut at the frame: almost no cast shadow
            case .vault, .luminous, .cove: return (CGSize(width: 0, height: -6 * u), 34 * u, 0.24)   // soft contact shadow all round
            case .darkSpot: return (CGSize(width: 0, height: -20 * u), 26 * u, 0.48)
            case .sideWindow: return (CGSize(width: 14 * u, height: -12 * u), 30 * u, 0.36)   // light from the upper left
            case .candle: return (CGSize(width: 9 * u, height: 9 * u), 30 * u, 0.42)          // low light from the lower left
            case .hybrid: return (CGSize(width: 0, height: -15 * u), 26 * u, 0.34)
            }
        }()
        let body = outer.offsetBy(dx: depth * 0.6, dy: -depth * 0.6)
        for (off, blur, alpha) in [(main, mainBlur, mainAlpha * a), (CGSize(width: 0, height: -3 * u), 6.5 * u, 0.26 * a)] {
            ctx.saveGState()
            ctx.setShadow(offset: off, blur: blur, color: RGB(hex: 0x14100C).cg(alpha))
            ctx.setFillColor(RGB(0, 0, 0).cg(1))
            ctx.fill(depth > 0 ? body.union(outer) : outer)
            ctx.restoreGState()
        }
    }

    // MARK: frame, mat, picture

    /// Draws the moulding bands and returns the rect inside the frame.
    static func drawFrame(_ r: Recipe, outer: CGRect, short: CGFloat, ctx: CGContext, u: CGFloat) -> CGRect {
        var rect = outer
        for band in r.frame {
            let w = min(max(band.width * short, band.minPt * u), band.maxPt * u)
            let inner = rect.insetBy(dx: w, dy: w)
            moulding(ctx, outer: rect, inner: inner, color: band.color, gloss: band.gloss)
            rect = inner
        }
        if !r.frame.isEmpty {
            // 1pt highlight on the top outer edge, hairline dark outline around the whole frame.
            ctx.setStrokeColor(RGB(0, 0, 0).cg(0.45)); ctx.setLineWidth(0.6)
            ctx.stroke(outer.insetBy(dx: 0.3, dy: 0.3))
            ctx.setFillColor(RGB(1, 1, 1).cg(0.18))
            ctx.fill(CGRect(x: outer.minX + 1, y: outer.maxY - 1.4, width: outer.width - 2, height: 1))
        }
        return rect
    }

    /// Four mitred trapezoids, each shaded across its width; top faces the light, bottom is in shade.
    static func moulding(_ ctx: CGContext, outer o: CGRect, inner i: CGRect, color c: RGB, gloss: CGFloat) {
        let sides: [(light: CGFloat, pts: [CGPoint], from: CGPoint, to: CGPoint)] = [
            (1.18, [CGPoint(x: o.minX, y: o.maxY), CGPoint(x: o.maxX, y: o.maxY), CGPoint(x: i.maxX, y: i.maxY), CGPoint(x: i.minX, y: i.maxY)],
             CGPoint(x: 0, y: o.maxY), CGPoint(x: 0, y: i.maxY)),
            (0.78, [CGPoint(x: o.minX, y: o.minY), CGPoint(x: o.maxX, y: o.minY), CGPoint(x: i.maxX, y: i.minY), CGPoint(x: i.minX, y: i.minY)],
             CGPoint(x: 0, y: o.minY), CGPoint(x: 0, y: i.minY)),
            (1.0, [CGPoint(x: o.minX, y: o.minY), CGPoint(x: o.minX, y: o.maxY), CGPoint(x: i.minX, y: i.maxY), CGPoint(x: i.minX, y: i.minY)],
             CGPoint(x: o.minX, y: 0), CGPoint(x: i.minX, y: 0)),
            (0.92, [CGPoint(x: o.maxX, y: o.minY), CGPoint(x: o.maxX, y: o.maxY), CGPoint(x: i.maxX, y: i.maxY), CGPoint(x: i.maxX, y: i.minY)],
             CGPoint(x: o.maxX, y: 0), CGPoint(x: i.maxX, y: 0)),
        ]
        for s in sides {
            let base = c.scaled(s.light)
            // gloss > 0: raised profile (bright crest mid-band); gloss < 0: cove (dark mid-band).
            let crest = base.scaled(1 + gloss)
            let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                               colors: [base.scaled(0.82).cg(), crest.cg(), base.cg(), base.scaled(0.70).cg()] as CFArray,
                               locations: [0, 0.38, 0.7, 1])!
            ctx.saveGState()
            let p = CGMutablePath(); p.addLines(between: s.pts); p.closeSubpath()
            ctx.addPath(p); ctx.clip()
            ctx.drawLinearGradient(g, start: s.from, end: s.to, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
            ctx.restoreGState()
        }
    }

    static func drawMatAndPicture(_ r: Recipe, image: CGImage, opening: CGRect, picture: CGRect, ctx: CGContext, u: CGFloat) {
        if r.floaterGap > 0 {
            // Dark reveal channel; the canvas floats above it.
            ctx.setFillColor(RGB(hex: 0x12100E).cg()); ctx.fill(opening)
            let g = CGGradient(colorsSpace: nil, colors: [RGB(0, 0, 0).cg(0.65), RGB(0, 0, 0).cg(0)] as CFArray, locations: [0, 1])!
            ctx.saveGState(); ctx.clip(to: opening)
            ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: opening.maxY), end: CGPoint(x: 0, y: opening.maxY - 3 * u), options: [])
            ctx.restoreGState()
            ctx.saveGState()
            ctx.setShadow(offset: CGSize(width: 0, height: -2.5 * u), blur: 5.5 * u, color: RGB(0, 0, 0).cg(0.68))
            ctx.draw(image, in: picture)
            ctx.restoreGState()
            return
        }
        if r.mat > 0 {
            ctx.setFillColor(r.matColor.cg()); ctx.fill(opening)
            ctx.saveGState(); ctx.clip(to: opening)
            ctx.setBlendMode(.overlay); ctx.setAlpha(0.035)
            ctx.draw(Texture.grain, in: CGRect(x: 0, y: 0, width: 128, height: 128), byTiling: true)
            ctx.restoreGState()
            // 45° bevel: light on top/left, shade on bottom/right.
            let b = max(2.5 * u, 2)
            let cut = picture.insetBy(dx: -b, dy: -b)
            moulding(ctx, outer: cut, inner: picture, color: r.matColor.scaled(0.97), gloss: 0.04)
            // The frame's inner lip casts a soft shadow onto the top of the mat.
            let s = CGGradient(colorsSpace: nil, colors: [RGB(0, 0, 0).cg(0.18), RGB(0, 0, 0).cg(0)] as CFArray, locations: [0, 1])!
            ctx.saveGState(); ctx.clip(to: opening)
            ctx.drawLinearGradient(s, start: CGPoint(x: 0, y: opening.maxY), end: CGPoint(x: 0, y: opening.maxY - 8 * u), options: [])
            ctx.restoreGState()
        }
        if r.panelDepth > 0 {
            // Frameless panel standing off the wall: a darker returning edge on the right and bottom.
            let d = r.panelDepth * u
            let edge = CGMutablePath()
            edge.addLines(between: [CGPoint(x: picture.maxX, y: picture.maxY), CGPoint(x: picture.maxX + d, y: picture.maxY - d),
                                    CGPoint(x: picture.maxX + d, y: picture.minY - d), CGPoint(x: picture.minX + d, y: picture.minY - d),
                                    CGPoint(x: picture.minX, y: picture.minY), CGPoint(x: picture.maxX, y: picture.minY)])
            edge.closeSubpath()
            ctx.addPath(edge); ctx.setFillColor(RGB(hex: 0x2B2A28).cg()); ctx.fillPath()
        }
        ctx.draw(image, in: picture)
        if r.mat > 0 {
            // Mat edge shadow falling onto the picture's top.
            let g = CGGradient(colorsSpace: nil, colors: [RGB(0, 0, 0).cg(0.16), RGB(0, 0, 0).cg(0)] as CFArray, locations: [0, 1])!
            ctx.saveGState(); ctx.clip(to: picture)
            ctx.drawLinearGradient(g, start: CGPoint(x: 0, y: picture.maxY), end: CGPoint(x: 0, y: picture.maxY - 4 * u), options: [])
            ctx.restoreGState()
        }
    }

    /// Procedural wall surfaces drawn over the base colour, under the shared plaster texture.
    static func pattern(_ r: Recipe, ctx: CGContext, bounds: CGRect, u: CGFloat) {
        var seed: UInt64 = 0x9E3779B97F4A7C15
        func rnd() -> CGFloat {
            seed = seed &* 6364136223846793005 &+ 1442695040888963407
            return CGFloat((seed >> 33) & 0xFFFF) / 65535
        }
        switch r.pattern {
        case .plain, .formwork:
            return
        case .fabric:
            // Woven wall covering: a fine warp and weft, each thread a touch lighter or darker than the cloth.
            let step = 2.2 * u
            ctx.saveGState()
            ctx.setLineWidth(0.6 * u)
            var x: CGFloat = 0
            while x < bounds.width {
                ctx.setStrokeColor((rnd() > 0.5 ? RGB(1, 1, 1) : RGB(0, 0, 0)).cg(0.025 + rnd() * 0.035))
                ctx.move(to: CGPoint(x: x, y: 0)); ctx.addLine(to: CGPoint(x: x, y: bounds.height)); ctx.strokePath()
                x += step
            }
            var y: CGFloat = 0
            while y < bounds.height {
                ctx.setStrokeColor((rnd() > 0.5 ? RGB(1, 1, 1) : RGB(0, 0, 0)).cg(0.02 + rnd() * 0.03))
                ctx.move(to: CGPoint(x: 0, y: y)); ctx.addLine(to: CGPoint(x: bounds.width, y: y)); ctx.strokePath()
                y += step
            }
            ctx.restoreGState()
        case .planks:
            // Pale oak boards laid horizontally: fine joints, each board a slightly different cut, faint grain.
            let bh = 26 * u
            var y: CGFloat = 0
            while y < bounds.height {
                let tone = r.wall.scaled(0.95 + rnd() * 0.08)
                let board = CGRect(x: 0, y: y, width: bounds.width, height: bh - 1.2 * u)
                ctx.setFillColor(tone.cg()); ctx.fill(board)
                for _ in 0..<4 {
                    ctx.setFillColor(tone.scaled(0.9).cg(0.3)); ctx.fill(CGRect(x: 0, y: y + rnd() * bh, width: bounds.width, height: 0.6 * u))
                }
                ctx.setFillColor(r.wall.scaled(0.72).cg()); ctx.fill(CGRect(x: 0, y: y + bh - 1.2 * u, width: bounds.width, height: 1.2 * u))
                y += bh
            }
        case .panels:
            // Walnut panelling: tall raised panels framed by stiles and rails, light catching their top bevels.
            let pw = 210 * u, ph = 300 * u, rail = 16 * u
            ctx.setFillColor(r.wall.scaled(0.86).cg()); ctx.fill(bounds)
            var x: CGFloat = 0
            while x < bounds.width {
                var y: CGFloat = 0
                while y < bounds.height {
                    let p = CGRect(x: x + rail, y: y + rail, width: pw - rail * 2, height: ph - rail * 2)
                    ctx.setFillColor(r.wall.scaled(0.96 + rnd() * 0.08).cg()); ctx.fill(p)
                    ctx.setFillColor(RGB(1, 1, 1).cg(0.07)); ctx.fill(CGRect(x: p.minX, y: p.maxY - 2 * u, width: p.width, height: 2 * u))
                    ctx.setFillColor(RGB(0, 0, 0).cg(0.22)); ctx.fill(CGRect(x: p.minX, y: p.minY, width: p.width, height: 2 * u))
                    ctx.setFillColor(RGB(0, 0, 0).cg(0.12)); ctx.fill(CGRect(x: p.maxX - 2 * u, y: p.minY, width: 2 * u, height: p.height))
                    y += ph
                }
                x += pw
            }
        case .travertine:
            // Honed travertine: large slabs with faint joints, horizontal bedding streaks and small pores.
            ctx.saveGState()
            let slabW = 300 * u, slabH = 150 * u
            for _ in 0..<Int(bounds.height / (7 * u)) {
                let y = rnd() * bounds.height
                ctx.setFillColor((rnd() > 0.45 ? RGB(hex: 0xB9A888) : RGB(1, 1, 1)).cg(0.05 + rnd() * 0.08))
                ctx.fill(CGRect(x: 0, y: y, width: bounds.width, height: (1 + rnd() * 5) * u))
            }
            for _ in 0..<Int(bounds.width * bounds.height / (900 * u * u)) {
                let p = CGPoint(x: rnd() * bounds.width, y: rnd() * bounds.height)
                let w = (1.5 + rnd() * 5) * u
                ctx.setFillColor(RGB(hex: 0x8C7C62).cg(0.10 + rnd() * 0.12))
                ctx.fillEllipse(in: CGRect(x: p.x, y: p.y, width: w, height: w * 0.45))
            }
            ctx.setStrokeColor(RGB(hex: 0x9C8E76).cg(0.22)); ctx.setLineWidth(0.8 * u)
            var row = 0, y: CGFloat = 0
            while y < bounds.height {
                ctx.move(to: CGPoint(x: 0, y: y)); ctx.addLine(to: CGPoint(x: bounds.width, y: y))
                var x: CGFloat = row % 2 == 0 ? 0 : slabW / 2
                while x < bounds.width { ctx.move(to: CGPoint(x: x, y: y)); ctx.addLine(to: CGPoint(x: x, y: y + slabH)); x += slabW }
                y += slabH; row += 1
            }
            ctx.strokePath()
            ctx.restoreGState()
        case .brick:
            // Running bond: 2:1 bricks, light mortar, each brick a slightly different fired colour.
            let bw = 58 * u, bh = 19 * u, joint = 3 * u
            ctx.setFillColor(RGB(hex: 0xB9A796).cg()); ctx.fill(bounds)
            var y: CGFloat = 0, row = 0
            while y < bounds.height {
                var x: CGFloat = row % 2 == 0 ? 0 : -bw / 2
                while x < bounds.width {
                    let k = 0.82 + rnd() * 0.30
                    let tint = r.wall.mix(RGB(hex: 0x5E2E24), rnd() * 0.35).scaled(k)
                    ctx.setFillColor(tint.cg()); ctx.fill(CGRect(x: x + joint / 2, y: y + joint / 2, width: bw - joint, height: bh - joint))
                    x += bw
                }
                y += bh; row += 1
            }
        case .slats:
            // Vertical oak slats with dark shadow gaps and faint grain streaks.
            let sw = 30 * u, gap = 5 * u
            ctx.setFillColor(RGB(hex: 0x2A1C12).cg()); ctx.fill(bounds)
            var x: CGFloat = 0
            while x < bounds.width {
                let tone = r.wall.scaled(0.90 + rnd() * 0.18)
                let slat = CGRect(x: x, y: 0, width: sw - gap, height: bounds.height)
                ctx.setFillColor(tone.cg()); ctx.fill(slat)
                ctx.saveGState(); ctx.clip(to: slat)
                for _ in 0..<5 {
                    let gx = slat.minX + rnd() * slat.width
                    ctx.setFillColor(tone.scaled(0.82).cg(0.35)); ctx.fill(CGRect(x: gx, y: 0, width: 0.8 * u, height: bounds.height))
                }
                // Rounded edge: light on the left, shade on the right.
                let g = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                                   colors: [RGB(1, 1, 1).cg(0.10), RGB(0, 0, 0).cg(0), RGB(0, 0, 0).cg(0.22)] as CFArray, locations: [0, 0.5, 1])!
                ctx.drawLinearGradient(g, start: CGPoint(x: slat.minX, y: 0), end: CGPoint(x: slat.maxX, y: 0), options: [])
                ctx.restoreGState()
                x += sw
            }
        case .washi:
            // Long pale fibres drifting across the paper.
            ctx.saveGState()
            ctx.setLineCap(.round)
            for _ in 0..<Int(bounds.width * bounds.height / (2600 * u * u)) {
                let p = CGPoint(x: rnd() * bounds.width, y: rnd() * bounds.height)
                let len = (14 + rnd() * 46) * u, ang = rnd() * .pi
                ctx.setStrokeColor((rnd() > 0.5 ? RGB(1, 1, 1) : RGB(hex: 0xB8AC94)).cg(0.20 + rnd() * 0.25))
                ctx.setLineWidth((0.4 + rnd() * 0.7) * u)
                ctx.move(to: p)
                ctx.addQuadCurve(to: CGPoint(x: p.x + cos(ang) * len, y: p.y + sin(ang) * len),
                                 control: CGPoint(x: p.x + cos(ang + 0.4) * len * 0.5, y: p.y + sin(ang + 0.4) * len * 0.5))
                ctx.strokePath()
            }
            ctx.restoreGState()
        }
    }
}

// MARK: - wall label

/// A museum label: artist, title + date, wall text, credit. Compact form keeps artist and title only.
struct WallLabel {
    let caption: Caption
    let width: CGFloat
    let ink: RGB
    let material: Recipe.LabelMaterial
    let scale: CGFloat

    init(_ c: Caption, width: CGFloat, ink: RGB, material: Recipe.LabelMaterial, scale: CGFloat) {
        self.caption = c; self.width = width; self.material = material; self.scale = scale
        // Cards carry their own background, so their text colour follows the card, not the wall.
        switch material {
        case .ivoryCard: self.ink = RGB(hex: 0x231E17)
        case .acrylic: self.ink = RGB(hex: 0xE9E6E0)
        default: self.ink = ink
        }
    }

    var padding: CGFloat {
        switch material { case .ivoryCard, .acrylic: return 18 * scale; case .rule: return 0; case .print: return 0 }
    }
    var ruleInset: CGFloat { material == .rule ? 13 * scale : 0 }
    var textWidth: CGFloat { width - padding * 2 - ruleInset }

    func blocks(compact: Bool) -> [(NSAttributedString, CGFloat, Int)] {
        let k = scale
        let ink = self.ink.ns()
        func para(_ spacing: CGFloat = 0) -> NSParagraphStyle {
            let p = NSMutableParagraphStyle(); p.lineSpacing = spacing; p.lineBreakMode = .byWordWrapping; return p
        }
        var out: [(NSAttributedString, CGFloat, Int)] = []
        if let a = caption.artist {
            out.append((NSAttributedString(string: a, attributes: [.font: NSFont.systemFont(ofSize: 11.5 * k, weight: .semibold),
                                                                     .foregroundColor: ink, .paragraphStyle: para()]), 3 * k, 2))
        }
        let t = NSMutableAttributedString(string: caption.title, attributes: [.font: Composer.serif(15.5 * k, italic: true),
                                                                              .foregroundColor: ink, .paragraphStyle: para(1)])
        if let d = caption.date { t.append(NSAttributedString(string: ", \(d)", attributes: [.font: Composer.serif(15.5 * k), .foregroundColor: ink])) }
        out.append((t, compact ? 0 : 10 * k, compact ? 2 : 3))
        if compact { return out }
        if let s = caption.summary {
            out.append((NSAttributedString(string: s, attributes: [.font: NSFont.systemFont(ofSize: 10.5 * k), .foregroundColor: ink.withAlphaComponent(0.84),
                                                                     .paragraphStyle: para(2.5 * k)]), 10 * k, 8))
        }
        if let c = caption.credit {
            out.append((NSAttributedString(string: c.uppercased(), attributes: [.font: NSFont.systemFont(ofSize: 8.5 * k, weight: .medium),
                                                                                  .foregroundColor: ink.withAlphaComponent(0.6), .kern: 0.8 * k,
                                                                                  .paragraphStyle: para()]), 0, 2))
        }
        return out
    }

    func measured(compact: Bool) -> [(NSAttributedString, CGFloat, CGFloat)] {
        blocks(compact: compact).map { text, after, maxLines in
            let full = text.boundingRect(with: CGSize(width: textWidth, height: .greatestFiniteMagnitude),
                                         options: [.usesLineFragmentOrigin, .usesFontLeading]).height
            let font = text.attribute(.font, at: 0, effectiveRange: nil) as? NSFont ?? .systemFont(ofSize: 12)
            let ps = text.attribute(.paragraphStyle, at: 0, effectiveRange: nil) as? NSParagraphStyle
            let lineH = font.ascender - font.descender + font.leading + (ps?.lineSpacing ?? 0)
            return (text, min(ceil(full), ceil(lineH * CGFloat(maxLines))), after)
        }
    }

    func height(compact: Bool) -> CGFloat {
        measured(compact: compact).reduce(padding * 2) { $0 + $1.1 + $1.2 }
    }

    func draw(in rect: CGRect, compact: Bool, ctx: CGContext) {
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
        switch material {
        case .ivoryCard:
            ctx.saveGState()
            ctx.setShadow(offset: CGSize(width: 0, height: -2 * scale), blur: 8 * scale, color: RGB(0, 0, 0).cg(0.35))
            ctx.setFillColor(RGB(hex: 0xEDE3CC).cg()); ctx.fill(rect)
            ctx.restoreGState()
        case .acrylic:
            ctx.saveGState()
            ctx.setShadow(offset: CGSize(width: 0, height: -3 * scale), blur: 10 * scale, color: RGB(0, 0, 0).cg(0.5))
            ctx.setFillColor(RGB(hex: 0x2A2B2E).cg(0.92)); ctx.fill(rect)
            ctx.restoreGState()
            ctx.setStrokeColor(RGB(1, 1, 1).cg(0.10)); ctx.setLineWidth(0.8); ctx.stroke(rect.insetBy(dx: 0.4, dy: 0.4))
        case .rule:
            ctx.setFillColor(ink.cg(0.26)); ctx.fill(CGRect(x: rect.minX, y: rect.minY, width: 1.5 * scale, height: rect.height))
        case .print:
            break
        }
        var y = rect.maxY - padding
        let x = rect.minX + padding + ruleInset
        for (text, h, after) in measured(compact: compact) {
            y -= h
            text.draw(with: CGRect(x: x, y: y, width: textWidth, height: h),
                      options: [.usesLineFragmentOrigin, .usesFontLeading, .truncatesLastVisibleLine])
            y -= after
        }
        NSGraphicsContext.restoreGraphicsState()
    }
}
