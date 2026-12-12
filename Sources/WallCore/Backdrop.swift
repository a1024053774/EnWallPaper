import CoreImage
import Foundation

package enum WallFinish: String, CaseIterable, Sendable {
    case recommended, bleed, damask, travertine, original

    package var light: Lighting? {
        switch self {
        case .damask: return .pictureLight
        case .travertine: return .vault
        default: return nil
        }
    }

    func backdrop(for art: Artwork, tone: WallTone, customLight: Bool = true) -> Backdrop {
        if self == .recommended, let scene = LocalSection.section(of: art)?.scene(tone) {
            let wall = scene.image.map { Backdrop.wallpaper($0, scene.opacity) }
                ?? scene.finish.backdrop(for: art, tone: tone)
            return customLight && !scene.beams.isEmpty ? .lit(wall, scene.beams) : wall
        }
        switch self {
        case .original: return .none
        case .damask: return .mural("damask", tone == .light ? 0.46 : 0.76)
        case .travertine: return .mural("travertine", tone == .light ? 0.85 : 0.34)
        case .recommended, .bleed:
            if let scene = Curator.hanging(art, tone: tone) {
                return .mural(scene.mural, scene.opacity)
            }
            return self == .bleed ? .edges : .none
        }
    }
}

enum Backdrop: Sendable, Equatable {
    case none, edges, mural(String, CGFloat), wallpaper(URL, CGFloat)
    indirect case lit(Backdrop, [LocalSection.Beam])

    func draw(in ctx: CGContext, bounds: CGRect, picture: CGRect, image: CGImage, dark: Bool, light: Lighting) {
        ctx.saveGState()
        defer { ctx.restoreGState() }
        func drawMural(_ mural: CGImage, opacity: CGFloat) {
            let ratio = max(bounds.width / CGFloat(mural.width), bounds.height / CGFloat(mural.height))
            let w = CGFloat(mural.width) * ratio, h = CGFloat(mural.height) * ratio
            ctx.setAlpha(opacity)
            ctx.draw(mural, in: CGRect(x: bounds.midX - w / 2, y: bounds.midY - h / 2, width: w, height: h))
            ctx.setAlpha(1)
        }
        switch self {
        case .none: return
        case .lit(let wall, let beams):
            wall.draw(in: ctx, bounds: bounds, picture: picture, image: image, dark: dark, light: light)
            for beam in beams {
                guard let hex = UInt32(beam.color.dropFirst(), radix: 16) else { continue }
                let color = RGB(hex: hex)
                let stops = beam.curve.enumerated().map { index, alpha in
                    (CGFloat(index) / CGFloat(beam.curve.count - 1), color.cg(alpha))
                }
                Gallery.ellipse(ctx, center: CGPoint(x: bounds.width * beam.x, y: bounds.height * (1 - beam.y)),
                                rx: bounds.width * beam.rx, ry: bounds.height * beam.ry,
                                blend: beam.blend == "screen" ? .screen : .multiply, stops: stops)
            }
        case .wallpaper(let url, let opacity):
            guard let mural = try? ImageStore.cgImage(at: url, maxPixel: 6144) else { return }
            drawMural(mural, opacity: opacity)
        case .mural(let file, let opacity):
            guard let root = file.hasPrefix("ts-") ? AlbumPack.directory : Bundled.url("masterpieces")?.deletingLastPathComponent(),
                  let mural = try? ImageStore.cgImage(at: root.appendingPathComponent("Atmospheres/\(file).jpg")) else { return }
            drawMural(mural, opacity: opacity)
            // The secondary bounce belongs to the wall. It must not cross the frame,
            // or remain on when the user changes lamps.
            if file == "travertine" && light == .vault {
                let silver = RGB(hex: 0xEFF7FF)
                for x in [0.16, 0.50, 0.84] {
                    Gallery.ellipse(ctx, center: CGPoint(x: bounds.width * x, y: bounds.maxY),
                                    rx: bounds.width * 0.185, ry: bounds.height * 0.73, blend: .screen,
                                    stops: [(0, silver.cg(0.66)), (0.48, silver.cg(0.21)), (1, silver.cg(0))])
                }
            } else if file == "damask" && light == .pictureLight {
                let amber = RGB(hex: 0xFFC368)
                for x in [picture.minX, picture.maxX] {
                    Gallery.ellipse(ctx, center: CGPoint(x: x, y: picture.maxY),
                                    rx: bounds.width * 0.25, ry: bounds.height * 0.75, blend: .screen,
                                    stops: [(0, amber.cg(0.42)), (1, amber.cg(0))])
                }
            }
        case .edges:
            // Stretch only the outer bands into the margins. Hide the centre behind the
            // actual picture so a portrait never acquires a second face on the wall.
            let scale = 640 / max(bounds.width, bounds.height)
            guard let layer = CGContext(data: nil, width: max(1, Int(bounds.width * scale)),
                                        height: max(1, Int(bounds.height * scale)), bitsPerComponent: 8, bytesPerRow: 0,
                                        space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return }
            layer.scaleBy(x: scale, y: scale)
            layer.interpolationQuality = .high
            let xs = [bounds.minX, picture.minX, picture.maxX, bounds.maxX]
            let ys = [bounds.minY, picture.minY, picture.maxY, bounds.maxY]
            let band: [CGFloat] = [0, 0.19, 0.81, 1]
            for i in 0..<3 {
                for j in 0..<3 {
                    let src = CGRect(x: band[i], y: band[2-j], width: band[i+1]-band[i], height: band[j+1]-band[j])
                        .applying(CGAffineTransform(scaleX: CGFloat(image.width), y: CGFloat(image.height)))
                    let dst = CGRect(x: xs[i], y: ys[j], width: xs[i+1]-xs[i], height: ys[j+1]-ys[j])
                    if let tile = image.cropping(to: src.integral) { layer.draw(tile, in: dst.insetBy(dx: -1/scale, dy: -1/scale)) }
                }
            }
            guard let small = layer.makeImage() else { return }
            let input = CIImage(cgImage: small)
            let softened = input.clampedToExtent().applyingGaussianBlur(sigma: 3.2)
            guard let wash = Lights.ciContext.createCGImage(softened, from: input.extent) else { return }
            ctx.setAlpha(dark ? 0.38 : 0.50)
            ctx.draw(wash, in: bounds)
        }
    }
}
