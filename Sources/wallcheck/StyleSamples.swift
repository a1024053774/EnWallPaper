import AppKit
import WallCore

/// Renders every gallery style and lighting with real paintings into <out>/styles, then a contact sheet.
func styleSamples(out: URL, pixelScale: CGFloat = 1, artScale: CGFloat = 1) async -> Int {
    let works: [(String, Artwork)] = [
        ("monet", Artwork(id: "s1", source: .masterpieces, title: "Impression, Sunrise", artist: "Claude Monet", date: "1872",
                          summary: "The port of Le Havre in morning mist; the critic who mocked its title gave Impressionism its name.",
                          credit: "Musée Marmottan Monet, Paris",
                          imageURL: URL(string: "https://commons.wikimedia.org/wiki/Special:FilePath/Monet%20-%20Impression%2C%20Sunrise.jpg?width=2560")!)),
        ("cranach", Artwork(id: "s2", source: .met, title: "The Judgment of Paris", artist: "Lucas Cranach the Elder", date: "ca. 1528",
                            summary: "Oil on beech · 101.9 × 71.1 cm", credit: "The Metropolitan Museum of Art, New York",
                            imageURL: URL(string: "https://images.metmuseum.org/CRDImages/ep/original/DP280358.jpg")!)),
        ("starry", Artwork(id: "s3", source: .masterpieces, title: "The Starry Night", artist: "Vincent van Gogh", date: "1889",
                           summary: "Painted from the window of his room at Saint-Rémy, just before sunrise, with a village added from memory.",
                           credit: "Museum of Modern Art, New York",
                           imageURL: URL(string: "https://commons.wikimedia.org/wiki/Special:FilePath/VanGogh-starry_night_ballance1.jpg?width=2560")!)),
        ("wave", Artwork(id: "s4", source: .masterpieces, title: "The Great Wave off Kanagawa", artist: "Katsushika Hokusai", date: "c. 1831",
                         summary: "Woodblock print, from Thirty-six Views of Mount Fuji.", credit: "Public domain",
                         imageURL: URL(string: "https://commons.wikimedia.org/wiki/Special:FilePath/Tsunami_by_hokusai_19th_century.jpg?width=2560")!)),
    ]
    let dir = out.appendingPathComponent("styles")
    try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    let tmp = dir.appendingPathComponent("tmp")
    let laptop = Canvas(size: CGSize(width: 1512, height: 982), scale: pixelScale, topInset: 33, bottomInset: 70)
    var jobs: [(String, Artwork, Canvas, GalleryStyle, Lighting, CaptionPosition, CGFloat)] = []
    let byStyle: [GalleryStyle: Int] = [.floater: 0, .whiteCube: 3, .salon: 1, .darkroom: 0, .concrete: 3, .washi: 3, .brick: 2, .slats: 1, .midnight: 2,
                                        .gallery: 3, .linen: 1, .sage: 0, .stone: 2, .slate: 1, .oxblood: 1, .forest: 0,
                                        .dove: 1, .oak: 3, .brinjal: 2, .rijks: 1, .walnut: 1]
    // Light walls first, then dark, so the sheet reads as the two sets the settings show.
    for t in WallTone.allCases {
        for s in GalleryStyle.styles(t) { let (name, art) = works[byStyle[s] ?? 0]; jobs.append(("\(t.rawValue)-\(s.rawValue)-\(name)", art, laptop, s, .auto, .bottomRight, artScale)) }
    }
    for l in Lighting.allCases where l != .auto { jobs.append(("lamp-\(l.rawValue)-starry", works[2].1, laptop, .slate, l, .bottomRight, 1)) }
    for k in [0.6, 1.25] as [CGFloat] { jobs.append(("scale-\(Int(k * 100))-cranach", works[1].1, laptop, .linen, .auto, .bottomRight, k)) }
    jobs.append(("portrait-screen", works[0].1, Canvas(size: CGSize(width: 1080, height: 1920), scale: 1, topInset: 33, bottomInset: 70), .whiteCube, .auto, .bottomRight, 1))
    jobs.append(("ultrawide", works[1].1, Canvas(size: CGSize(width: 3440, height: 1440), scale: 1, topInset: 33, bottomInset: 70), .salon, .auto, .topLeft, 1))
    jobs.append(("below-label", works[1].1, laptop, .darkroom, .auto, .bottomCenter, 1))

    var failures = 0
    var files: [(String, URL)] = []
    for (name, art, canvas, style, light, pos, scale) in jobs {
        do {
            let img = try ImageStore.cgImage(at: try await ImageStore.localFile(for: art.imageURL))
            let f = try Composer.render(image: img, canvas: canvas, fit: .matte, style: style, lighting: light, scale: scale,
                                        caption: Caption(art), position: pos, to: tmp)
            let dst = dir.appendingPathComponent("\(name).jpg")
            try? FileManager.default.removeItem(at: dst)
            try FileManager.default.moveItem(at: f, to: dst)
            files.append((name, dst))
            print("   ✓ \(name)")
        } catch {
            failures += 1
            print("   ✗ \(name): \(error.localizedDescription)")
        }
    }
    try? FileManager.default.removeItem(at: tmp)
    contactSheet(files.filter { !$0.0.hasPrefix("portrait") && !$0.0.hasPrefix("ultra") }, to: dir.appendingPathComponent("_sheet.jpg"))
    return failures
}

/// 3-column grid of 16:10 samples with captions, for reviewing styles side by side.
func contactSheet(_ files: [(String, URL)], to url: URL) {
    let cols = 3, cw: CGFloat = 756, ch: CGFloat = 491, pad: CGFloat = 24, cap: CGFloat = 30
    let rows = (files.count + cols - 1) / cols
    let W = CGFloat(cols) * (cw + pad) + pad, H = CGFloat(rows) * (ch + cap + pad) + pad
    let ctx = CGContext(data: nil, width: Int(W), height: Int(H), bitsPerComponent: 8, bytesPerRow: 0,
                        space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    ctx.setFillColor(CGColor(gray: 0.12, alpha: 1)); ctx.fill(CGRect(x: 0, y: 0, width: W, height: H))
    NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
    for (i, (name, file)) in files.enumerated() {
        let c = i % cols, r = i / cols
        let x = pad + CGFloat(c) * (cw + pad), y = H - pad - CGFloat(r + 1) * (ch + cap + pad) + pad
        if let img = try? ImageStore.cgImage(at: file) { ctx.draw(img, in: CGRect(x: x, y: y + cap, width: cw, height: ch)) }
        NSAttributedString(string: name, attributes: [.font: NSFont.systemFont(ofSize: 17, weight: .medium), .foregroundColor: NSColor.white])
            .draw(at: CGPoint(x: x, y: y + 6))
    }
    let rep = NSBitmapImageRep(cgImage: ctx.makeImage()!)
    try? rep.representation(using: .jpeg, properties: [.compressionFactor: 0.85])?.write(to: url)
}
