import AppKit
import WallCore

// Usage: wallcheck <out-dir> [source ...]
// For each source: load the list, print what came back, then render the first picture with a wall label
// to <out-dir>/<source>.jpg (fill + bottom-right) and <source>-matte.jpg (matte + top-left).
// Also loads Bing for several markets to show the region switch returns different pictures.

let args = CommandLine.arguments
if args.count > 1 && args[1] == "--layout" { let a = layoutCheck(), b = curatorCheck(); exit(a + b == 0 ? 0 : 1) }
if args.count > 1 && args[1] == "--perf" { Task {
    // How long the browse page's per-render work takes on the biggest list.
    let items = try! await SourceCatalog.load(.masterpieces, options: SourceOptions())
    var t = Date(); for _ in 0..<5 { _ = items.map { Curator.recommend($0).style } }
    print("curator x\(items.count): \(String(format: "%.1f", Date().timeIntervalSince(t) / 5 * 1000)) ms per pass")
    t = Date(); for _ in 0..<5 { _ = Dictionary(grouping: items) { $0.year.map(Era.bucket) ?? 0 } }
    print("era grouping: \(String(format: "%.1f", Date().timeIntervalSince(t) / 5 * 1000)) ms per pass")
    t = Date(); _ = try! await SourceCatalog.load(.masterpieces, options: SourceOptions())
    print("catalogue load: \(String(format: "%.1f", Date().timeIntervalSince(t) * 1000)) ms")
    exit(0)
}; RunLoop.main.run() }
if args.count > 1 && args[1] == "--countries" { Task {
    // Every painter in the catalogue must be on the map, and every country code must be one the map knows.
    let items = try! await SourceCatalog.load(.masterpieces, options: SourceOptions())
    let artists = Set(items.compactMap(\.artist))
    let missing = Set(items.filter { $0.countries.isEmpty }.compactMap(\.artist)).sorted()
    let unknown = Set(items.flatMap(\.countries)).filter { Countries.country($0) == nil }
    let byCountry = Dictionary(grouping: items.flatMap { a in a.countries.map { ($0, a) } }, by: \.0).mapValues(\.count)
    print("countries: \(byCountry.count), painters: \(artists.count), without country: \(missing.count), unknown codes: \(unknown.count)")
    for (c, n) in byCountry.sorted(by: { $0.value > $1.value }) { print("   \(c) \(Countries.country(c)?.zh ?? "?") \(n)") }
    for m in missing { print("   ✗ no country: \(m)") }
    exit(missing.isEmpty && unknown.isEmpty ? 0 : 1)
}; RunLoop.main.run() }
if args.count > 1 && args[1] == "--natgeo-archive" { Task {
    // Collects past National Geographic photos into the real archive file, then checks what a user would get:
    // the run reads the pages asked for, a second run continues where the first stopped, the photos are complete and
    // distinct, and the National Geographic source lists them.
    let n = args.count > 2 ? Int(args[2]) ?? 5 : 5
    var bad = 0
    func check(_ ok: Bool, _ what: String) { print("   \(ok ? "✓" : "✗") \(what)"); if !ok { bad += 1 } }
    let before = NatGeoArchive.progress()
    let added = await NatGeoArchive.shared.grow(pages: n)
    let mid = NatGeoArchive.progress()
    print("run 1: read \(mid.pages - before.pages) pages, +\(added) photos; \(mid.pages)/\(mid.of) pages, \(mid.photos) photos")
    check(mid.of >= 300, "sitemap lists at least 300 archive pages to sample (\(mid.of))")
    check(mid.pages - before.pages == n, "read the \(n) pages asked for")
    check(mid.photos > before.photos, "found new photos")
    _ = await NatGeoArchive.shared.grow(pages: 2)
    let end = NatGeoArchive.progress()
    check(end.pages == mid.pages + 2, "second run continued from page \(mid.pages) to \(end.pages)")
    let photos = NatGeoArchive.saved()
    check(Set(photos.map(\.image)).count == photos.count, "no photo twice")
    let incomplete = photos.filter { $0.title.isEmpty || $0.caption.count < 20 || $0.credit.isEmpty || URL(string: $0.image)?.host != "i.natgeofe.com" }
    check(incomplete.isEmpty, "every photo has title, caption, photographer and an i.natgeofe.com image (\(incomplete.count) not)")
    check(!photos.contains { $0.caption.hasSuffix("Shot.)") || $0.caption.hasSuffix("Shot)") || $0.caption.contains("<") }, "captions are plain text without the Your Shot footnote")
    let listed = (try? await SourceCatalog.load(.natgeo, options: SourceOptions())) ?? []
    let ids = Set(listed.map(\.id))
    check(photos.allSatisfy { ids.contains("natgeo:\(URL(string: $0.image)!.lastPathComponent)") }, "the National Geographic source lists all \(photos.count) (\(listed.count) in all)")
    if let p = photos.last { print("   sample: \(p.title) | \(p.credit) | \(p.caption.prefix(90))") }
    exit(bad == 0 ? 0 : 1)
}; RunLoop.main.run() }
if args.count > 1 && args[1] == "--desktop" { Task { exit(await desktopCheck() == 0 ? 0 : 1) }; RunLoop.main.run() }
if args.count > 2 && args[1] == "--styles" {
    // --styles <dir> [--scale 2] [--art-scale 0.8]: --scale 2 renders the laptop-size samples at Retina resolution,
    // --art-scale hangs the wall samples at that 画作大小 setting (both used for the product page's desktop).
    func option(_ name: String) -> CGFloat? { args.firstIndex(of: name).flatMap { $0 + 1 < args.count ? Double(args[$0 + 1]) : nil }.map { CGFloat($0) } }
    Task { exit(await styleSamples(out: URL(fileURLWithPath: args[2]), pixelScale: option("--scale") ?? 1, artScale: option("--art-scale") ?? 1) == 0 ? 0 : 1) }
    RunLoop.main.run()
}
let out = URL(fileURLWithPath: args.count > 1 ? args[1] : "wallcheck-out")
let wanted = args.count > 2 ? args.dropFirst(2).compactMap(SourceID.init(rawValue:)) : SourceID.allCases
var failures = 0

func run() async {
    var opts = SourceOptions()
    for id in wanted {
        let t0 = Date()
        do {
            let items = try await SourceCatalog.load(id, options: opts)
            let a = items[0]
            print("✓ \(id.rawValue): \(items.count) items in \(String(format: "%.1f", Date().timeIntervalSince(t0)))s")
            let kinds = Dictionary(grouping: items.compactMap(\.genre), by: { $0 }).map { "\($0.key) \($0.value.count)" }.sorted()
            if !kinds.isEmpty { print("   kinds: \(kinds.joined(separator: ", "))") }
            print("   \(a.artist ?? "—") | \(a.title) | \(a.date ?? "—") | lang=\(a.language)")
            print("   summary: \((a.summary ?? "—").prefix(110))")
            print("   image: \(a.imageURL.absoluteString.prefix(110))")
            let file = try await ImageStore.localFile(for: a.imageURL)
            let img = try ImageStore.cgImage(at: file)
            let canvas = Canvas(size: CGSize(width: 1512, height: 982), scale: 2, topInset: 33, bottomInset: 70)
            let dir = out.appendingPathComponent("tmp")
            let f1 = try Composer.render(image: img, canvas: canvas, fit: .fill, caption: Caption(a), position: .bottomRight, to: dir)
            let f2 = try Composer.render(image: img, canvas: canvas, fit: .matte, caption: Caption(a), position: .topLeft, to: dir)
            for (src, name) in [(f1, "\(id.rawValue).jpg"), (f2, "\(id.rawValue)-matte.jpg")] {
                let dst = out.appendingPathComponent(name)
                try? FileManager.default.removeItem(at: dst)
                try FileManager.default.moveItem(at: src, to: dst)
            }
            print("   rendered \(img.width)x\(img.height) → \(id.rawValue).jpg, \(id.rawValue)-matte.jpg")
        } catch {
            failures += 1
            print("✗ \(id.rawValue): \(error.localizedDescription)")
        }
    }
    if wanted.contains(.bing) {
        print("Bing markets:")
        for m in BingMarket.all {
            opts.bingMarket = m.id
            if let a = try? await SourceCatalog.load(.bing, options: opts).first {
                print("   \(m.id.padding(toLength: 7, withPad: " ", startingAt: 0)) \(a.imageURL.lastPathComponent.prefix(40)) | \(a.title.prefix(40))")
            } else {
                failures += 1
                print("   \(m.id) ✗")
            }
        }
    }
    if wanted.contains(.bing) {
        print("Bing archive (past months):")
        for (m, month) in [("zh-CN", "2024-04"), ("zh-CN", "2026-11"), ("en-US", "2010-01"), ("ja-JP", "2025-07")] {
            opts.bingMarket = m; opts.bingMonth = month
            if let list = try? await SourceCatalog.load(.bing, options: opts), let a = list.first {
                print("   \(m) \(month): \(list.count) days, newest \(a.date ?? "?") | \(a.title.prefix(36)) | thumb \(a.thumbURL?.host ?? "-")")
            } else {
                failures += 1
                print("   \(m) \(month) ✗")
            }
        }
        opts.bingMonth = nil
    }
    try? FileManager.default.removeItem(at: out.appendingPathComponent("tmp"))
    print(failures == 0 ? "ALL OK" : "\(failures) FAILED")
    exit(failures == 0 ? 0 : 1)
}

Task { await run() }
RunLoop.main.run()
