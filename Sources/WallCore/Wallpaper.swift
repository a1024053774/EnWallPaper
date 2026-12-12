import AppKit

public struct ApplyOptions: Sendable {
    public var fit: FitMode = .fill
    package var customLight = false
    package var finish: WallFinish = .original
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

/// A connected screen, by an id that stays the same when it is unplugged and plugged in again.
public struct Display: Identifiable, Hashable, Sendable {
    public let id: String
    public let name: String

    @MainActor public static var connected: [Display] { NSScreen.screens.compactMap { s in s.displayUUID.map { Display(id: $0, name: s.localizedName) } } }
}

extension NSScreen {
    var displayUUID: String? {
        guard let n = deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? CGDirectDisplayID,
              let uuid = CGDisplayCreateUUIDFromDisplayID(n)?.takeRetainedValue() else { return nil }
        return CFUUIDCreateString(nil, uuid) as String
    }
}

public enum Wallpaper {
    public static let renderDirectory: URL = {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("EnWallPaper/rendered")
    }()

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
        var fields: [(kind: String, text: String)] = []
        if !c.title.isEmpty { fields.append(("title", c.title)) }
        if let summary = c.summary, !summary.isEmpty { fields.append(("summary", summary)) }
        guard !fields.isEmpty else { return (c, nil) }
        let outcome = await Translator.shared.translate(fields.map(\.text), from: art.language, to: language.rawValue)
        if case .translated(let out) = outcome {
            for (field, translated) in zip(fields, out) {
                if field.kind == "title" { c.title = translated } else { c.summary = translated }
            }
        }
        return (c, outcome)
    }

    /// Renders and sets the wallpaper on the screens with these ids (`Display.id`).
    @MainActor
    public static func apply(_ art: Artwork, options: ApplyOptions, to displays: Set<String>) async throws -> ApplyResult {
        let targetScreens = NSScreen.screens.filter { screen in screen.displayUUID.map(displays.contains) == true }
        guard !targetScreens.isEmpty else { throw SourceError.badResponse("No selected screen is connected") }
        // Decode no more pixels than the largest target can show. Huge museum scans otherwise cost hundreds of MB of memory.
        let largestOutput = targetScreens.map { max($0.frame.width, $0.frame.height) * $0.backingScaleFactor }.max() ?? 2048
        // Caption translation, image decoding and JPEG rendering are independent. Keep all of the expensive pixel
        // work off the UI actor; even on a single screen the browse/menu UI stays responsive while the wallpaper renders.
        async let captionWork: (Caption, Translator.Outcome?) = options.position == .off ? (Caption(art), nil) : caption(for: art, language: options.language)
        let file = try await ImageStore.localFile(for: art.imageURL)
        let image = try await Task.detached(priority: .userInitiated) {
            try ImageStore.cgImage(at: file, maxPixel: largestOutput)
        }.value
        let (caption, note) = await captionWork

        struct RenderTarget: Sendable { var index: Int; var canvas: Canvas; var key: String }
        let renderTargets = targetScreens.enumerated().map { index, screen -> RenderTarget in
            let f = screen.frame, v = screen.visibleFrame
            let canvas = Canvas(size: f.size, scale: screen.backingScaleFactor,
                                topInset: max(f.maxY - v.maxY, 28), bottomInset: max(v.minY - f.minY, 24))
            let key = "\(canvas.size.width)x\(canvas.size.height)|\(canvas.scale)|\(canvas.topInset)|\(canvas.bottomInset)"
            return RenderTarget(index: index, canvas: canvas, key: key)
        }
        // Identical screens need one render, not one CPU-intensive full-screen render each. Different sizes render in
        // parallel up to 4K class; very large 5K/6K bitmaps run one at a time so a multi-screen apply cannot spike
        // hundreds of MB merely to overlap two renders.
        var seen: Set<String> = []
        let uniqueTargets = renderTargets.filter { seen.insert($0.key).inserted }
        let pixels = { (t: RenderTarget) in t.canvas.size.width * t.canvas.size.height * t.canvas.scale * t.canvas.scale }
        let parallel = uniqueTargets.count > 1 && uniqueTargets.map(pixels).max() ?? 0 <= 10_000_000
        let backdrop = options.finish.backdrop(for: art, tone: options.style.tone, customLight: options.customLight)
        let renderOne = { @Sendable (target: RenderTarget) in
            try Composer.render(image: image, canvas: target.canvas, fit: options.fit, style: options.style, lighting: options.lighting, scale: options.scale,
                                caption: options.position == .off ? nil : caption,
                                position: options.position, to: renderDirectory, backdrop: backdrop)
        }
        let rendered: [String: URL]
        if parallel {
            rendered = try await withThrowingTaskGroup(of: (String, URL).self) { group in
                for target in uniqueTargets {
                    group.addTask(priority: .userInitiated) { (target.key, try renderOne(target)) }
                }
                var out: [String: URL] = [:]
                for try await (key, url) in group { out[key] = url }
                return out
            }
        } else {
            rendered = try await Task.detached(priority: .userInitiated) {
                var out: [String: URL] = [:]
                for target in uniqueTargets { out[target.key] = try renderOne(target) }
                return out
            }.value
        }
        var written: [URL] = []
        for target in renderTargets {
            guard let out = rendered[target.key] else { continue }
            let screen = targetScreens[target.index]
            try NSWorkspace.shared.setDesktopImageURL(out, for: screen, options: [
                .imageScaling: NSImageScaling.scaleProportionallyUpOrDown.rawValue,
                .allowClipping: true,
            ])
            if !written.contains(out) { written.append(out) }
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

    /// Deletes renders macOS no longer shows, with the copies it made of them. Other Spaces and screens, also unplugged
    /// ones, can still show an old render, so everything in macOS's own record stays; so do the last few, because that
    /// record is written a moment after the wallpaper changes.
    static func prune(keeping current: Set<URL>) {
        let fm = FileManager.default
        guard let shown = shownRenders(),
              let files = try? fm.contentsOfDirectory(at: renderDirectory, includingPropertiesForKeys: [.contentModificationDateKey]) else { return }
        func modified(_ u: URL) -> Date { (try? u.resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate ?? .distantPast }
        let keep = shown.union(current.map(\.lastPathComponent))
        let old = files.filter { !keep.contains($0.lastPathComponent) }.sorted { modified($0) > modified($1) }.dropFirst(4)
        for f in old { try? fm.removeItem(at: f) }
        SystemWallpaperCache.forget(old.map { renderDirectory.appendingPathComponent($0.lastPathComponent).path })
    }

    /// File names of our renders in macOS's record of every Space's and screen's wallpaper; nil when it cannot be read.
    /// The record nests binary property lists, in which the (percent-encoded) URLs are plain ASCII.
    public static func shownRenders() -> Set<String>? {
        let record = renderDirectory.deletingLastPathComponent().deletingLastPathComponent().appendingPathComponent("com.apple.wallpaper/Store/Index.plist")
        guard let data = try? Data(contentsOf: record) else { return nil }
        return Set(String(decoding: data, as: Unicode.ASCII.self).matches(of: #/wall-\d+-\d+x\d+\.jpg/#).map { String($0.output) })
    }
}
