import Foundation
import WallCore

// wallart — add works to EnWallPaper's masterpiece catalogue without recompiling the app.
// Uses Wikidata (wbsearchentities / wbgetentities) and Wikimedia Commons (imageinfo); both keyless.
// Networking and catalogue file I/O come from WallCore (HTTP, UserCatalog); nothing is re-implemented here.

/// Work types the catalogue accepts (same list as scripts/build-catalog.py).
let kinds: Set<String> = ["Q3305213", "Q11060274", "Q18218093", "Q93184", "Q28913685", "Q22669139", "Q134194",
                          "Q99516640", "Q16905550", "Q15727816", "Q18573970", "Q79218", "Q475476", "Q144496",
                          "Q18761202", "Q18887969"]
let maxPixels = 1_000_000_000   // larger scans cannot be thumbnailed by Commons at any width

/// Fail noisily. In --json mode stdout still receives valid machine-readable JSON; the prose goes to stderr.
func fatal(_ message: String) -> Never {
    if jsonMode {
        printJSON(["error": message])
    }
    FileHandle.standardError.write(Data((message + "\n").utf8))
    exit(1)
}

func validateQIDs(_ qids: [String]) {
    for q in qids where q.range(of: "^Q[1-9]\\d*$", options: .regularExpression) == nil {
        fatal("invalid Wikidata QID \"\(q)\" (expected Q followed by a nonzero number)")
    }
}

func uniquePreservingOrder(_ ids: [String]) -> [String] {
    var seen = Set<String>()
    return ids.filter { seen.insert($0).inserted }
}

func allowedImageFile(_ file: String) -> Bool {
    let ext = (file as NSString).pathExtension.lowercased()
    return ["jpg", "jpeg", "png", "tif", "tiff", "webp"].contains(ext)
}

func wikidata(_ query: [String: String]) async throws -> JSON {
    var q = query
    q["format"] = "json"
    guard let root = try await HTTP.json(HTTP.url("https://www.wikidata.org/w/api.php", q)) as? JSON else {
        throw SourceError.badResponse("wikidata")
    }
    if let err = root.o("error") {
        throw SourceError.badResponse("wikidata error: \(err.s("info") ?? err.s("code") ?? "unknown")")
    }
    return root
}

func commons(_ query: [String: String]) async throws -> JSON {
    var q = query
    q["format"] = "json"
    guard let root = try await HTTP.json(HTTP.url("https://commons.wikimedia.org/w/api.php", q)) as? JSON else {
        throw SourceError.badResponse("commons")
    }
    return root
}

/// Claims of one property (they live under the entity's "claims" object).
func claims(_ entity: JSON, _ property: String) -> [JSON] { entity.o("claims")?.a(property) ?? [] }

/// Entity ids referenced by a claim (P31 instance-of, P170 creator, P135 movement, P136 genre, P195 collection).
func claimIDs(_ entity: JSON, _ property: String) -> [String] {
    claims(entity, property).compactMap { $0.o("mainsnak")?.o("datavalue")?.o("value")?.s("id") }
}

/// The inception year from a P571 time like "+1888-00-00T00:00:00Z".
func inceptionYear(_ entity: JSON) -> Int? {
    guard let t = claims(entity, "P571").first?.o("mainsnak")?.o("datavalue")?.o("value")?.s("time") else { return nil }
    return Int(t.dropFirst().prefix(4))
}

/// The P18 image file name (spaces, not percent-encoding). Its datavalue is a plain string, unlike entity-id claims.
func imageFile(_ entity: JSON) -> String? { claims(entity, "P18").first?.o("mainsnak")?.o("datavalue")?["value"] as? String }

/// P373: the work's Commons category, also a plain string.
func commonsCategory(_ entity: JSON) -> String? { claims(entity, "P373").first?.o("mainsnak")?.o("datavalue")?["value"] as? String }

func labels(_ entity: JSON) -> (en: String?, zh: String?) {
    let l = entity.o("labels")
    // Wikidata moves some English labels to "mul" (Dürer has no en label at all); zh stays nil when absent.
    return (l?.o("en")?.s("value") ?? l?.o("mul")?.s("value"),
            l?.o("zh")?.s("value") ?? l?.o("zh-hans")?.s("value") ?? l?.o("zh-hant")?.s("value"))
}

/// Wikidata entities in API-sized batches of 50 (labels in English and Chinese). A response carrying
/// Wikidata's "error" object is a failure even when HTTP succeeded; partial entity data must not be trusted.
func entities(_ ids: [String]) async throws -> [String: JSON] {
    guard !ids.isEmpty else { return [:] }
    validateQIDs(ids)
    var out: [String: JSON] = [:]
    let unique = Array(Set(ids)).sorted()
    for start in stride(from: 0, to: unique.count, by: 50) {
        let batch = Array(unique[start..<min(start + 50, unique.count)])
        let root = try await wikidata(["action": "wbgetentities", "ids": batch.joined(separator: "|"),
                                       "props": "labels|claims", "languages": "en|zh|zh-hans|zh-hant|mul"])
        if let err = root.o("error") {
            throw SourceError.badResponse("wikidata error: \(err.s("info") ?? err.s("code") ?? "unknown")")
        }
        for (k, v) in root.o("entities") ?? [:] { if let j = v as? JSON { out[k] = j } }
    }
    return out
}

/// Pixel sizes of Commons files in batches of 50 per request. Keys are "File:…" titles.
func imageSizes(_ files: [String]) async throws -> [String: Int] {
    var out: [String: Int] = [:]
    for chunk in stride(from: 0, to: files.count, by: 50) {
        let titles = Array(files[chunk..<min(chunk + 50, files.count)]).map { "File:\($0)" }
        let root = try await commons(["action": "query", "prop": "imageinfo", "iiprop": "size",
                                      "titles": titles.joined(separator: "|")])
        for (_, page) in root.o("query")?.o("pages") ?? [:] {
            guard let page = page as? JSON, let title = page.s("title"),
                  let info = page.a("imageinfo").first, let w = info["width"] as? Int, let h = info["height"] as? Int else { continue }
            out[title] = w * h
        }
    }
    return out
}

/// For a work whose own image is an unscannable giant: the largest scalable file in its Commons category.
func smallerCopy(category: String) async throws -> String? {
    let root = try await commons(["action": "query", "generator": "categorymembers", "gcmtitle": "Category:\(category)",
                                  "gcmtype": "file", "gcmlimit": "500", "prop": "imageinfo", "iiprop": "size"])
    var best: (String, Int)? = nil
    for (_, page) in root.o("query")?.o("pages") ?? [:] {
        guard let page = page as? JSON, let title = page.s("title"),
              let info = page.a("imageinfo").first, let w = info["width"] as? Int, let h = info["height"] as? Int else { continue }
        let px = w * h
        let fileTitle = title.replacingOccurrences(of: "File:", with: "")
        if px > 0, px <= maxPixels, allowedImageFile(fileTitle), px > (best?.1 ?? 0) { best = (title, px) }
    }
    return best.map { $0.0.replacingOccurrences(of: "File:", with: "") }
}

/// Strip only Chinese Wikipedia-style disambiguation parentheses that repeat the painter or a generic art noun.
/// Real subtitles in parentheses stay part of the title. The same rule is in scripts/build-catalog.py.
func cleanChineseTitle(_ title: String?, artist: String?, artistZh: String?) -> String? {
    guard let title, let m = title.range(of: #"^(.*?)[\s　]*[（(]([^（）()]+)[）)]$"#, options: .regularExpression) else { return title }
    let full = String(title[m])
    guard let open = full.lastIndex(where: { $0 == "（" || $0 == "(" }), full.hasSuffix("）") || full.hasSuffix(")") else { return title }
    let innerStart = full.index(after: open)
    let inner = String(full[innerStart..<full.index(before: full.endIndex)]).trimmingCharacters(in: .whitespaces)
    let generic: Set<String> = ["绘画", "油画", "画作", "作品", "版画", "水彩画", "素描"]
    let principals = [artist, artistZh].compactMap { $0 }
    if generic.contains(inner) || principals.contains(inner) || principals.contains(where: { inner == $0 + "作品" }) {
        return String(full[..<open]).trimmingCharacters(in: .whitespaces)
    }
    return title
}

func specialFilePath(_ file: String) -> String {
    "https://commons.wikimedia.org/wiki/Special:FilePath/" + (file.addingPercentEncoding(withAllowedCharacters: .urlPathAllowed) ?? file)
}

struct Candidate {
    var qid: String, title: String?, titleZh: String?, artist: String?, year: Int?, file: String?, usableImage: Bool, isAcceptedKind: Bool
}

/// Resolve candidates: metadata + creator names + image sizes, in three batched requests.
func probe(_ qids: [String]) async throws -> [Candidate] {
    let ents = try await entities(qids)
    let painterIDs = qids.compactMap { ents[$0] }.flatMap { claimIDs($0, "P170") }
    let painters = try await entities(Array(Set(painterIDs)))
    let files = qids.compactMap { ents[$0] }.compactMap { imageFile($0) }
    let sizes = try await imageSizes(files)
    return qids.compactMap { qid in
        guard let e = ents[qid] else { return nil }
        let (en, zh) = labels(e)
        let painter = claimIDs(e, "P170").first.flatMap { painters[$0] }.flatMap { labels($0).en }
        let file = imageFile(e)
        let sizeUsable = file.flatMap { sizes["File:\($0)"] }.map { $0 > 0 && $0 <= maxPixels } ?? false
        let usable = sizeUsable && (file.map(allowedImageFile) ?? false)
        return Candidate(qid: qid, title: en ?? zh, titleZh: zh, artist: painter, year: inceptionYear(e),
                         file: file, usableImage: usable,
                         isAcceptedKind: !claimIDs(e, "P31").filter { kinds.contains($0) }.isEmpty)
    }
}

// MARK: - output

func printJSON(_ value: Any) {
    let data = try! JSONSerialization.data(withJSONObject: value, options: [.prettyPrinted, .sortedKeys])
    print(String(decoding: data, as: UTF8.self))
}

func workDict(_ w: Masterpieces.Work) -> [String: Any] {
    var d: [String: Any] = ["qid": w.id, "title": w.title]
    if let v = w.titleZh { d["titleZh"] = v }
    if let v = w.artist { d["artist"] = v }
    if let v = w.artistZh { d["artistZh"] = v }
    if let v = w.year { d["year"] = v }
    if let v = w.collection { d["collection"] = v }
    return d
}

// MARK: - subcommands

/// Search Wikidata by work or painter name (Chinese or English) and list painting-like candidates.
func search(_ query: String) async {
    let lang = query.range(of: "\\p{Han}", options: .regularExpression) != nil ? "zh" : "en"
    let root: JSON
    do {
        root = try await wikidata(["action": "wbsearchentities", "search": query, "language": lang,
                                   "uselang": lang, "type": "item", "limit": "8"])
    } catch { fatal("search failed: \(error.localizedDescription)") }
    let qids = root.a("search").compactMap { $0.s("id") }
    // A painter search first finds the person, not their works. Use Wikidata's statement index for creators
    // (`haswbstatement:P170=Q…`) so "Claude Monet" returns works by Monet rather than portraits of him.
    var probeIDs: [String] = []
    do {
        let direct = try await entities(qids)
        let painters = qids.filter { qid in direct[qid].map { claimIDs($0, "P31").contains("Q5") } ?? false }
        for painter in painters.prefix(2) {
            let reverse = try await wikidata(["action": "query", "list": "search",
                                              "srsearch": "haswbstatement:P170=\(painter)",
                                              "srlimit": "8"])
            probeIDs += reverse.o("query")?.a("search").compactMap { $0.s("title") } ?? []
        }
    } catch {
        fatal("metadata lookup failed: \(error.localizedDescription)")
    }
    probeIDs = uniquePreservingOrder(probeIDs + qids)
    let candidates: [Candidate]
    do { candidates = try await probe(probeIDs).filter { probe0 in probe0.title != nil } } catch {
        fatal("metadata lookup failed: \(error.localizedDescription)")
    }
    // Only works whose type the catalogue accepts; the rest (cities, people) are noise for this purpose.
    // probe() already fetched these entities once; filtering by P31 uses that same batch instead of a duplicate request.
    let paintable = candidates.filter { c in c.isAcceptedKind }
    if jsonMode {
        printJSON(["query": query, "candidates": paintable.map {
            ["qid": $0.qid, "title": $0.title ?? "", "titleZh": $0.titleZh ?? NSNull(),
             "artist": $0.artist ?? NSNull(), "year": $0.year ?? NSNull(), "usableImage": $0.usableImage] as [String: Any] }])
    } else {
        if paintable.isEmpty { print("no painting-like candidates for \"\(query)\""); return }
        for c in paintable {
            print("\(c.qid)  \(c.title ?? "?")\(c.titleZh.map { " / \($0)" } ?? "")  —  \(c.artist ?? "?"), \(c.year.map(String.init) ?? "?")"
                  + (c.usableImage ? "" : "  [no usable image]"))
        }
    }
}

/// Add works by QID: metadata from Wikidata, image vetted on Commons, written to the user catalogue.
func add(_ qids: [String]) async {
    let ents: [String: JSON]
    do { ents = try await entities(qids) } catch { fatal("metadata lookup failed: \(error.localizedDescription)") }
    var problems: [String] = []
    var works: [Masterpieces.Work] = []
    // Batch-resolve labels for every referenced entity (painters, movements, genres, collections).
    let refIDs = Set(qids.compactMap { ents[$0] }.flatMap { e in
        claimIDs(e, "P170") + claimIDs(e, "P135") + claimIDs(e, "P136") + claimIDs(e, "P195") })
    let refs: [String: JSON]
    do { refs = try await entities(Array(refIDs)) } catch { fatal("metadata lookup failed: \(error.localizedDescription)") }
    func enL(_ qid: String?) -> String? { qid.flatMap { refs[$0] }.flatMap { labels($0).en } }
    func zhL(_ qid: String?) -> String? { qid.flatMap { refs[$0] }.flatMap { labels($0).zh } }

    var files: [String] = []
    for qid in qids {
        guard let e = ents[qid], e["missing"] == nil else { problems.append("\(qid): no such Wikidata item"); continue }
        let types = claimIDs(e, "P31")
        guard types.contains(where: { kinds.contains($0) }) else {
            problems.append("\(qid): not a painting/print/drawing (instance of \(types.first ?? "nothing"))"); continue
        }
        guard let image = imageFile(e) else { problems.append("\(qid): has no image (P18)"); continue }
        guard allowedImageFile(image) else {
            problems.append("\(qid): image format is not supported (jpg/jpeg/png/tif/tiff/webp only)"); continue
        }
        files.append(image)
    }
    let sizes: [String: Int]
    do { sizes = try await imageSizes(files) } catch { fatal("image probe failed: \(error.localizedDescription)") }

    for qid in qids {
        guard let e = ents[qid], let file = imageFile(e),
              !problems.contains(where: { $0.hasPrefix("\(qid):") }) else { continue }
        var chosen = file
        if let px = sizes["File:\(file)"], px == 0 {
            problems.append("\(qid): image probe returned zero pixels for File:\(file)"); continue
        }
        if let px = sizes["File:\(file)"], px > maxPixels {
            // Giant scan Commons cannot scale; swap in the largest scalable file from the work's own category.
            guard let cat = commonsCategory(e),
                  let copy = try? await smallerCopy(category: cat) else {
                problems.append("\(qid): image is a \(px / 1_000_000) Mpx scan Commons cannot thumbnail, and no smaller copy in its category"); continue
            }
            chosen = copy
        } else if sizes["File:\(file)"] == nil {
            problems.append("\(qid): image probe returned no size for File:\(file)"); continue
        }
        let (enT, zhTRaw) = labels(e)
        guard let title = enT ?? zhTRaw else { problems.append("\(qid): no English or Chinese label"); continue }
        let artist = enL(claimIDs(e, "P170").first)
        let zhT = cleanChineseTitle(zhTRaw, artist: artist, artistZh: PainterNames.zh(artist) ?? zhL(claimIDs(e, "P170").first))
        works.append(Masterpieces.Work(
            id: qid, title: title, titleZh: zhT,
            artist: artist, artistZh: PainterNames.zh(artist) ?? zhL(claimIDs(e, "P170").first),
            year: inceptionYear(e), image: specialFilePath(chosen),
            movement: enL(claimIDs(e, "P135").first), genre: enL(claimIDs(e, "P136").first),
            collection: enL(claimIDs(e, "P195").first)))
    }

    var added = 0, dups: [String] = []
    if !works.isEmpty {
        do {
            let fmt = DateFormatter(); fmt.dateFormat = "yyyy-MM-dd"; fmt.locale = Locale(identifier: "en_US_POSIX")
            let r = try UserCatalog.add(works, built: fmt.string(from: Date()))
            added = r.added; dups = r.duplicates
        } catch { fatal("could not write the user catalogue: \(error.localizedDescription)") }
    }
    for qid in qids where ents[qid] != nil && !problems.contains(where: { $0.hasPrefix("\(qid):") }) && dups.contains(qid) {
        problems.append("\(qid): already in the catalogue")
    }
    if jsonMode {
        printJSON(["added": works.filter { !dups.contains($0.id) }.map(workDict), "duplicates": dups, "errors": problems])
    } else {
        for w in works where !dups.contains(w.id) {
            print("added \(w.id)  \(w.title)\(w.titleZh.map { " / \($0)" } ?? "")  —  \(w.artist ?? "?"), \(w.year.map(String.init) ?? "?")")
        }
    }
    if added == 0 || !problems.isEmpty {
        if problems.isEmpty { FileHandle.standardError.write(Data("nothing added\n".utf8)) }
        else { for p in problems { FileHandle.standardError.write(Data("error: \(p)\n".utf8)) } }
        exit(1)
    }
}

func list() {
    let ws = UserCatalog.works()
    if jsonMode { printJSON(["count": ws.count, "works": ws.map(workDict)]) }
    else {
        if ws.isEmpty { print("user catalogue is empty (\(UserCatalog.directory.path))") }
        for w in ws { print("\(w.id)  \(w.title)\(w.titleZh.map { " / \($0)" } ?? "")  —  \(w.artist ?? "?"), \(w.year.map(String.init) ?? "?")") }
    }
}

func remove(_ qids: [String]) {
    let have = UserCatalog.qids()
    let missing = qids.filter { !have.contains($0) }
    let removed: Int
    do { removed = try UserCatalog.remove(Set(qids)) } catch { fatal("could not update the user catalogue: \(error.localizedDescription)") }
    for m in missing { FileHandle.standardError.write(Data("error: \(m) is not in the user catalogue\n".utf8)) }
    if jsonMode { printJSON(["removed": removed, "notUserAdded": missing]) }
    else { print("removed \(removed) work(s)") }
    if !missing.isEmpty { exit(1) }
}

let help = """
wallart — add works to EnWallPaper's masterpiece catalogue (no rebuild needed).

USAGE
  wallart search <name or painter>   candidates from Wikidata: QID, title, painter, year, usable image
  wallart add <QID…>                 fetch metadata, vet the image, write to the user catalogue
  wallart list                       what the user catalogue holds now
  wallart remove <QID…>              delete works from the user catalogue
  wallart --help                     this text
  --json                             machine-readable output (for AI assistants)

HOW AN AI ASSISTANT SHOULD USE IT
  1. The user names a work, in any language. Run: wallart search "<name>" --json
  2. Pick the right candidate (check painter and year), then: wallart add <QID> --json
  3. A zero exit code means the work is in the catalogue. The running app notices the
     catalogue change within a few seconds; no restart, no rebuild.
  4. If add fails the reason is printed: not a painting-like work, no usable image
     (giant scans Commons cannot thumbnail), or already catalogued. Tell the user which.

WHERE THINGS LIVE
  User catalogue: \(UserCatalog.managedFile.path)
  Merged into the app together with the bundled masterpieces; duplicates are refused.
  Images stay on Wikimedia Commons and are downloaded only when browsed or applied.
"""

// MARK: - entry

var args = Array(CommandLine.arguments.dropFirst())
let jsonMode = args.contains("--json")
args.removeAll { $0 == "--json" }
guard let cmd = args.first else { print(help); exit(0) }
let rest = Array(args.dropFirst())

switch cmd {
case "search":
    guard !rest.isEmpty else { fatal("usage: wallart search <name or painter>") }
    await search(rest.joined(separator: " "))
case "add":
    guard !rest.isEmpty else { fatal("usage: wallart add <QID…>") }
    validateQIDs(rest)
    await add(uniquePreservingOrder(rest))
case "list": list()
case "remove":
    guard !rest.isEmpty else { fatal("usage: wallart remove <QID…>") }
    validateQIDs(rest)
    remove(rest)
case "--help", "-h", "help": print(help)
default: fatal("unknown subcommand \"\(cmd)\"\n\(help)")
}
