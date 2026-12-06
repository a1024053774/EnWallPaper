import Foundation

/// One picture that can become a wallpaper, from any source.
public struct Artwork: Codable, Hashable, Identifiable, Sendable {
    public var id: String              // "<source>:<native id>", stable across launches
    public var source: SourceID
    public var title: String
    public var artist: String?
    public var date: String?           // creation date as the source writes it ("c. 1735")
    public var summary: String?        // longer description / wall text
    public var credit: String?         // museum, copyright line or licence
    public var imageURL: URL           // wallpaper-resolution image (or file URL for local)
    public var thumbURL: URL?
    public var pageURL: URL?           // where "Open Source" goes
    public var language: String        // BCP-47 language of title/summary, e.g. "en", "zh-Hans"
    public var genre: String?          // normalized subject category
    public var movement: String?
    public var titleZh: String?        // official Chinese title when the source has one (Wikidata)
    public var artistZh: String?

    public init(id: String, source: SourceID, title: String, artist: String? = nil, date: String? = nil,
                summary: String? = nil, credit: String? = nil, imageURL: URL, thumbURL: URL? = nil,
                pageURL: URL? = nil, language: String = "en", genre: String? = nil, movement: String? = nil,
                titleZh: String? = nil, artistZh: String? = nil) {
        self.id = id; self.source = source; self.title = title; self.artist = artist; self.date = date
        self.summary = summary; self.credit = credit; self.imageURL = imageURL; self.thumbURL = thumbURL
        self.pageURL = pageURL; self.language = language; self.genre = genre; self.movement = movement
        self.titleZh = titleZh; self.artistZh = artistZh
    }
}

public enum SourceGroup: String, CaseIterable, Sendable {
    case art, photo, local
}

public enum SourceID: String, Codable, CaseIterable, Identifiable, Sendable {
    case masterpieces, met, chicago, cleveland, rijks
    #if LOCAL_SOURCES
    case privateArt, privateAI   // defined in the git-ignored Sources/WallCore/Local/; see README "本机私有来源"
    #endif
    case natgeo, bing, wikimedia
    case local

    public var id: String { rawValue }

    public var group: SourceGroup {
        switch self {
        case .masterpieces, .met, .chicago, .cleveland, .rijks: return .art
        case .natgeo, .bing, .wikimedia: return .photo
        case .local: return .local
        #if LOCAL_SOURCES
        case .privateArt, .privateAI: return .art
        #endif
        }
    }

    /// Sources that publish one picture per day; their list is "recent days", newest first.
    public var isDaily: Bool {
        #if LOCAL_SOURCES
        if self == .privateArt { return true }
        #endif
        return self == .bing || self == .wikimedia || self == .natgeo
    }
}

/// Bing markets that publish their own daily image. Others fall back to the "Rest of World" feed.
public struct BingMarket: Identifiable, Hashable, Sendable {
    public let id: String       // mkt code
    public let zh: String
    public let en: String

    public static let all: [BingMarket] = [
        .init(id: "zh-CN", zh: "中国", en: "China"),
        .init(id: "en-US", zh: "美国", en: "United States"),
        .init(id: "en-GB", zh: "英国", en: "United Kingdom"),
        .init(id: "en-CA", zh: "加拿大（英）", en: "Canada (English)"),
        .init(id: "fr-CA", zh: "加拿大（法）", en: "Canada (French)"),
        .init(id: "en-IN", zh: "印度", en: "India"),
        .init(id: "ja-JP", zh: "日本", en: "Japan"),
        .init(id: "de-DE", zh: "德国", en: "Germany"),
        .init(id: "fr-FR", zh: "法国", en: "France"),
        .init(id: "es-ES", zh: "西班牙", en: "Spain"),
        .init(id: "it-IT", zh: "意大利", en: "Italy"),
        .init(id: "pt-BR", zh: "巴西", en: "Brazil"),
    ]

    /// File key in the Bing archive ("zh-CN" → "CN-zh").
    public var archiveKey: String { let p = id.split(separator: "-"); return "\(p[1])-\(p[0])" }
    /// First archived month: the archive has the US since 2010, the other markets since April 2024 (checked 2026-12-06).
    public var archiveStart: (year: Int, month: Int) { id == "en-US" ? (2010, 1) : (2024, 4) }
    /// Archived months, newest first, as "2026-11".
    public var archiveMonths: [String] {
        let c = Calendar.current.dateComponents([.year, .month], from: Date())
        var (y, m) = (c.year!, c.month!), out: [String] = []
        while (y, m) >= archiveStart { out.append(String(format: "%04d-%02d", y, m)); (y, m) = m == 1 ? (y - 1, 12) : (y, m - 1) }
        return out
    }

    /// Language of the title/copyright text Bing returns for this market.
    public var language: String {
        switch id {
        case "zh-CN": return "zh-Hans"
        case "en-ROW": return "en"
        default: return String(id.prefix(2))
        }
    }
}

/// Where the wall label sits on the desktop.
public enum CaptionPosition: String, Codable, CaseIterable, Identifiable, Sendable {
    case off, topLeft, topRight, bottomLeft, bottomRight, bottomCenter
    public var id: String { rawValue }
}

/// How the picture fills the screen.
public enum FitMode: String, Codable, CaseIterable, Identifiable, Sendable {
    case fill     // cover the screen, crop edges
    case matte    // show the whole picture on a gallery wall, like a framed print
    public var id: String { rawValue }
}

/// Language the wall label is shown in. `original` keeps the source text untouched.
public enum CaptionLanguage: String, Codable, CaseIterable, Identifiable, Sendable {
    case original, zhHans = "zh-Hans", en, ja, fr, de
    public var id: String { rawValue }
}
