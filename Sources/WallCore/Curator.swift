import Foundation

/// Picks the wall and light a curator would choose for a work: by painter first, then movement, then era, then source.
/// Example: Van Gogh's night pictures hang on the midnight-blue wall under a spot; Rembrandt goes to the salon under a
/// brass picture lamp; Hokusai to washi paper; Mondrian to the white cube.
public enum Curator {
    public struct Pick: Sendable, Equatable {
        public var style: GalleryStyle
        public var lighting: Lighting
        /// What the choice was based on: the painter, movement, century or source, for display.
        public var basis: String
    }

    static let painters: [([String], GalleryStyle, Lighting)] = [
        (["gogh"], .midnight, .spot),
        (["klimt", "mucha", "whistler", "munch", "redon", "moreau", "böcklin", "bocklin", "kuindzhi", "aivazovsky"], .midnight, .spot),
        (["monet", "renoir", "pissarro", "sisley", "morisot", "cassatt", "caillebotte", "sorolla", "zorn"], .floater, .wash),
        (["degas", "manet", "sargent", "chase", "larsson", "hammershøi", "hammershoi"], .floater, .wash),
        (["hokusai", "hiroshige", "utamaro", "kuniyoshi", "hasui", "jakuchu", "kōrin", "korin", "yoshida"], .washi, .wash),
        (["qi baishi", "xu beihong", "zhang daqian", "齐白石", "徐悲鸿", "张大千"], .washi, .wash),
        (["rembrandt", "vermeer", "caravaggio", "velázquez", "velazquez", "rubens", "hals", "titian", "raphael",
          "leonardo", "botticelli", "dürer", "durer", "cranach", "holbein", "van eyck", "bruegel", "bosch", "el greco",
          "goya", "tintoretto", "veronese", "van dyck", "gentileschi", "poussin", "giotto", "angelico", "piero"], .salon, .pictureLight),
        (["turner", "constable", "friedrich", "lorrain", "corot", "church", "bierstadt", "cole", "shishkin", "levitan"], .salon, .spot),
        (["watteau", "boucher", "fragonard", "gainsborough", "reynolds", "vigée", "vigee", "canaletto", "tiepolo",
          "david", "ingres", "delacroix", "géricault", "gericault", "repin", "kramskoi"], .salon, .pictureLight),
        (["gauguin", "rousseau", "matisse", "derain", "chagall", "modigliani"], .slats, .pictureLight),
        (["cézanne", "cezanne", "seurat", "signac", "toulouse"], .floater, .wash),
        (["mondrian", "kandinsky", "malevich", "klee", "miró", "miro", "rothko", "af klint", "léger", "leger", "marc"], .whiteCube, .wash),
        (["picasso", "braque", "dalí", "dali", "magritte", "de chirico", "lempicka", "o'keeffe", "o’keeffe"], .whiteCube, .spot),
        (["hopper", "wood", "sheeler", "wyeth", "homer"], .brick, .spot),
        (["schiele", "rossetti", "millais", "waterhouse"], .darkroom, .spot),
    ]

    static let movements: [([String], GalleryStyle, Lighting)] = [
        (["ukiyo", "japan", "nihonga", "shin-hanga", "chinese", "ink"], .washi, .wash),
        (["renaissance", "baroque", "gothic", "mannerism", "golden age", "rococo", "caravagg", "flemish"], .salon, .pictureLight),
        (["romantic", "hudson", "academic", "neoclassic", "pre-raphael"], .salon, .spot),
        (["impression", "realism", "barbizon", "naturalism", "luminism"], .floater, .wash),
        (["post-impression", "pointill", "fauv", "nabis", "primitiv"], .slats, .pictureLight),
        (["symbolism", "art nouveau", "secession", "tonalism"], .midnight, .spot),
        (["abstract", "cubis", "de stijl", "suprematism", "bauhaus", "constructiv", "minimal", "geometric"], .whiteCube, .wash),
        (["expressionism", "surreal", "dada", "metaphysical"], .whiteCube, .spot),
        (["american scene", "regionalism", "precisionism", "pop", "street", "urban"], .brick, .spot),
        (["contemporary", "digital"], .concrete, .skylight),
    ]

    /// Artist and movement names repeat thousands of times in the catalogue, while each substring rule scan is the
    /// most expensive part of a recommendation. Cache the decision for each distinct string. The lock only protects
    /// tiny dictionary writes; rule scanning happens outside it, so concurrent callers cannot recursively wait here.
    private static let cacheLock = NSLock()
    private static var painterHits: [String: Pick] = [:]
    private static var painterMisses: Set<String> = []
    private static var movementHits: [String: Pick] = [:]
    private static var movementMisses: Set<String> = []

    private static func cached(_ key: String, hits: inout [String: Pick], misses: inout Set<String>) -> Pick?? {
        cacheLock.lock(); defer { cacheLock.unlock() }
        if let hit = hits[key] { return .some(hit) }
        if misses.contains(key) { return .some(nil) }
        return nil
    }
    private static func store(_ key: String, _ pick: Pick?, hits: inout [String: Pick], misses: inout Set<String>) {
        cacheLock.lock()
        if hits.count + misses.count > 10_000 { hits.removeAll(); misses.removeAll() }
        if let pick { hits[key] = pick } else { misses.insert(key) }
        cacheLock.unlock()
    }

    private static func painterPick(_ artist: String, basis: String) -> Pick? {
        if let cached = cached(artist, hits: &painterHits, misses: &painterMisses) { return cached }
        var found: Pick?
        for (keys, s, l) in painters where keys.contains(where: { artist.contains($0) }) {
            found = Pick(style: s, lighting: l, basis: basis); break
        }
        store(artist, found, hits: &painterHits, misses: &painterMisses)
        return found
    }

    private static func movementPick(_ movement: String, basis: String) -> Pick? {
        if let cached = cached(movement, hits: &movementHits, misses: &movementMisses) { return cached }
        var found: Pick?
        for (keys, s, l) in movements where keys.contains(where: { movement.contains($0) }) {
            found = Pick(style: s, lighting: l, basis: basis); break
        }
        store(movement, found, hits: &movementHits, misses: &movementMisses)
        return found
    }

    public static func recommend(_ a: Artwork) -> Pick {
        let artist = (a.artist ?? "").lowercased()
        if !artist.isEmpty, let pick = painterPick(artist, basis: a.artist!) { return pick }
        if let m = a.movement?.lowercased(), let pick = movementPick(m, basis: a.movement!) { return pick }
        switch a.source {
        case .bing, .wikimedia: return Pick(style: .darkroom, lighting: .spot, basis: "photo")
        #if LOCAL_SOURCES
        case .privateAI: return Pick(style: .concrete, lighting: .skylight, basis: "AI")
        #endif
        default: break
        }
        if let y = a.year {
            let basis = Era.label(y)
            switch y {
            case ..<1800: return Pick(style: .salon, lighting: .pictureLight, basis: basis)
            case ..<1870: return Pick(style: .salon, lighting: .spot, basis: basis)
            case ..<1910: return Pick(style: .floater, lighting: .wash, basis: basis)
            case ..<1960: return Pick(style: .whiteCube, lighting: .wash, basis: basis)
            default: return Pick(style: .concrete, lighting: .skylight, basis: basis)
            }
        }
        return Pick(style: .floater, lighting: .wash, basis: "default")
    }
}

/// Centuries for browsing; years come from free-text museum dates.
public enum Era {
    /// First year in a date string: "ca. 1528" → 1528, "1882–83" → 1882, "16th century" → 1550, "c. 1831" → 1831.
    public static func year(from text: String?) -> Int? {
        guard let t = text else { return nil }
        if let r = t.range(of: #"\d{4}"#, options: .regularExpression), let y = Int(t[r]), y > 1000, y < 2100 { return y }
        if let r = t.range(of: #"(\d{1,2})(st|nd|rd|th) century"#, options: [.regularExpression, .caseInsensitive]),
           let c = Int(t[r].prefix { $0.isNumber }) { return (c - 1) * 100 + 50 }
        if let r = t.range(of: #"(\d{1,2})\s*世纪"#, options: .regularExpression), let c = Int(t[r].prefix { $0.isNumber }) {
            return (c - 1) * 100 + 50
        }
        return nil
    }

    /// The century bucket a year belongs to, as its first year: 1889 → 1800. Everything before 1400 is one bucket.
    public static func bucket(_ y: Int) -> Int { y < 1400 ? 1300 : y / 100 * 100 }

    public static func label(_ y: Int) -> String { "\(bucket(y) / 100 + 1)th c." }
}

extension Artwork {
    public var year: Int? { Era.year(from: date) }
}
