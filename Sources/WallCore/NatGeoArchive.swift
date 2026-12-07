import Foundation

/// Past National Geographic Photos of the Day, collected on this Mac.
///
/// National Geographic has no API, and the photos and captions are theirs, so the app ships no list. It reads the
/// archive the way a visitor's browser would: the sitemap lists ~5,000 classic Photo of the Day pages, and each page
/// embeds a strip of ~30 neighbouring days' photos with title, caption and photographer. A run reads a few dozen pages,
/// one a second with the app's own User-Agent, and saves after every page, so the archive grows over a few sessions
/// and survives quitting. Kept in Application Support rather than Caches, so clearing caches does not throw the work away.
public actor NatGeoArchive {
    public static let shared = NatGeoArchive()
    static let maxPages = 400, maxPhotos = 4000

    struct State: Codable {
        var pages: [String] = []      // archive pages from the sitemap, shuffled so a run samples every year
        var next = 0                  // pages[..<next] have been read
        var photos: [NatGeo.Past] = []
    }

    static var file: URL {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("EnWallPaper/natgeo-archive.json")
    }

    /// What has been collected so far. Read without the actor, so loading the list never waits for a running collection.
    public nonisolated static func saved() -> [NatGeo.Past] { load()?.photos ?? [] }

    /// Pages read and photos found, for the settings and wallcheck.
    public nonisolated static func progress() -> (pages: Int, of: Int, photos: Int) {
        let s = load() ?? State()
        return (s.next, min(s.pages.count, maxPages), s.photos.count)
    }

    nonisolated static func load() -> State? {
        guard let data = try? Data(contentsOf: file) else { return nil }
        return try? JSONDecoder().decode(State.self, from: data)
    }

    nonisolated static func save(_ s: State) {
        try? FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        if let data = try? JSONEncoder().encode(s) { try? data.write(to: file, options: .atomic) }
    }

    private var running = false

    /// Reads up to `pages` more archive pages and returns how many new photos they held: 0 when the archive is complete,
    /// a run is already going, or the network is down (the page is then retried next time, not skipped).
    public func grow(pages: Int, pause: Duration = .seconds(1)) async -> Int {
        guard !running else { return 0 }
        running = true
        defer { running = false }
        var st = Self.load() ?? State()
        if st.pages.isEmpty {
            guard let list = try? await Self.sitemapPages(), !list.isEmpty else { return 0 }
            st.pages = list.shuffled()
            Self.save(st)
        }
        var known = Set(st.photos.map(\.image)), added = 0, read = 0
        while read < pages, st.next < min(st.pages.count, Self.maxPages), st.photos.count < Self.maxPhotos, !Task.isCancelled {
            let found: [NatGeo.Past]
            do { found = try await Self.photos(onPage: st.pages[st.next]) } catch { break }
            st.next += 1; read += 1
            for p in found where known.insert(p.image).inserted { st.photos.append(p); added += 1 }
            Self.save(st)
            try? await Task.sleep(for: pause)
        }
        return added
    }

    /// The page's HTML; nil for a page that is gone. Throws when the network or the server is the problem, so the
    /// caller stops instead of marking pages as read.
    static func get(_ s: String) async throws -> String? {
        let (data, resp) = try await HTTP.data(for: URLRequest(url: URL(string: s)!))
        let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
        if code == 429 || code >= 500 { throw URLError(.resourceUnavailable) }
        return code == 200 ? String(decoding: data, as: UTF8.self) : nil
    }

    static func sitemapPages() async throws -> [String] {
        guard let index = try await get(NatGeo.base + "/sitemaps/sitemap.xml") else { return [] }
        var pages = Set<String>()
        for sitemap in matches(#"<loc>([^<]+)</loc>"#, in: index) {
            guard let xml = try await get(sitemap) else { continue }
            pages.formUnion(matches(#"<loc>(https://www\.nationalgeographic\.com/photo-of-the-day/photo/[^<]+)</loc>"#, in: xml))
            try? await Task.sleep(for: .milliseconds(500))
        }
        return pages.sorted()
    }

    /// The strip of photos under page.content.mediaspotlight; other images on the page are menus and ads.
    static func photos(onPage url: String) async throws -> [NatGeo.Past] {
        guard let html = try await get(url),
              let a = html.range(of: "window['__natgeo__']="), let b = html.range(of: ";</script>", range: a.upperBound..<html.endIndex),
              let state = try? JSONSerialization.jsonObject(with: Data(html[a.upperBound..<b.lowerBound].utf8)) as? JSON,
              let spot = ((state["page"] as? JSON)?["content"] as? JSON)?["mediaspotlight"] else { return [] }
        var raw: [JSON] = []
        collect(spot, into: &raw)
        return raw.compactMap { o in
            guard let src = o.s("src")?.components(separatedBy: "?").first, let title = o.s("ttl"), let caption = o.s("dsc"), let credit = o.s("crdt")
            else { return nil }
            return NatGeo.Past(title: title.trimmingCharacters(in: .whitespaces), caption: clean(caption),
                               credit: credit.replacingOccurrences(of: #"^Photograph by\s+"#, with: "", options: .regularExpression),
                               image: src, page: url)
        }
    }

    static func collect(_ node: Any, into out: inout [JSON]) {
        if let o = node as? JSON {
            if o.s("src") != nil, o.s("crdt") != nil, o.s("ttl") != nil, (o.s("dsc")?.count ?? 0) > 30 { out.append(o) }
            for v in o.values { collect(v, into: &out) }
        } else if let a = node as? [Any] {
            for v in a { collect(v, into: &out) }
        }
    }

    /// Drops the "submitted to Your Shot" footnote some captions end with.
    static func clean(_ caption: String) -> String {
        (plainText(caption) ?? caption)
            .replacingOccurrences(of: #"\s*\((This|The) photo( and caption)? (was|were) submitted to (My|Your) Shot\.?\)\s*$"#, with: "", options: .regularExpression)
            .trimmingCharacters(in: .whitespaces)
    }

    static func matches(_ pattern: String, in s: String) -> [String] {
        let re = try! NSRegularExpression(pattern: pattern)
        return re.matches(in: s, range: NSRange(s.startIndex..., in: s)).compactMap { Range($0.range(at: 1), in: s).map { String(s[$0]) } }
    }
}
