import CryptoKit
import AppKit
import ImageIO
import SwiftUI

/// Broadsheet look: newsprint, black ink, double rules, a Didot masthead, serif headlines and small-caps kickers.
enum Theme {
    static let paper = Color(nsColor: dyn(light: (0.949, 0.933, 0.890), dark: (0.086, 0.084, 0.078)))
    static let paperRaised = Color(nsColor: dyn(light: (0.965, 0.952, 0.918), dark: (0.118, 0.114, 0.106)))
    static let ink = Color(nsColor: dyn(light: (0.067, 0.067, 0.063), dark: (0.918, 0.902, 0.863)))
    static let muted = ink.opacity(0.58)
    static let faint = ink.opacity(0.36)
    static let hairline = ink.opacity(0.22)

    static func dyn(light: (CGFloat, CGFloat, CGFloat), dark: (CGFloat, CGFloat, CGFloat)) -> NSColor {
        NSColor(name: nil) { a in
            let c = a.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua ? dark : light
            return NSColor(srgbRed: c.0, green: c.1, blue: c.2, alpha: 1)
        }
    }

    static func serif(_ size: CGFloat, italic: Bool = false, weight: Font.Weight = .regular) -> Font {
        let f = Font.system(size: size, weight: weight, design: .serif)
        return italic ? f.italic() : f
    }

    /// The nameplate face. Didot has no CJK glyphs; Chinese falls back to the system serif (Songti).
    static func masthead(_ size: CGFloat) -> Font { .custom("Didot", size: size).weight(.bold) }

    /// Small uppercase tracking used for kickers, section heads and credits.
    static func caps(_ size: CGFloat = 10.5) -> Font { .system(size: size, weight: .semibold, design: .serif) }
}

/// Thick-over-thin rule under the nameplate and above sections.
struct DoubleRule: View {
    var body: some View {
        VStack(spacing: 2) {
            Rectangle().fill(Theme.ink).frame(height: 2)
            Rectangle().fill(Theme.ink).frame(height: 0.7)
        }
    }
}

struct InkRule: View {
    var weight: CGFloat = 1
    var body: some View { Rectangle().fill(Theme.ink).frame(height: weight) }
}

/// Local view state without SwiftUI's state macro (its plugin ships only with full Xcode).
final class Box<T>: ObservableObject {
    @Published var value: T
    init(_ v: T) { value = v }
}

struct Hairline: View {
    var body: some View { Rectangle().fill(Theme.hairline).frame(height: 1) }
}

struct VHairline: View {
    var body: some View { Rectangle().fill(Theme.hairline).frame(width: 1) }
}

/// "( 247 )" style metadata.
struct Paren: View {
    let text: String
    var body: some View {
        Text("( \(text) )").font(.system(size: 11).monospacedDigit()).foregroundStyle(Theme.muted)
    }
}

struct SectionHead: View {
    let text: String
    var body: some View {
        Text(text.uppercased()).font(Theme.caps()).tracking(1.6).foregroundStyle(Theme.muted)
    }
}

/// A small-caps dropdown in the index row: "CENTURY  19th c. ▾".
struct IndexMenu<T: Hashable>: View {
    let title: String
    let current: String
    let options: [(T, String)]
    var allLabel: String? = nil      // the first entry, which clears the choice; "全部" unless given
    let action: (T?) -> Void

    var body: some View {
        Menu {
            Button(allLabel ?? L.t("all")) { action(nil) }
            Divider()
            ForEach(options, id: \.0) { o in Button(o.1) { action(o.0) } }
        } label: {
            // One Text: a borderless menu label shows only its first text view.
            Text(title.uppercased()).font(Theme.caps(9.5)).tracking(1.4).foregroundColor(Theme.muted)
                + Text("  \(current)").font(Theme.serif(13, italic: true)).foregroundColor(Theme.ink)
        }
        .menuStyle(.borderlessButton).fixedSize()
    }
}

/// Square ink button; the one strong element on a screen.
struct InkButtonStyle: ButtonStyle {
    @Environment(\.isEnabled) var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(Theme.serif(14, weight: .semibold))
            .foregroundStyle(Theme.paper)
            .padding(.horizontal, 18).padding(.vertical, 10)
            .frame(maxWidth: .infinity)
            .background(Theme.ink.opacity(configuration.isPressed ? 0.8 : (enabled ? 1 : 0.4)))
            .contentShape(Rectangle())
    }
}

/// Text-only button with an underline on hover.
struct QuietButtonStyle: ButtonStyle {
    var active = false
    func makeBody(configuration: Configuration) -> some View {
        QuietLabel(label: configuration.label, active: active, pressed: configuration.isPressed)
    }
    struct QuietLabel<Label: View>: View {
        let label: Label
        let active: Bool
        let pressed: Bool
        @StateObject private var hover = Box(false)
        var body: some View {
            label
                .font(Theme.serif(13))
                .foregroundStyle(active || hover.value ? Theme.ink : Theme.muted)
                .opacity(pressed ? 0.6 : 1)
                .overlay(alignment: .bottom) {
                    Rectangle().fill(Theme.ink).frame(height: 1).offset(y: 3).opacity(active ? 1 : (hover.value ? 0.35 : 0))
                }
                .contentShape(Rectangle())
                .onHover { hover.value = $0 }
                .animation(.easeOut(duration: 0.15), value: hover.value)
        }
    }
}

// MARK: - thumbnails

/// Downsamples remote or local images to thumbnail size. Each remote image is kept on disk once, as a JPEG of at most
/// `diskPixel` (the largest size any view asks for), and in memory at the size each view asked for.
actor ThumbLoader {
    static let shared = ThumbLoader()
    static let diskPixel = 900
    private let cache = NSCache<NSString, NSImage>()
    private var inflight: [String: Task<NSImage?, Never>] = [:]
    private var diskInflight: [String: Task<Prefetch, Never>] = [:]

    private init() {
        // Roughly 100MB of decoded thumbnails; without a cost limit a long browsing session can accumulate every image it passed.
        cache.countLimit = 300
        cache.totalCostLimit = 100 << 20
    }

    enum Prefetch { case cached, saved, failed, rateLimited(seconds: Int) }

    func image(_ url: URL, maxPixel: Int, retryOnCorruptDisk: Bool = true) async -> NSImage? {
        let key = "\(url.absoluteString)#\(maxPixel)"
        if let hit = cache.object(forKey: key as NSString) { return hit }
        if let t = inflight[key] { return await t.value }

        let file: URL
        if url.isFileURL {
            file = url
        } else {
            guard let cachedFile = Self.diskFile(url) else { return nil }
            // Download and cache the canonical 900px JPEG once per artwork. Every size requested by grid/detail views
            // then decodes from that file, so a visible click and speculative prefetch never start duplicate downloads.
            switch await ensureDisk(url) {
            case .cached, .saved: file = cachedFile
            case .failed, .rateLimited: return nil
            }
        }

        let t = Task<NSImage?, Never>.detached(priority: .userInitiated) {
            guard let src = CGImageSourceCreateWithURL(file as CFURL, nil), CGImageSourceGetType(src) != nil,
                  let img = Self.downsample(src, maxPixel) else {
                if !url.isFileURL { try? FileManager.default.removeItem(at: file) }   // corrupt cache: a later visible retry fetches it again
                return nil
            }
            return img
        }
        inflight[key] = t
        let img = await t.value
        inflight[key] = nil
        if let img {
            cache.setObject(img, forKey: key as NSString, cost: max(1, Int(img.size.width * img.size.height * 4)))
            return img
        }
        // A cache file can pass ImageIO's cheap type probe yet still fail the real downsample. The decode task has
        // removed it above, so one recursive pass downloads it again instead of leaving the cell permanently blank.
        if retryOnCorruptDisk, !url.isFileURL { return await image(url, maxPixel: maxPixel, retryOnCorruptDisk: false) }
        return nil
    }

    /// For the offline pack and next-up prefetching: put the image on disk without keeping it in memory. Concurrent
    /// callers share one download rather than treating the same URL as independent work.
    static func prefetch(_ url: URL) async -> Prefetch { await shared.ensureDisk(url) }

    private func ensureDisk(_ url: URL) async -> Prefetch {
        let key = url.absoluteString
        if let t = diskInflight[key] { return await t.value }
        let t = Task<Prefetch, Never>.detached(priority: .utility) { await Self.downloadAndStore(url) }
        diskInflight[key] = t
        let result = await t.value
        diskInflight[key] = nil
        return result
    }

    private static func downloadAndStore(_ url: URL) async -> Prefetch {
        guard let file = diskFile(url) else { return .failed }
        if FileManager.default.fileExists(atPath: file.path) {
            if let probe = CGImageSourceCreateWithURL(file as CFURL, nil), CGImageSourceGetType(probe) != nil { return .cached }
            try? FileManager.default.removeItem(at: file)   // interrupted caches from older versions are fetched again
        }
        switch await fetch(url) {
        case .file(let downloaded, let temporary):
            defer { if temporary { try? FileManager.default.removeItem(at: downloaded) } }
            guard let src = CGImageSourceCreateWithURL(downloaded as CFURL, nil), store(src, for: url) else { return .failed }
            return .saved
        case .rateLimited(let s): return .rateLimited(seconds: s)
        case .failed: return .failed
        }
    }

    enum Fetched { case file(URL, temporary: Bool), rateLimited(Int), failed }

    /// Downloads straight to a file. Large original JPEGs must not occupy memory merely because the browser needs a 900px thumbnail.
    static func fetch(_ url: URL) async -> Fetched {
        if url.isFileURL { return .file(url, temporary: false) }
        do {
            let (tmp, resp) = try await HTTP.download(for: URLRequest(url: url))
            guard let http = resp as? HTTPURLResponse else { try? FileManager.default.removeItem(at: tmp); return .failed }
            if http.statusCode == 429 {
                try? FileManager.default.removeItem(at: tmp)
                return .rateLimited(Int(http.value(forHTTPHeaderField: "Retry-After") ?? "") ?? 60)
            }
            guard (200..<300).contains(http.statusCode) else { try? FileManager.default.removeItem(at: tmp); return .failed }
            return .file(tmp, temporary: true)
        } catch let limited as HTTP.RateLimitedError {
            return .rateLimited(limited.retryAfter)
        } catch {
            return .failed
        }
    }

    static func downsample(_ src: CGImageSource, _ maxPixel: Int) -> NSImage? {
        guard let cg = CGImageSourceCreateThumbnailAtIndex(src, 0, [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceThumbnailMaxPixelSize: maxPixel,
            kCGImageSourceCreateThumbnailWithTransform: true,
        ] as CFDictionary) else { return nil }
        return NSImage(cgImage: cg, size: NSSize(width: cg.width, height: cg.height))
    }

    @discardableResult
    static func store(_ src: CGImageSource, for url: URL) -> Bool {
        guard let file = diskFile(url),
              let cg = CGImageSourceCreateThumbnailAtIndex(src, 0, [
                  kCGImageSourceCreateThumbnailFromImageAlways: true,
                  kCGImageSourceThumbnailMaxPixelSize: diskPixel,
                  kCGImageSourceCreateThumbnailWithTransform: true,
              ] as CFDictionary) else { return false }
        // Write beside the final name and move into place only after the JPEG is complete; interrupted downloads must not
        // leave a half-written file that looks like a valid cache entry forever.
        let tmp = file.deletingLastPathComponent().appendingPathComponent(".partial-\(UUID().uuidString).jpg")
        guard let out = CGImageDestinationCreateWithURL(tmp as CFURL, "public.jpeg" as CFString, 1, nil) else { return false }
        CGImageDestinationAddImage(out, cg, [kCGImageDestinationLossyCompressionQuality: 0.8] as CFDictionary)
        guard CGImageDestinationFinalize(out) else { try? FileManager.default.removeItem(at: tmp); return false }
        do {
            try? FileManager.default.removeItem(at: file)
            try FileManager.default.moveItem(at: tmp, to: file)
            return true
        } catch {
            try? FileManager.default.removeItem(at: tmp)
            return FileManager.default.fileExists(atPath: file.path)
        }
    }

    static let directory: URL? = {
        let d = CacheKind.thumbs.directory
        return (try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)) != nil ? d : nil
    }()

    /// Local files are read directly; only remote images are cached.
    static func diskFile(_ url: URL) -> URL? {
        guard !url.isFileURL, let d = directory else { return nil }
        let name = SHA256.hash(data: Data(url.absoluteString.utf8)).prefix(12).map { String(format: "%02x", $0) }.joined()
        return d.appendingPathComponent(name + ".jpg")
    }

    func clearMemory() { cache.removeAllObjects() }
}

import WallCore

struct Thumb: View {
    let url: URL?
    var maxPixel = 640
    var contentMode: ContentMode = .fill
    @StateObject private var image = Box<NSImage?>(nil)

    var body: some View {
        ZStack {
            if image.value == nil { Theme.hairline.opacity(0.5) }
            if let image = image.value {
                Image(nsImage: image).resizable().aspectRatio(contentMode: contentMode)
                    .transition(.opacity)
            }
        }
        .clipped()
        .task(id: url) {
            image.value = nil
            guard let url else { return }
            let img = await ThumbLoader.shared.image(url, maxPixel: maxPixel)
            withAnimation(.easeOut(duration: 0.25)) { image.value = img }
        }
    }
}
