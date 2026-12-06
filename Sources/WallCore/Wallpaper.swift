import AppKit

public struct ApplyOptions: Sendable {
    public var fit: FitMode = .fill
    public var style: GalleryStyle = .floater
    public var lighting: Lighting = .auto
    /// Size of the work on the wall relative to the style's own hanging (1 = as the style hangs it).
    public var scale: CGFloat = 1
    public var position: CaptionPosition = .bottomRight
    public var language: CaptionLanguage = .original
    public init() {}
}

public struct ApplyResult: Sendable {
    public var files: [URL]
    public var caption: Caption?
    public var translationNote: Translator.Outcome?
}

public enum Wallpaper {
    public static let renderDirectory: URL = {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("EnWallPaper/rendered")
    }()

    /// The source strings of `art`'s caption that translation is asked to translate. Catalogue Chinese titles are
    /// already data, so in that case only the wall text is translated.
    public static func translationTexts(for art: Artwork, language: CaptionLanguage) -> [String] {
        let c = Caption(art)
        guard language != .original else { return [] }
        if language == .zhHans, art.titleZh != nil {
            guard let s = c.summary, !s.isEmpty else { return [] }
            return [s]
        }
        return [c.title, c.summary ?? ""].filter { !$0.isEmpty }
    }

    /// Builds the wall label in the requested language. Falls back to the source text when translation is unavailable.
    public static func caption(for art: Artwork, language: CaptionLanguage) async -> (Caption, Translator.Outcome?) {
        var c = Caption(art)
        guard language != .original else { return (c, nil) }
        if language == .zhHans, let zh = art.titleZh {
            // Wikidata's Chinese title is the name the work is known by; only the wall text needs translating.
            c.title = zh
            if let a = art.artistZh { c.artist = a }
            guard let s = c.summary, !s.isEmpty else { return (c, nil) }
            let o = await Translator.shared.translate([s], from: art.language, to: language.rawValue)
            if case .translated(let out) = o { c.summary = out[0] }
            return (c, o)
        }
        let fields = [c.title, c.summary ?? ""]
        let outcome = await Translator.shared.translate(fields.filter { !$0.isEmpty }, from: art.language, to: language.rawValue)
        if case .translated(let out) = outcome {
            c.title = out[0]
            if c.summary?.isEmpty == false { c.summary = out[1] }
        }
        return (c, outcome)
    }

    /// Renders and sets the wallpaper on every screen.
    @MainActor
    public static func apply(_ art: Artwork, options: ApplyOptions) async throws -> ApplyResult {
        let file = try await ImageStore.localFile(for: art.imageURL)
        let image = try ImageStore.cgImage(at: file)
        let (caption, note) = options.position == .off ? (Caption(art), nil) : await caption(for: art, language: options.language)
        var written: [URL] = []
        for screen in NSScreen.screens {
            let f = screen.frame, v = screen.visibleFrame
            let canvas = Canvas(size: f.size, scale: screen.backingScaleFactor,
                                topInset: max(f.maxY - v.maxY, 28), bottomInset: max(v.minY - f.minY, 24))
            let out = try Composer.render(image: image, canvas: canvas, fit: options.fit, style: options.style, lighting: options.lighting, scale: options.scale,
                                          caption: options.position == .off ? nil : caption,
                                          position: options.position, to: renderDirectory)
            try NSWorkspace.shared.setDesktopImageURL(out, for: screen, options: [
                .imageScaling: NSImageScaling.scaleProportionallyUpOrDown.rawValue,
                .allowClipping: true,
            ])
            written.append(out)
        }
        prune(keeping: Set(written))
        return ApplyResult(files: written, caption: caption, translationNote: note)
    }

    /// Copies the untouched original into `folder` with a readable name.
    public static func save(_ art: Artwork, to folder: URL) async throws -> URL {
        let file = try await ImageStore.localFile(for: art.imageURL)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let ext: String = {
            guard let src = CGImageSourceCreateWithURL(file as CFURL, nil), let type = CGImageSourceGetType(src) as String? else { return "jpg" }
            return type.contains("png") ? "png" : type.contains("heic") ? "heic" : "jpg"
        }()
        let base = [art.artist, art.title].compactMap { $0 }.joined(separator: " – ")
            .replacingOccurrences(of: #"[/:\\?*"<>|]"#, with: " ", options: .regularExpression)
        var dest = folder.appendingPathComponent(String(base.prefix(120))).appendingPathExtension(ext)
        var n = 2
        while FileManager.default.fileExists(atPath: dest.path) {
            dest = folder.appendingPathComponent("\(base.prefix(120)) \(n)").appendingPathExtension(ext); n += 1
        }
        try FileManager.default.copyItem(at: file, to: dest)
        return dest
    }

    /// Old renders are only needed while macOS still shows them; keep the current set plus a few.
    static func prune(keeping current: Set<URL>) {
        let fm = FileManager.default
        guard let files = try? fm.contentsOfDirectory(at: renderDirectory, includingPropertiesForKeys: [.contentModificationDateKey]) else { return }
        func modified(_ u: URL) -> Date { (try? u.resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate ?? .distantPast }
        let old = files.filter { !current.contains($0) }.sorted { modified($0) > modified($1) }
        for f in old.dropFirst(4) { try? fm.removeItem(at: f) }
    }
}
