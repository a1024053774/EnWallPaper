import AppKit
import CryptoKit

/// Text shown on the wall label, already in the chosen language.
public struct Caption: Sendable {
    public var artist: String?
    public var title: String
    public var date: String?
    public var summary: String?
    public var credit: String?
    public init(artist: String?, title: String, date: String?, summary: String?, credit: String?) {
        self.artist = artist; self.title = title; self.date = date; self.summary = summary; self.credit = credit
    }
    public init(_ a: Artwork) {
        self.init(artist: a.artist, title: a.title, date: a.date, summary: a.summary, credit: a.credit)
    }
}

/// Screen geometry in points plus its pixel scale; insets keep the label clear of the menu bar and Dock.
public struct Canvas: Sendable {
    public var size: CGSize
    public var scale: CGFloat
    public var topInset: CGFloat
    public var bottomInset: CGFloat
    public init(size: CGSize, scale: CGFloat, topInset: CGFloat = 32, bottomInset: CGFloat = 80) {
        self.size = size; self.scale = scale; self.topInset = topInset; self.bottomInset = bottomInset
    }
}

public enum Composer {
    /// Renders the picture for one screen, with an optional wall label, and returns the file written.
    public static func render(image: CGImage, canvas: Canvas, fit: FitMode, style: GalleryStyle = .floater,
                              lighting: Lighting = .auto, scale: CGFloat = 1, caption: Caption?,
                              position: CaptionPosition, to directory: URL) throws -> URL {
        let W = Int(canvas.size.width * canvas.scale), H = Int(canvas.size.height * canvas.scale)
        guard let ctx = CGContext(data: nil, width: W, height: H, bitsPerComponent: 8, bytesPerRow: 0,
                                  space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                  bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else {
            throw CocoaError(.fileWriteUnknown)
        }
        ctx.interpolationQuality = .high
        ctx.scaleBy(x: canvas.scale, y: canvas.scale)        // draw in points from here on
        let bounds = CGRect(origin: .zero, size: canvas.size)
        let imgSize = CGSize(width: image.width, height: image.height)

        switch fit {
        case .fill:
            let s = max(bounds.width / imgSize.width, bounds.height / imgSize.height)
            let r = CGRect(x: (bounds.width - imgSize.width * s) / 2, y: (bounds.height - imgSize.height * s) / 2,
                           width: imgSize.width * s, height: imgSize.height * s)
            ctx.draw(image, in: r)
            if let caption, position != .off {
                drawLabel(caption, in: ctx, bounds: bounds, canvas: canvas, position: position)
            }
        case .matte:
            // Hung on a gallery wall; the label is laid out beside the frame and never overlaps it.
            Gallery.render(image: image, in: ctx, bounds: bounds, canvas: canvas, style: style, lighting: lighting, scale: scale,
                           caption: position == .off ? nil : caption, position: position)
        }

        guard let out = ctx.makeImage() else { throw CocoaError(.fileWriteUnknown) }
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        // A fresh name every time: macOS keeps showing the old picture when a name is reused, even when two names alternate.
        let file = directory.appendingPathComponent("wall-\(Int(Date().timeIntervalSince1970 * 1000))-\(W)x\(H).jpg")
        let rep = NSBitmapImageRep(cgImage: out)
        guard let data = rep.representation(using: .jpeg, properties: [.compressionFactor: 0.92]) else {
            throw CocoaError(.fileWriteUnknown)
        }
        try data.write(to: file)
        return file
    }

    // MARK: wall label

    static let paper = NSColor(srgbRed: 0.965, green: 0.953, blue: 0.925, alpha: 0.94)
    static let ink = NSColor(srgbRed: 0.10, green: 0.10, blue: 0.09, alpha: 1)
    static let muted = NSColor(srgbRed: 0.42, green: 0.41, blue: 0.38, alpha: 1)

    static func serif(_ size: CGFloat, italic: Bool = false) -> NSFont {
        let base = NSFont.systemFont(ofSize: size)
        var d = base.fontDescriptor.withDesign(.serif) ?? base.fontDescriptor
        if italic { d = d.withSymbolicTraits(.italic) }
        return NSFont(descriptor: d, size: size) ?? base
    }

    static func drawLabel(_ c: Caption, in ctx: CGContext, bounds: CGRect, canvas: Canvas, position: CaptionPosition) {
        // Size the label to the screen: ~22% of width, clamped.
        let width = min(max(bounds.width * 0.22, 300), 420)
        let pad: CGFloat = 22, inner = width - pad * 2
        let k = width / 340   // type scale

        func para(_ spacing: CGFloat = 0, lines: Int = 0) -> NSMutableParagraphStyle {
            let p = NSMutableParagraphStyle()
            p.lineSpacing = spacing
            p.lineBreakMode = .byWordWrapping
            return p
        }
        var blocks: [(NSAttributedString, CGFloat, Int)] = []   // text, space after, max lines
        if let a = c.artist {
            blocks.append((NSAttributedString(string: a, attributes: [
                .font: NSFont.systemFont(ofSize: 12.5 * k, weight: .semibold), .foregroundColor: ink, .paragraphStyle: para()]), 3 * k, 2))
        }
        let t = NSMutableAttributedString(string: c.title, attributes: [
            .font: serif(18 * k, italic: true), .foregroundColor: ink, .paragraphStyle: para(1)])
        if let d = c.date {
            t.append(NSAttributedString(string: ", \(d)", attributes: [.font: serif(18 * k), .foregroundColor: ink]))
        }
        blocks.append((t, 12 * k, 3))
        if let s = c.summary {
            blocks.append((NSAttributedString(string: s, attributes: [
                .font: NSFont.systemFont(ofSize: 11.5 * k), .foregroundColor: ink.withAlphaComponent(0.86), .paragraphStyle: para(2.5 * k)]), 12 * k, 7))
        }
        if let cr = c.credit {
            blocks.append((NSAttributedString(string: cr.uppercased(), attributes: [
                .font: NSFont.systemFont(ofSize: 9 * k, weight: .medium), .foregroundColor: muted, .kern: 0.9 * k, .paragraphStyle: para()]), 0, 2))
        }

        // Measure each block, clamped to its line budget.
        let measured = blocks.map { (text, after, maxLines) -> (NSAttributedString, CGFloat, CGFloat) in
            let full = text.boundingRect(with: CGSize(width: inner, height: .greatestFiniteMagnitude),
                                         options: [.usesLineFragmentOrigin, .usesFontLeading]).height
            let font = text.attribute(.font, at: 0, effectiveRange: nil) as? NSFont ?? .systemFont(ofSize: 12)
            let ps = text.attribute(.paragraphStyle, at: 0, effectiveRange: nil) as? NSParagraphStyle
            let lineH = font.ascender - font.descender + font.leading + (ps?.lineSpacing ?? 0)
            return (text, min(ceil(full), ceil(lineH * CGFloat(maxLines))), after)
        }
        let height = measured.reduce(pad * 2) { $0 + $1.1 + $1.2 }
        let margin: CGFloat = 36
        let x: CGFloat, y: CGFloat
        switch position {
        case .topLeft, .bottomLeft: x = margin
        case .topRight, .bottomRight: x = bounds.width - width - margin
        default: x = (bounds.width - width) / 2
        }
        switch position {
        case .topLeft, .topRight: y = bounds.height - canvas.topInset - margin * 0.6 - height
        default: y = canvas.bottomInset + margin * 0.4
        }
        let card = CGRect(x: x, y: y, width: width, height: height)

        let ns = NSGraphicsContext(cgContext: ctx, flipped: false)
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = ns
        ctx.saveGState()
        ctx.setShadow(offset: CGSize(width: 0, height: -2), blur: 18, color: CGColor(gray: 0, alpha: 0.22))
        paper.setFill()
        NSBezierPath(rect: card).fill()     // square corners, like a printed museum label
        ctx.restoreGState()

        var cursor = card.maxY - pad
        for (text, h, after) in measured {
            cursor -= h
            text.draw(with: CGRect(x: card.minX + pad, y: cursor, width: inner, height: h),
                      options: [.usesLineFragmentOrigin, .usesFontLeading, .truncatesLastVisibleLine])
            cursor -= after
        }
        NSGraphicsContext.restoreGraphicsState()
    }
}

/// Downloads full-size images once and keeps them in Caches.
public enum ImageStore {
    public static let directory: URL = {
        let d = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0].appendingPathComponent("EnWallPaper/originals")
        try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        return d
    }()

    public static func localFile(for url: URL) async throws -> URL {
        if url.isFileURL { return url }
        let name = SHA256.hash(data: Data(url.absoluteString.utf8)).prefix(12).map { String(format: "%02x", $0) }.joined()
        let file = directory.appendingPathComponent(name + ".img")
        if FileManager.default.fileExists(atPath: file.path) { return file }
        let (tmp, resp) = try await HTTP.session.download(from: url)
        guard let http = resp as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
            throw SourceError.badResponse("Image HTTP \((resp as? HTTPURLResponse)?.statusCode ?? -1)")
        }
        try? FileManager.default.removeItem(at: file)
        try FileManager.default.moveItem(at: tmp, to: file)
        return file
    }

    public static func cgImage(at file: URL) throws -> CGImage {
        guard let src = CGImageSourceCreateWithURL(file as CFURL, nil),
              let img = CGImageSourceCreateImageAtIndex(src, 0, [kCGImageSourceShouldCacheImmediately: true] as CFDictionary) else {
            throw SourceError.badResponse("Unreadable image")
        }
        return img
    }
}
