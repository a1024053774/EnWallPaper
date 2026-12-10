import Foundation

public struct SourceOptions: Sendable {
    public var bingMarket: String = "zh-CN"
    public var bingMonth: String? = nil      // "2026-11": that month from the Bing archive; nil: Bing's own last 8 days
    public var localFolders: [URL] = [URL(fileURLWithPath: "/System/Library/Desktop Pictures")]
    public init() {}
}

public enum SourceError: LocalizedError {
    case badResponse(String)
    case empty(SourceID)
    public var errorDescription: String? {
        switch self {
        case .badResponse(let s): return s
        case .empty(let id): return "No pictures from \(id.rawValue)."
        }
    }
}

/// Loads the picture list for one source. Every network source is keyless.
public enum SourceCatalog {
    /// The merged masterpieces list and the QIDs genuinely introduced by user catalogues. Keeping both in one
    /// merge prevents a duplicate bundled work from being treated as user-added merely because a user file repeats it.
    public static func loadWithUserQIDs(_ id: SourceID, options: SourceOptions) async throws -> ([Artwork], Set<String>) {
        if id == .masterpieces { return try Masterpieces.loadWithUserQIDs() }
        return (try await load(id, options: options), [])
    }

    public static func load(_ id: SourceID, options: SourceOptions) async throws -> [Artwork] {
        let items: [Artwork]
        switch id {
        case .masterpieces: items = try Masterpieces.load()
        #if LOCAL_SOURCES
        case .privateArt, .privateAI: items = try await LocalSource.load(id)
        #endif
        case .met: items = try await Met.load()
        case .chicago: items = try await Chicago.load()
        case .cleveland: items = try await Cleveland.load()
        case .rijks: items = try await Rijks.load()
        case .natgeo: items = try await NatGeo.load()
        case .bing:
            if let m = options.bingMonth { items = try await Bing.archive(market: options.bingMarket, month: m) }
            else { items = try await Bing.load(market: options.bingMarket) }
        case .wikimedia: items = try await Wikimedia.load()
        case .local: items = Local.load(folders: options.localFolders)
        }
        if items.isEmpty { throw SourceError.empty(id) }
        return items.map { a in
            guard a.artistZh == nil, let zh = PainterNames.zh(a.artist) else { return a }
            var a = a; a.artistZh = zh; return a
        }
    }
}

/// Chinese names of the painters in the bundled catalogue, so a museum's Van Gogh also reads 梵高 and is found by
/// searching for it.
public enum PainterNames {
    private static let table: [String: String] = {
        guard let works = try? Masterpieces.load() else { return [:] }
        var t: [String: String] = [:]
        for w in works { if let a = w.artist, let z = w.artistZh { t[key(a)] = z } }
        return t
    }()

    static func key(_ name: String) -> String {
        name.folding(options: [.caseInsensitive, .diacriticInsensitive], locale: nil).trimmingCharacters(in: .whitespaces)
    }

    public static func zh(_ artist: String?) -> String? { artist.flatMap { table[key($0)] } }
}

// MARK: - HTTP

public enum HTTP {
    public struct RateLimitedError: LocalizedError {
        public var host: String
        public var retryAfter: Int
        public var errorDescription: String? {
            "\(host) rate-limited the request (HTTP 429) after repeated Retry-After waits"
        }
    }

    public static let session: URLSession = {
        let c = URLSessionConfiguration.default
        c.timeoutIntervalForRequest = 30
        c.httpAdditionalHeaders = ["User-Agent": "EnWallPaper/0.2 (personal macOS wallpaper app)"]
        c.urlCache = URLCache(memoryCapacity: 32 << 20, diskCapacity: 512 << 20)
        return URLSession(configuration: c)
    }()

    /// One central implementation for requests that can be rate-limited. HTTP 429 is retried after the server's
    /// Retry-After value (capped so a hostile or broken server cannot stall the app), then becomes an explanatory error.
    /// The public json/url signatures used by local sources are unchanged.
    public static func data(for req: URLRequest) async throws -> (Data, URLResponse) {
        var serverDelay = 1.0
        for attempt in 0...3 {
            let result = try await session.data(for: req)
            guard let http = result.1 as? HTTPURLResponse, http.statusCode == 429 else { return result }
            let raw = http.value(forHTTPHeaderField: "Retry-After").flatMap(Double.init) ?? 1
            serverDelay = max(raw, 0.2)
            let delay = min(serverDelay, 10)
            if attempt == 3 { break }
            try await Task.sleep(nanoseconds: UInt64(delay * 1_000_000_000))
        }
        let boundedDelay = min(max(serverDelay, 1), 3600)
        throw RateLimitedError(host: req.url?.host ?? "server", retryAfter: Int(boundedDelay.rounded(.up)))
    }

    /// Download-to-file variant of `data(for:)`, for large images and update archives that must not sit in memory.
    /// HTTP 429 receives the same bounded Retry-After handling; non-final responses are removed before retrying.
    public static func download(for req: URLRequest) async throws -> (URL, URLResponse) {
        var serverDelay = 1.0
        for attempt in 0...3 {
            let result = try await session.download(for: req)
            guard let http = result.1 as? HTTPURLResponse, http.statusCode == 429 else { return result }
            try? FileManager.default.removeItem(at: result.0)
            let raw = http.value(forHTTPHeaderField: "Retry-After").flatMap(Double.init) ?? 1
            serverDelay = max(raw, 0.2)
            let delay = min(serverDelay, 10)
            if attempt == 3 { break }
            try await Task.sleep(nanoseconds: UInt64(delay * 1_000_000_000))
        }
        let boundedDelay = min(max(serverDelay, 1), 3600)
        throw RateLimitedError(host: req.url?.host ?? "server", retryAfter: Int(boundedDelay.rounded(.up)))
    }

    public static func download(from url: URL) async throws -> (URL, URLResponse) {
        try await download(for: URLRequest(url: url))
    }

    public static func json(_ url: URL, accept: String = "application/json") async throws -> Any {
        var req = URLRequest(url: url)
        req.setValue(accept, forHTTPHeaderField: "Accept")
        let (data, resp) = try await data(for: req)
        guard let http = resp as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
            throw SourceError.badResponse("HTTP \((resp as? HTTPURLResponse)?.statusCode ?? -1) for \(url.host ?? "")")
        }
        return try JSONSerialization.jsonObject(with: data)
    }

    public static func url(_ s: String, _ query: [String: String] = [:]) -> URL {
        var c = URLComponents(string: s)!
        if !query.isEmpty {
            c.queryItems = (c.queryItems ?? []) + query.sorted { $0.key < $1.key }.map { URLQueryItem(name: $0.key, value: $0.value) }
        }
        return c.url!
    }
}

public typealias JSON = [String: Any]

extension Dictionary where Key == String, Value == Any {
    public func s(_ k: String) -> String? {
        guard let v = self[k] as? String else { return nil }
        let t = v.trimmingCharacters(in: .whitespacesAndNewlines)
        return t.isEmpty ? nil : t
    }
    public func o(_ k: String) -> JSON? { self[k] as? JSON }
    public func a(_ k: String) -> [JSON] { self[k] as? [JSON] ?? [] }
}

/// Strips HTML tags and entities from museum wall texts.
func plainText(_ html: String?) -> String? {
    guard var s = html, !s.isEmpty else { return nil }
    s = s.replacingOccurrences(of: "<[^>]+>", with: "", options: .regularExpression)
    for (k, v) in ["&amp;": "&", "&quot;": "\"", "&#39;": "'", "&nbsp;": " ", "&lt;": "<", "&gt;": ">", "&#8217;": "’"] {
        s = s.replacingOccurrences(of: k, with: v)
    }
    s = s.replacingOccurrences(of: "\\s+", with: " ", options: .regularExpression)
    let t = s.trimmingCharacters(in: .whitespacesAndNewlines)
    return t.isEmpty ? nil : t
}

/// Genre buckets for the human-art feed; the raw field mixes case and near-synonyms.
public enum Genre: String, CaseIterable, Sendable {
    case landscape, cityscape, seascape, genre, portrait, stillLife, interior, animal, story, other

    static func normalize(_ raw: String?) -> String {
        guard let g = raw?.lowercased() else { return Genre.other.rawValue }
        let rules: [(String, Genre)] = [
            ("urban", .cityscape), ("city", .cityscape), ("industrial", .cityscape),
            ("sea", .seascape), ("marine", .seascape), ("coast", .seascape),
            ("landscape", .landscape), ("genre", .genre), ("portrait", .portrait),
            ("still life", .stillLife), ("interior", .interior), ("animal", .animal),
            ("religio", .story), ("myth", .story), ("allegor", .story), ("history", .story),
            ("symbol", .story), ("fantasy", .story),
        ]
        return rules.first { g.contains($0.0) }?.1.rawValue ?? Genre.other.rawValue
    }
}

enum Movement {
    static func normalize(_ raw: String?) -> String? {
        guard let m = raw?.trimmingCharacters(in: .whitespaces), !m.isEmpty else { return nil }
        return m.lowercased().split(separator: " ").map { $0.prefix(1).uppercased() + $0.dropFirst() }.joined(separator: " ")
    }
}

// MARK: - The Met: European Paintings highlights (open-access search API)

enum Met {
    static func load() async throws -> [Artwork] {
        let search = try await HTTP.json(HTTP.url("https://collectionapi.metmuseum.org/public/collection/v1.1/search?departmentId=11&isHighlight=true&hasImages=true&limit=500")) as? JSON
        let ids = ((search?["objectIDs"] as? [Int]) ?? []).shuffled().prefix(24)
        return await concurrentMap(Array(ids), limit: 6) { id -> Artwork? in
            guard let o = try? await HTTP.json(HTTP.url("https://collectionapi.metmuseum.org/public/collection/v1/objects/\(id)")) as? JSON,
                  let img = o.s("primaryImage").flatMap(URL.init) else { return nil }
            return Artwork(
                id: "met:\(id)", source: .met, title: o.s("title") ?? "Untitled",
                artist: o.s("artistDisplayName"), date: o.s("objectDate"),
                summary: [o.s("medium"), o.s("dimensions")].compactMap { $0 }.joined(separator: " · ").nilIfEmpty,
                credit: "The Metropolitan Museum of Art, New York",
                imageURL: img, thumbURL: o.s("primaryImageSmall").flatMap(URL.init),
                pageURL: o.s("objectURL").flatMap(URL.init))
        }
    }
}

// MARK: - Art Institute of Chicago: public-domain highlighted paintings

enum Chicago {
    static func load() async throws -> [Artwork] {
        let url = HTTP.url("https://api.artic.edu/api/v1/artworks/search", [
            "query[bool][must][0][term][is_public_domain]": "true",
            "query[bool][must][1][term][is_boosted]": "true",
            "query[bool][must][2][term][artwork_type_id]": "1",
            "fields": "id,title,artist_title,artist_display,date_display,image_id,short_description,description,medium_display,style_title",
            "limit": "100",
        ])
        guard let root = try await HTTP.json(url) as? JSON else { throw SourceError.badResponse("Chicago") }
        let iiif = root.o("config")?.s("iiif_url") ?? "https://www.artic.edu/iiif/2"
        return root.a("data").compactMap { d in
            guard let imageID = d.s("image_id"), let id = d["id"] as? Int else { return nil }
            return Artwork(
                id: "aic:\(id)", source: .chicago, title: d.s("title") ?? "Untitled",
                artist: d.s("artist_title") ?? d.s("artist_display"), date: d.s("date_display"),
                summary: plainText(d.s("short_description")) ?? plainText(d.s("description")),
                credit: "Art Institute of Chicago",
                imageURL: URL(string: "\(iiif)/\(imageID)/full/3000,/0/default.jpg")!,
                thumbURL: URL(string: "\(iiif)/\(imageID)/full/600,/0/default.jpg"),
                pageURL: URL(string: "https://www.artic.edu/artworks/\(id)"),
                movement: d.s("style_title"))
        }
    }
}

// MARK: - Cleveland Museum of Art: CC0 highlighted paintings

enum Cleveland {
    static func load() async throws -> [Artwork] {
        let url = HTTP.url("https://openaccess-api.clevelandart.org/api/artworks/",
                           ["type": "Painting", "has_image": "1", "cc0": "1", "highlight": "1", "limit": "200"])
        guard let root = try await HTTP.json(url) as? JSON else { throw SourceError.badResponse("Cleveland") }
        return root.a("data").compactMap { d in
            let images = d.o("images")
            guard let id = d["id"] as? Int,
                  let img = (images?.o("print") ?? images?.o("web"))?.s("url").flatMap(URL.init) else { return nil }
            let creator = (d["creators"] as? [JSON])?.first?.s("description")
            return Artwork(
                id: "cma:\(id)", source: .cleveland, title: d.s("title") ?? "Untitled",
                artist: creator?.replacingOccurrences(of: #"\s*\(.*\)$"#, with: "", options: .regularExpression),
                date: d.s("creation_date"),
                summary: plainText(d.s("wall_description")) ?? plainText(d.s("description")),
                credit: "Cleveland Museum of Art",
                imageURL: img, thumbURL: images?.o("web")?.s("url").flatMap(URL.init),
                pageURL: d.s("url").flatMap(URL.init))
        }
    }
}

// MARK: - Rijksmuseum: Linked Art API (keyless); object → visual item → digital object → IIIF

enum Rijks {
    static let painters = [
        "Rembrandt van Rijn", "Johannes Vermeer", "Frans Hals", "Jan Havicksz. Steen",
        "Hendrick Avercamp", "Jacob Isaacksz. van Ruisdael", "Pieter de Hooch", "Aelbert Cuyp",
        "Willem Claesz. Heda", "Jan van Huysum", "Rachel Ruysch", "Vincent van Gogh",
        "Paulus Potter", "Meindert Hobbema", "Gerard ter Borch (II)", "Isaac Israëls",
    ]
    static let english = "http://vocab.getty.edu/aat/300388277"
    static let descriptionType = "http://vocab.getty.edu/aat/300435452"

    static func load() async throws -> [Artwork] {
        // A few painters per refresh keeps the request count low.
        let picks = painters.shuffled().prefix(4)
        var ids: [String] = []
        for p in picks {
            let url = HTTP.url("https://data.rijksmuseum.nl/search/collection", ["type": "painting", "imageAvailable": "true", "creator": p])
            if let page = try? await HTTP.json(url) as? JSON {
                ids += page.a("orderedItems").compactMap { $0.s("id") }.shuffled().prefix(6)
            }
        }
        return await concurrentMap(ids, limit: 6) { try? await resolve($0) }
    }

    static func ld(_ s: String) async throws -> JSON {
        guard let j = try await HTTP.json(URL(string: s)!, accept: "application/ld+json") as? JSON else { throw SourceError.badResponse("Rijks") }
        return j
    }

    static func isEnglish(_ j: JSON) -> Bool { j.a("language").contains { $0.s("id") == english } }

    static func resolve(_ objectID: String) async throws -> Artwork? {
        let o = try await ld(objectID)
        guard let visual = o.a("shows").first?.s("id") else { return nil }
        let v = try await ld(visual)
        guard let digital = v.a("digitally_shown_by").first?.s("id") else { return nil }
        let d = try await ld(digital)
        guard let full = d.a("access_point").first?.s("id") else { return nil }
        let base = full.replacingOccurrences(of: "/full/max/0/default.jpg", with: "")

        let names = o.a("identified_by").filter { $0.s("type") == "Name" }
        let title = (names.first(where: isEnglish) ?? names.first)?.s("content") ?? "Untitled"
        let texts = o.a("referred_to_by").filter { t in t.a("classified_as").contains { $0.s("id") == descriptionType } }
        let summaryJSON = texts.first(where: isEnglish) ?? texts.first
        let prod = o.o("produced_by")
        let artist = (prod?.a("referred_to_by").first(where: isEnglish) ?? prod?.a("referred_to_by").first)?.s("content")
        let dates = prod?.o("timespan")?.a("identified_by") ?? []
        let objectNumber = o.a("identified_by").first { $0.s("type") == "Identifier" }?.s("content")
        return Artwork(
            id: "rijks:\(objectID.split(separator: "/").last ?? "")", source: .rijks, title: title,
            artist: artist, date: (dates.first(where: isEnglish) ?? dates.first)?.s("content"),
            summary: summaryJSON?.s("content"), credit: "Rijksmuseum, Amsterdam",
            imageURL: URL(string: "\(base)/full/max/0/default.jpg")!,
            thumbURL: URL(string: "\(base)/full/600,/0/default.jpg"),
            pageURL: objectNumber.flatMap { URL(string: "https://www.rijksmuseum.nl/en/collection/\($0)") },
            language: summaryJSON.map { isEnglish($0) ? "en" : "nl" } ?? "en")
    }
}

// MARK: - Bing daily image, by market

enum Bing {
    static func load(market: String) async throws -> [Artwork] {
        let url = HTTP.url("https://www.bing.com/HPImageArchive.aspx", ["format": "js", "idx": "0", "n": "8", "mkt": market])
        guard let root = try await HTTP.json(url) as? JSON else { throw SourceError.badResponse("Bing") }
        let lang = BingMarket.all.first { $0.id == market }?.language ?? "en"
        return root.a("images").compactMap { i in
            guard let base = i.s("urlbase"), let day = i.s("startdate") else { return nil }
            // "Fishing Bastion, Budapest (© ZoltanGabor/Getty Images)" → description + credit
            let copyright = i.s("copyright") ?? ""
            var summary = copyright, credit: String? = nil
            if let r = copyright.range(of: #"\s*[\(（]©.*[\)）]\s*$"#, options: .regularExpression) {
                summary = String(copyright[..<r.lowerBound])
                credit = copyright[r].trimmingCharacters(in: CharacterSet(charactersIn: " ()（）"))
            }
            let title = i.s("title").flatMap { $0 == "Info" ? nil : $0 } ?? summary
            return Artwork(
                id: "bing:\(market):\(day)", source: .bing, title: title,
                date: "\(day.prefix(4))-\(day.dropFirst(4).prefix(2))-\(day.suffix(2))",
                summary: title == summary ? nil : summary, credit: credit,
                imageURL: URL(string: "https://www.bing.com\(base)_UHD.jpg")!,
                thumbURL: URL(string: "https://www.bing.com\(base)_800x480.jpg"),
                pageURL: i.s("copyrightlink").flatMap(URL.init),
                language: lang)
        }
    }
}

extension Bing {
    /// One month of past Bing images. Bing itself only serves the last 8 days; bing.npanuhin.me is an open-source
    /// archive (github.com/npanuhin/Bing-Wallpaper-Archive) that keeps every day's UHD image and text for 13 markets.
    static func archive(market: String, month: String) async throws -> [Artwork] {
        guard let m = BingMarket.all.first(where: { $0.id == market }) else { throw SourceError.badResponse("Bing") }
        let url = URL(string: "https://bing.npanuhin.me/\(m.archiveKey).\(month.replacingOccurrences(of: "-", with: ".")).min.json")!
        guard let rows = try await HTTP.json(url) as? [JSON] else { throw SourceError.badResponse("Bing archive") }
        return rows.reversed().compactMap { r in       // newest first, like Bing's own feed
            guard let day = r.s("date"), let image = r.s("url").flatMap(URL.init) else { return nil }
            let title = r.s("caption") ?? r.s("title") ?? day
            // Recent days keep Bing's own URL, whose small rendition makes a light thumbnail; older days only have the UHD file.
            let thumb = r.s("bing_url").map { $0.replacingOccurrences(of: "_UHD.jpg", with: "_800x480.jpg") }.flatMap(URL.init)
            return Artwork(id: "bing:\(market):\(day.replacingOccurrences(of: "-", with: ""))", source: .bing, title: title,
                           date: day, summary: r.s("description") ?? (r.s("title") == title ? nil : r.s("title")),
                           credit: r.s("copyright").map { $0.trimmingCharacters(in: CharacterSet(charactersIn: "© ")) },
                           imageURL: image, thumbURL: thumb ?? image, language: m.language)
        }
    }
}

// MARK: - Wikimedia Commons Picture of the Day, last 8 days

enum Wikimedia {
    static func load() async throws -> [Artwork] {
        let f = DateFormatter()
        f.dateFormat = "yyyy-MM-dd"; f.timeZone = .gmt
        let days = (0..<8).map { f.string(from: Date().addingTimeInterval(Double(-$0) * 86_400)) }
        let items = await concurrentMap(days, limit: 4) { day -> Artwork? in try? await one(day) }
        return items.sorted { ($0.date ?? "") > ($1.date ?? "") }
    }

    static func one(_ day: String) async throws -> Artwork? {
        let url = HTTP.url("https://commons.wikimedia.org/w/api.php", [
            "action": "query", "format": "json", "formatversion": "2",
            "generator": "images", "titles": "Template:Potd/\(day)",
            "prop": "imageinfo", "iiprop": "url|size|extmetadata", "iiurlwidth": "3840",
            "iiextmetadatafilter": "Artist|LicenseShortName|ImageDescription|ObjectName",
        ])
        guard let root = try await HTTP.json(url) as? JSON,
              let page = root.o("query")?.a("pages").first,
              let info = page.a("imageinfo").first,
              let img = (info.s("thumburl") ?? info.s("url")).flatMap(URL.init) else { return nil }
        let meta = info.o("extmetadata")
        func m(_ k: String) -> String? { plainText(meta?.o(k)?.s("value")) }
        let fileTitle = (page.s("title") ?? "").replacingOccurrences(of: "File:", with: "")
            .replacingOccurrences(of: #"\.[A-Za-z]{3,4}$"#, with: "", options: .regularExpression)
        return Artwork(
            id: "potd:\(day)", source: .wikimedia, title: m("ObjectName") ?? fileTitle,
            artist: m("Artist"), date: day, summary: m("ImageDescription"),
            credit: ["Wikimedia Commons", m("LicenseShortName")].compactMap { $0 }.joined(separator: " · "),
            imageURL: img,
            thumbURL: info.s("thumburl").map { URL(string: $0.replacingOccurrences(of: "3840px-", with: "800px-"))! },
            pageURL: info.s("descriptionurl").flatMap(URL.init))
    }
}

// MARK: - Local folders

enum Local {
    static let exts: Set<String> = ["jpg", "jpeg", "png", "heic", "tif", "tiff", "webp"]
    static func load(folders: [URL]) -> [Artwork] {
        var out: [Artwork] = []
        let notes = LocalNotes.all()
        for folder in folders {
            guard let e = FileManager.default.enumerator(at: folder, includingPropertiesForKeys: nil, options: [.skipsHiddenFiles]) else { continue }
            for case let url as URL in e where exts.contains(url.pathExtension.lowercased()) && !url.path.contains("/Solid Colors/") {
                var art = Artwork(id: "local:\(url.path)", source: .local,
                                  title: url.deletingPathExtension().lastPathComponent,
                                  credit: folder.lastPathComponent, imageURL: url, thumbURL: url, pageURL: url)
                notes[url.path]?.apply(to: &art)
                out.append(art)
                if out.count >= 2000 { return out }
            }
        }
        return out.sorted { $0.title < $1.title }
    }
}

/// What the owner wrote about a picture in a local folder: shown on the label and in the browser instead of the
/// file name. Kept by file path in Application Support (local-notes.json); the image file itself is not touched.
public struct LocalNote: Codable, Equatable, Sendable {
    public var title = "", artist = "", date = "", summary = "", credit = ""
    public init() {}

    public init(_ art: Artwork) {
        title = art.title; artist = art.artist ?? ""; date = art.date ?? ""; summary = art.summary ?? ""; credit = art.credit ?? ""
    }

    func apply(to art: inout Artwork) {
        func v(_ s: String) -> String? { let t = s.trimmingCharacters(in: .whitespacesAndNewlines); return t.isEmpty ? nil : t }
        if let t = v(title) { art.title = t }
        art.artist = v(artist); art.date = v(date); art.summary = v(summary)
        if let c = v(credit) { art.credit = c }
        // Chinese text is the label's Chinese, not something to translate.
        if [title, artist, summary].contains(where: { $0.unicodeScalars.contains { (0x4E00...0x9FFF).contains($0.value) } }) {
            art.language = "zh-Hans"; art.titleZh = art.title; art.artistZh = art.artist
        }
    }
}

public enum LocalNotes {
    static var file: URL {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("EnWallPaper/local-notes.json")
    }

    /// The saved note for a local picture, or one filled from what the browser shows now (file and folder name).
    public static func note(for art: Artwork) -> LocalNote { all()[art.imageURL.path] ?? LocalNote(art) }

    public static func all() -> [String: LocalNote] {
        (try? Data(contentsOf: file)).flatMap { try? JSONDecoder().decode([String: LocalNote].self, from: $0) } ?? [:]
    }

    /// Saves the note for one file; an empty note removes it. Reload the local source to see it.
    public static func save(_ note: LocalNote, for art: Artwork) throws {
        var notes = all()
        notes[art.imageURL.path] = note == LocalNote() ? nil : note
        try FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        let enc = JSONEncoder(); enc.outputFormatting = [.prettyPrinted, .sortedKeys]
        try enc.encode(notes).write(to: file, options: .atomic)
    }
}

// MARK: - National Geographic: Photo of the Day plus the monthly round-ups, sorted into kinds

/// No public API: each page embeds its data as `window['__natgeo__'] = {...}`. Photo entries are objects with
/// `ttl` (title), `dsc` (caption), `crdt` (photographer) and `crps` (crops; "raw" is the original).
public enum NatGeo {
    static let base = "https://www.nationalgeographic.com"

    static func state(_ path: String) async throws -> Any {
        let (data, resp) = try await HTTP.data(for: URLRequest(url: URL(string: base + path)!))
        guard (resp as? HTTPURLResponse)?.statusCode == 200, let html = String(data: data, encoding: .utf8),
              let start = html.range(of: "window['__natgeo__']="), let end = html.range(of: ";</script>", range: start.upperBound..<html.endIndex)
        else { throw SourceError.badResponse("National Geographic") }
        return try JSONSerialization.jsonObject(with: Data(html[start.upperBound..<end.lowerBound].utf8))
    }

    /// Every photo-like object in the page state, in page order.
    static func photos(in node: Any, into out: inout [JSON]) {
        if let o = node as? JSON {
            if o["crps"] != nil, o.s("crdt") != nil, let d = o.s("dsc"), d.count > 40, o.s("ttl") != nil { out.append(o); return }
            for v in o.values { photos(in: v, into: &out) }
        } else if let a = node as? [Any] {
            for v in a { photos(in: v, into: &out) }
        }
    }

    static func links(in html: Any) -> [String] {
        guard let data = try? JSONSerialization.data(withJSONObject: html, options: .withoutEscapingSlashes), let s = String(data: data, encoding: .utf8) else { return [] }
        let re = try! NSRegularExpression(pattern: #"/photography/article/photo-of-the-day-[a-z]+-20\d\d[a-z0-9-]*"#)
        var seen: [String] = []
        for m in re.matches(in: s, range: NSRange(s.startIndex..., in: s)) {
            let l = String(s[Range(m.range, in: s)!])
            if !seen.contains(l) { seen.append(l) }
        }
        return seen
    }

    /// The latest photos from the live site, then the past years collected on this Mac (NatGeoArchive).
    /// Either half alone is enough: offline, or if the site changes, the archive still loads.
    static func load() async throws -> [Artwork] {
        let latest: [Artwork]
        do { latest = try await loadLatest() } catch {
            let past = archive()
            if past.isEmpty { throw error }
            return past
        }
        let ids = Set(latest.map(\.id))
        return latest + archive().filter { !ids.contains($0.id) }
    }

    public struct Past: Codable, Sendable { public var title: String, caption: String, credit: String, image: String, page: String }

    static func archive() -> [Artwork] {
        NatGeoArchive.saved().compactMap { p in
            guard let url = URL(string: p.image) else { return nil }
            return Artwork(id: "natgeo:\(url.lastPathComponent)", source: .natgeo, title: p.title, artist: p.credit,
                           summary: p.caption, credit: "National Geographic", imageURL: url,
                           thumbURL: URL(string: p.image + "?w=600"), pageURL: URL(string: p.page),
                           genre: PhotoKind.classify(p.title + " " + p.caption))
        }
    }

    static func loadLatest() async throws -> [Artwork] {
        let front = try await state("/photo-of-the-day")
        var raw: [JSON] = []
        photos(in: front, into: &raw)
        // Follow the round-up articles: the front page links the latest, each round-up links earlier ones.
        var queue = links(in: front), done: Set<String> = []
        while let next = queue.first, done.count < 5 {
            queue.removeFirst()
            guard !done.contains(next) else { continue }
            done.insert(next)
            if let page = try? await state(next) {
                photos(in: page, into: &raw)
                queue += links(in: page).filter { !done.contains($0) }
            }
        }
        var seen = Set<String>()
        return raw.compactMap { o -> Artwork? in
            let crops = (o["crps"] as? [JSON]) ?? []
            guard let src = (crops.first { $0.s("nm") == "raw" }?.s("url") ?? o.s("src")), seen.insert(src).inserted,
                  let url = URL(string: src) else { return nil }
            let thumb = crops.first { $0.s("nm") == "3x2" }?.s("url") ?? src
            let summary = plainText(o.s("dsc"))
            return Artwork(id: "natgeo:\(url.lastPathComponent)", source: .natgeo, title: o.s("ttl") ?? "Photo of the Day", artist: o.s("crdt"),
                           summary: summary, credit: "National Geographic",
                           imageURL: url, thumbURL: URL(string: thumb + "?w=600"),
                           pageURL: URL(string: base + "/photo-of-the-day"),
                           genre: PhotoKind.classify([o.s("ttl"), summary, o.s("altText")].compactMap { $0 }.joined(separator: " ")))
        }
    }
}

/// Photo kinds for photography sources, by keywords in the title and caption.
public enum PhotoKind: String, CaseIterable, Sendable {
    case wildlife, ocean, landscape, sky, culture, places

    static let words: [PhotoKind: [String]] = [
        .wildlife: ["animal", "bird", "bear", "lion", "tiger", "elephant", "wolf", "fox", "deer", "monkey", "ape", "gorilla", "penguin",
                    "owl", "eagle", "insect", "butterfly", "bee", "frog", "snake", "crocodile", "cattle", "horse", "cow", "seal", "leopard",
                    "giraffe", "zebra", "flamingo", "meerkat", "toucan", "wildlife", "zoo", "species", "nest", "fungi", "flower"],
        .ocean: ["underwater", "ocean", "sea ", "reef", "coral", "diver", "whale", "dolphin", "shark", "jellyfish", "clownfish", "fish",
                 "coast", "wave", "beach", "tide", "marine", "bubbles"],
        .landscape: ["mountain", "desert", "forest", "glacier", "ice", "volcano", "lake", "river", "canyon", "waterfall", "snow",
                     "valley", "dune", "landscape", "island", "cave", "tree", "field", "countryside", "storm", "lightning"],
        .sky: ["night sky", "star", "milky way", "moon", "aurora", "northern lights", "eclipse", "astronom", "galaxy", "comet", "sunset", "sunrise"],
        .culture: ["festival", "dance", "tradition", "community", "children", "woman", "women", "girl", "boy", "family", "fisher", "farmer",
                   "ritual", "celebrat", "ceremony", "people", "portrait", "father", "mother", "royal", "worship", "pilgrim", "village"],
        .places: ["city", "temple", "church", "mosque", "building", "architecture", "ruins", "ancient", "market", "street", "bridge",
                  "tunnel", "mine", "castle", "palace", "atrium", "station"],
    ]

    /// One compiled pattern per subject: whole words with plurals; a few keys are stems ("celebrat", "astronom") and
    /// match as prefixes. Compiled once: the archive classifies thousands of captions on every load.
    static let patterns: [PhotoKind: NSRegularExpression] = Dictionary(uniqueKeysWithValues: allCases.map { k in
        let alts = words[k]!.map { key -> String in
            let w = NSRegularExpression.escapedPattern(for: key.trimmingCharacters(in: .whitespaces))
            return ["celebrat", "astronom"].contains(key) ? w + "\\w*" : w + "(?:s|es)?"
        }
        return (k, try! NSRegularExpression(pattern: "\\b(?:" + alts.joined(separator: "|") + ")\\b", options: [.caseInsensitive]))
    })

    public static func classify(_ text: String) -> String {
        let range = NSRange(text.startIndex..., in: text)
        // Score: how many different keywords of a subject the text uses.
        let scored = allCases.map { k -> (PhotoKind, Int) in
            let hits = patterns[k]!.matches(in: text, range: range).compactMap { Range($0.range, in: text).map { text[$0].lowercased() } }
            return (k, Set(hits).count)
        }
        let best = scored.max { $0.1 < $1.1 }!
        return best.1 == 0 ? "other" : best.0.rawValue
    }
}

// MARK: - Masterpieces: famous works of ~120 painters, catalogued from Wikidata, images on Wikimedia Commons

/// Built offline by scripts/build-catalog.py (the live Wikidata query times out) and shipped in the app.
public enum Masterpieces {
    public struct File: Codable {
        public var built: String; public var works: [Work]
        public init(built: String, works: [Work]) { self.built = built; self.works = works }
    }
    public struct Work: Codable {
        public var id: String, title: String, titleZh: String?, artist: String?, artistZh: String?
        public var year: Int?, image: String, movement: String?, genre: String?, collection: String?
        public init(id: String, title: String, titleZh: String? = nil, artist: String? = nil, artistZh: String? = nil,
                    year: Int? = nil, image: String, movement: String? = nil, genre: String? = nil, collection: String? = nil) {
            self.id = id; self.title = title; self.titleZh = titleZh; self.artist = artist; self.artistZh = artistZh
            self.year = year; self.image = image; self.movement = movement; self.genre = genre; self.collection = collection
        }
    }

    static var catalogURL: URL? { Bundled.url("masterpieces") }
    /// Bundled and owner-local catalogues; user catalogues are merged separately so their true additions are known.
    static var nonUserCatalogURLs: [URL] {
        var urls = [catalogURL].compactMap { $0 }
        #if LOCAL_SOURCES
        urls += LocalSource.catalogs
        #endif
        return urls
    }
    /// The bundled catalogue, plus any the local build adds, plus the user's own. Kept for the owner's local-source integration.
    static var catalogURLs: [URL] { nonUserCatalogURLs + UserCatalog.files }

    /// Some works only have a Traditional Chinese label on Wikidata ("吃馬鈴薯的人"); show them in Simplified.
    static func simplified(_ s: String) -> String { s.applyingTransform(StringTransform("Hant-Hans"), reverse: false) ?? s }

    static func artworks(from works: [Work]) -> [Artwork] {
        var seen = Set<String>()
        return works.filter { seen.insert($0.id).inserted }.compactMap { w in
            guard !w.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return nil }
            let base = w.image.replacingOccurrences(of: "http://", with: "https://")
            guard let img = URL(string: base + "?width=3840") else { return nil }
            return Artwork(
                id: "wd:\(w.id)", source: .masterpieces, title: w.title, artist: w.artist,
                date: w.year.map(String.init), summary: nil, credit: w.collection,
                imageURL: img, thumbURL: URL(string: base + "?width=480"),
                pageURL: w.id.hasPrefix("File:")
                    ? URL(string: "https://commons.wikimedia.org/wiki/" + (w.id.addingPercentEncoding(withAllowedCharacters: .urlPathAllowed) ?? w.id))
                    : URL(string: "https://www.wikidata.org/wiki/\(w.id)"),
                genre: Genre.normalize(w.genre), movement: Movement.normalize(w.movement),
                titleZh: w.titleZh.map(simplified), artistZh: w.artistZh.map(simplified))
        }
    }

    /// One merge produces both the visible list and the QIDs that exist only because the user added them.
    /// A user file repeating a bundled or owner-local work neither shadows it nor marks it as user-added.
    public static func loadWithUserQIDs() throws -> ([Artwork], Set<String>) {
        guard let bundled = catalogURL else { throw SourceError.badResponse("Masterpieces catalogue missing") }
        var baseWorks: [Work] = []
        for url in nonUserCatalogURLs {
            if let file = try? JSONDecoder().decode(File.self, from: Data(contentsOf: url)) { baseWorks += file.works }
        }
        if baseWorks.isEmpty { baseWorks = try JSONDecoder().decode(File.self, from: Data(contentsOf: bundled)).works }
        let baseIDs = Set(baseWorks.map(\.id))
        var userQIDs = Set<String>()
        var userWorks: [Work] = []
        for url in UserCatalog.files {
            guard let file = try? JSONDecoder().decode(File.self, from: Data(contentsOf: url)) else { continue }
            for w in file.works where !w.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                if !baseIDs.contains(w.id) { userQIDs.insert(w.id); userWorks.append(w) }
            }
        }
        return (artworks(from: baseWorks + userWorks), userQIDs)
    }

    static func load() throws -> [Artwork] { try loadWithUserQIDs().0 }
}

// MARK: - User catalogues

public enum UserCatalogError: LocalizedError {
    case unreadable(URL)
    case emptyTitle(String)
    case lockFailed

    public var errorDescription: String? {
        switch self {
        case .unreadable(let url): return "catalogue file is unreadable or malformed: \(url.lastPathComponent)"
        case .emptyTitle(let id): return "catalogue entry \(id) has an empty title"
        case .lockFailed: return "could not lock the user catalogue"
        }
    }
}

/// Works the user (or their AI assistant, through `wallart`) adds without recompiling the app:
/// JSON files in the same format as masterpieces.json inside ~/Library/Application Support/EnWallPaper/catalogs/.
public enum UserCatalog {
    public static var directory: URL {
        // Tests and packaged CLI acceptance runs must not touch the real user's catalogue. FileManager does not
        // honour HOME, so the override names the catalogue directory directly.
        if let override = ProcessInfo.processInfo.environment["ENWALLPAPER_CATALOG_DIR"], !override.isEmpty {
            return URL(fileURLWithPath: override, isDirectory: true)
        }
        return FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("EnWallPaper/catalogs", isDirectory: true)
    }
    /// The file `wallart` manages; users can also drop their own *.json files beside it.
    public static var managedFile: URL { directory.appendingPathComponent("user-added.json") }
    static var lockFile: URL { directory.appendingPathComponent(".lock") }

    public static var files: [URL] {
        ((try? FileManager.default.contentsOfDirectory(at: directory, includingPropertiesForKeys: nil)) ?? [])
            .filter { $0.pathExtension == "json" }.sorted { $0.lastPathComponent < $1.lastPathComponent }
    }

    static func decode(_ url: URL, strict: Bool = false) throws -> Masterpieces.File {
        do {
            let file = try JSONDecoder().decode(Masterpieces.File.self, from: Data(contentsOf: url))
            for w in file.works where w.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                throw UserCatalogError.emptyTitle(w.id)
            }
            return file
        } catch {
            if strict { throw error }
            throw UserCatalogError.unreadable(url)
        }
    }

    public static func works() -> [Masterpieces.Work] {
        files.compactMap { try? decode($0) }.flatMap { $0.works }
    }
    /// IDs present in user catalogue files, including entries duplicating bundled/local catalogues. The UI uses
    /// Masterpieces.loadWithUserQIDs(); this raw set remains for wallart's cheap preflight.
    public static func qids() -> Set<String> { Set(works().map { $0.id }) }

    /// Every work id any readable catalogue already has (bundled, local, user), for duplicate detection.
    static func knownIDs() -> Set<String> {
        Set(Masterpieces.catalogURLs
            .compactMap { try? JSONDecoder().decode(Masterpieces.File.self, from: Data(contentsOf: $0)) }
            .flatMap { $0.works }.map { $0.id })
    }

    /// Serialize the read-modify-write across wallart processes and the app. The lock file itself lives in the
    /// catalogue directory, so a missing directory is created before locking and a read-only directory fails loudly.
    private static func locked<T>(_ body: () throws -> T) throws -> T {
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        let fd = open(lockFile.path, O_RDWR | O_CREAT, 0o666)
        guard fd >= 0 else { throw NSError(domain: NSPOSIXErrorDomain, code: Int(errno)) }
        guard flock(fd, LOCK_EX) == 0 else { close(fd); throw UserCatalogError.lockFailed }
        defer { flock(fd, LOCK_UN); close(fd) }
        return try body()
    }

    /// Append works to the managed file, skipping ids already catalogued and duplicate ids in the same batch.
    @discardableResult
    public static func add(_ newWorks: [Masterpieces.Work], built: String) throws -> (added: Int, duplicates: [String]) {
        for w in newWorks where w.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            throw UserCatalogError.emptyTitle(w.id)
        }
        return try locked {
            let known = knownIDs()
            var batch = Set<String>()
            var fresh: [Masterpieces.Work] = []
            var dups: [String] = []
            for w in newWorks {
                if known.contains(w.id) || !batch.insert(w.id).inserted { dups.append(w.id) }
                else { fresh.append(w) }
            }
            if !fresh.isEmpty {
                var file: Masterpieces.File
                if FileManager.default.fileExists(atPath: managedFile.path) {
                    file = try decode(managedFile, strict: true)   // never overwrite a malformed user file
                } else {
                    file = Masterpieces.File(built: built, works: [])
                }
                file.built = built
                file.works += fresh
                // Preserve unknown root/work fields in imported catalogues (ranking, painter lifespans, future metadata).
                var object: [String: Any]
                if FileManager.default.fileExists(atPath: managedFile.path) {
                    object = try JSONSerialization.jsonObject(with: Data(contentsOf: managedFile)) as? [String: Any]
                        ?? ["built": built, "works": []]
                } else {
                    object = ["built": built, "works": []]
                }
                object["built"] = built
                var rawWorks = object["works"] as? [[String: Any]] ?? []
                let enc = JSONEncoder()
                enc.outputFormatting = [.sortedKeys]
                for work in fresh {
                    let raw = try JSONSerialization.jsonObject(with: enc.encode(work)) as? [String: Any]
                    if let raw { rawWorks.append(raw) }
                }
                object["works"] = rawWorks
                let out = try JSONSerialization.data(withJSONObject: object, options: [.prettyPrinted, .sortedKeys])
                try out.write(to: managedFile, options: .atomic)
            }
            return (fresh.count, dups)
        }
    }

    /// Remove works from user catalogues (rewriting their files; empty files are deleted). Throws on decode/write errors.
    @discardableResult
    public static func remove(_ qids: Set<String>) throws -> Int {
        try locked {
            var removed = 0
            for f in files {
                _ = try decode(f, strict: true)   // validates shape and non-empty titles first
                var object = try JSONSerialization.jsonObject(with: Data(contentsOf: f)) as? [String: Any] ?? [:]
                var rawWorks = object["works"] as? [[String: Any]] ?? []
                let before = rawWorks.count
                rawWorks.removeAll { ($0["id"] as? String).map(qids.contains) ?? false }
                guard rawWorks.count != before else { continue }
                if rawWorks.isEmpty { try FileManager.default.removeItem(at: f) }
                else {
                    object["works"] = rawWorks
                    let out = try JSONSerialization.data(withJSONObject: object, options: [.prettyPrinted, .sortedKeys])
                    try out.write(to: f, options: .atomic)
                }
                removed += before - rawWorks.count
            }
            return removed
        }
    }
}

// MARK: - helpers

extension String {
    var nilIfEmpty: String? { isEmpty ? nil : self }
}

/// Runs `transform` over `items` with at most `limit` in flight, keeping input order and dropping nils.
func concurrentMap<T: Sendable, R: Sendable>(_ items: [T], limit: Int, _ transform: @escaping @Sendable (T) async -> R?) async -> [R] {
    await withTaskGroup(of: (Int, R?).self) { group in
        var results = [R?](repeating: nil, count: items.count)
        var next = 0
        func add() {
            guard next < items.count else { return }
            let i = next, item = items[i]
            next += 1
            group.addTask { (i, await transform(item)) }
        }
        for _ in 0..<min(limit, items.count) { add() }
        while let (i, r) = await group.next() {
            results[i] = r
            add()
        }
        return results.compactMap { $0 }
    }
}

// MARK: - Bundled data

enum Bundled {
    /// A JSON file built by scripts/: the app bundle's copy, or the source tree's when run from `swift run` / wallcheck.
    /// Helpers live in Contents/Helpers, where Bundle.main does not point at Contents/Resources; walk from the
    /// executable instead. The source-tree fallback is discovered relative to the working directory/executable so
    /// release binaries do not embed the build machine's absolute path.
    static func url(_ name: String) -> URL? {
        if let u = Bundle.main.url(forResource: name, withExtension: "json") { return u }
        if let exe = Bundle.main.executableURL {
            let bundled = exe.deletingLastPathComponent().deletingLastPathComponent()
                .appendingPathComponent("Resources/\(name).json")
            if FileManager.default.fileExists(atPath: bundled.path) { return bundled }
        }
        let relative = "Sources/WallCore/Resources/\(name).json"
        var starts = [URL(fileURLWithPath: FileManager.default.currentDirectoryPath, isDirectory: true)]
        if let exe = Bundle.main.executableURL { starts.append(exe.deletingLastPathComponent()) }
        for start in starts {
            var dir = start
            for _ in 0..<8 {
                let candidate = dir.appendingPathComponent(relative)
                if FileManager.default.fileExists(atPath: candidate.path) { return candidate }
                dir.deleteLastPathComponent()
            }
        }
        return nil
    }
}

// MARK: - Offline pack

public enum OfflineCatalog {
    /// The masterpiece catalogue bundled with the app and the past National Geographic photos collected so far.
    /// Their thumbnails make the offline pack.
    public static func artworks() -> [Artwork] {
        ((try? Masterpieces.load()) ?? []) + NatGeo.archive()
    }
}

// MARK: - List cache

/// The last list fetched for each source, on disk, so that opening a source shows it at once while the network
/// refreshes it. Bundled and local sources are not cached: they already load in milliseconds.
public enum ListCache {
    static let directory = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0]
        .appendingPathComponent("EnWallPaper/lists", isDirectory: true)

    public static func key(_ id: SourceID, _ o: SourceOptions) -> String? {
        switch id {
        case .masterpieces, .local: return nil
        case .bing: return "bing-\(o.bingMarket)-\(o.bingMonth ?? "latest")"
        default: return id.rawValue
        }
    }

    public static func load(_ key: String?) -> [Artwork]? {
        guard let key, let data = try? Data(contentsOf: directory.appendingPathComponent(key + ".json")) else { return nil }
        return try? JSONDecoder().decode([Artwork].self, from: data)
    }

    public static func save(_ list: [Artwork], _ key: String?) {
        guard let key, let data = try? JSONEncoder().encode(list) else { return }
        try? FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        try? data.write(to: directory.appendingPathComponent(key + ".json"), options: .atomic)
    }
}
