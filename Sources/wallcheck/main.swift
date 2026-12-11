
#if canImport(Translation)
import Translation
#endif

import AppKit
import WallCore

// Usage: wallcheck <out-dir> [source ...]
// For each source: load the list, print what came back, then render the first picture with a wall label
// to <out-dir>/<source>.jpg (fill + bottom-right) and <source>-matte.jpg (matte + top-left).
// Also loads Bing for several markets to show the region switch returns different pictures.


// MARK: catalogue audit

func sourceTreeFile(_ relative: String) -> URL? {
    var dir = URL(fileURLWithPath: FileManager.default.currentDirectoryPath, isDirectory: true)
    for _ in 0..<8 {
        let candidate = dir.appendingPathComponent(relative)
        if FileManager.default.fileExists(atPath: candidate.path) { return candidate }
        dir.deleteLastPathComponent()
    }
    return nil
}

func configuredPainters() -> [String] {
    guard let scriptURL = sourceTreeFile("scripts/build-catalog.py"), let text = try? String(contentsOf: scriptURL),
          let start = text.range(of: "PAINTERS = \"\"\"")?.upperBound,
          let end = text.range(of: "\"\"\"", range: start..<text.endIndex)?.lowerBound else { return [] }
    return text[start..<end].split(separator: ";").map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }.filter { !$0.isEmpty }
}

func checkCatalog(args: [String]) -> Int {
    guard let url = sourceTreeFile("Sources/WallCore/Resources/masterpieces.json"),
          let data = try? Data(contentsOf: url),
          let root = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any],
          let works = root["works"] as? [[String: Any]] else {
        print("✗ catalogue: cannot read bundled masterpieces.json")
        return 1
    }
    var bad = 0
    func check(_ ok: Bool, _ what: String) { print("   \(ok ? "✓" : "✗") \(what)"); if !ok { bad += 1 } }
    let allowed = Set(["jpg", "jpeg", "png", "tif", "tiff", "webp"])
    let ids = works.compactMap { $0["id"] as? String }
    let duplicateIDs = ids.filter { id in ids.filter { $0 == id }.count > 1 }
    check(Set(duplicateIDs).isEmpty, "no duplicate work ids (\(Set(duplicateIDs).count))")

    let badExtensions = works.filter { w in
        guard let raw = w["image"] as? String, let u = URL(string: raw) else { return true }
        return !allowed.contains(u.pathExtension.lowercased())
    }
    check(badExtensions.isEmpty, "main images use jpg/jpeg/png/tif/tiff/webp (\(badExtensions.count) violations)")
    for w in badExtensions.prefix(12) { print("      \(w["id"] ?? "?"): \(w["image"] ?? "?")") }

    let painters = root["painters"] as? [String: [String: Int]] ?? [:]
    check(!painters.isEmpty, "catalogue carries painter birth/death years for year validation")
    var badYears: [String] = []
    if !painters.isEmpty {
        for w in works {
            guard let artist = w["artist"] as? String, let year = w["year"] as? Int else { continue }
            guard let span = painters[artist] else { badYears.append("\(w["id"] ?? "?"): missing lifespan for \(artist)"); continue }
            if let birth = span["birth"], year < birth { badYears.append("\(w["id"] ?? "?"): \(artist) \(year) < birth \(birth)") }
            if let death = span["death"], year > death { badYears.append("\(w["id"] ?? "?"): \(artist) \(year) > death \(death)") }
        }
    }
    check(badYears.isEmpty, "work years fit painter lifespans (\(badYears.count) violations)")
    for line in badYears.prefix(20) { print("      \(line)") }

    let present = Set(works.compactMap { $0["artist"] as? String })
    // These five are a documented empty whitelist, not a silent build failure: Wikidata/Commons currently yields no
    // scalable whitelisted image for them under the catalogue's accepted work types. They are intentionally not
    // backfilled in the 0.2 catalogue remediation; any other configured painter must have at least one work.
    let allowedZero: [String: String] = [
        "Georges Braque": "no accepted scalable public-domain image candidate in the filtered Wikidata build",
        "Hasui Kawase": "no accepted scalable public-domain image candidate in the filtered Wikidata build",
        "Qi Baishi": "no accepted scalable public-domain image candidate in the filtered Wikidata build",
        "Zhang Daqian": "no accepted scalable public-domain image candidate in the filtered Wikidata build",
        "Hilma af Klint": "no accepted scalable public-domain image candidate in the filtered Wikidata build",
    ]
    let zero = configuredPainters().filter { !present.contains($0) }
    let unexpectedZero = zero.filter { allowedZero[$0] == nil }
    check(unexpectedZero.isEmpty, "only documented zero-work painters are empty: \(zero.joined(separator: ", "))")
    let staleWhitelist = allowedZero.keys.filter { present.contains($0) }
    check(staleWhitelist.isEmpty, "zero-work whitelist has no stale entries (\(staleWhitelist.joined(separator: ", ")))")

    if let bi = args.firstIndex(of: "--baseline"), bi + 1 < args.count,
       let bdata = try? Data(contentsOf: URL(fileURLWithPath: args[bi + 1])),
       let broot = (try? JSONSerialization.jsonObject(with: bdata)) as? [String: Any],
       let baseline = broot["works"] as? [[String: Any]] {
        let oldIDs = Set(baseline.compactMap { $0["id"] as? String }), newIDs = Set(ids)
        print("   baseline: +\(newIDs.subtracting(oldIDs).count) added, -\(oldIDs.subtracting(newIDs).count) removed")
        let oldCounts = Dictionary(grouping: baseline.compactMap { $0["artist"] as? String }, by: { $0 }).mapValues(\.count)
        let newCounts = Dictionary(grouping: works.compactMap { $0["artist"] as? String }, by: { $0 }).mapValues(\.count)
        let deltas = Set(oldCounts.keys).union(newCounts.keys).compactMap { artist -> String? in
            let d = (newCounts[artist] ?? 0) - (oldCounts[artist] ?? 0)
            return d == 0 ? nil : "\(artist) \(d > 0 ? "+" : "")\(d)"
        }.sorted()
        print("   painter deltas: \(deltas.isEmpty ? "none" : deltas.joined(separator: "; "))")
    }
    print("catalogue: \(works.count) works, \(present.count) painters")
    return bad == 0 ? 0 : 1
}


func makeUpdateTestApp(at app: URL, version: String) throws {
    try FileManager.default.createDirectory(at: app.appendingPathComponent("Contents/MacOS"), withIntermediateDirectories: true)
    // /usr/bin/true is a real Mach-O executable but exits immediately if the install helper's `open` launches the result.
    try FileManager.default.copyItem(at: URL(fileURLWithPath: "/usr/bin/true"), to: app.appendingPathComponent("Contents/MacOS/wallcheck"))
    let plist = """
    <?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict>
    <key>CFBundleIdentifier</key><string>local.enwallpaper</string>
    <key>CFBundleShortVersionString</key><string>\(version)</string>
    <key>CFBundleExecutable</key><string>wallcheck</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    </dict></plist>
    """
    try plist.write(to: app.appendingPathComponent("Contents/Info.plist"), atomically: true, encoding: .utf8)
    let sign = Process(); sign.executableURL = URL(fileURLWithPath: "/usr/bin/codesign")
    sign.arguments = ["--force", "--sign", "-", app.path]; try sign.run(); sign.waitUntilExit()
    guard sign.terminationStatus == 0 else { throw UpdateError.installerFailed("test ad-hoc signing failed") }
}

func checkUpdate() -> Int {
    var bad = 0
    func check(_ ok: Bool, _ what: String) { print("   \(ok ? "✓" : "✗") \(what)"); if !ok { bad += 1 } }

    check(UpdateCatalog.compareVersions("0.10.0", "0.9.9") == .orderedDescending, "numeric versions compare by component, not lexicographically")
    check(UpdateCatalog.compareVersions("v0.2", "0.2.0") == .orderedSame, "leading v and omitted zero components compare equal")
    check(UpdateCatalog.compareVersions("bad", "0.2.0") == nil, "non-numeric versions are rejected")
    check(UpdateCatalog.version(fromTag: "v0.2.0") == "0.2.0", "release tags parse to versions")
    let page = URL(string: "https://github.com/a1024053774/EnWallPaper/releases/tag/v0.2.0")!
    check(UpdateCatalog.tag(fromReleasePageURL: page) == "v0.2.0", "release page redirect exposes the tag")
    let html = """
    <a href=\"/a1024053774/EnWallPaper/releases/download/v0.1.0/EnWallPaper-0.1.0.zip\">old</a>
    <a href=\"/a1024053774/EnWallPaper/releases/download/v0.2.0/EnWallPaper-0.2.0.zip\">new</a>
    """
    check(UpdateCatalog.assetURL(inHTML: html, version: "0.2.0")?.absoluteString == "https://github.com/a1024053774/EnWallPaper/releases/download/v0.2.0/EnWallPaper-0.2.0.zip",
          "release HTML parser chooses the asset matching the tag version")
    check(UpdateCatalog.assetURL(inHTML: html, version: "0.3.0") == nil, "release HTML parser never substitutes an older asset for the requested version")

    let releases = """
    <section id="release-windows-v1.0.0"></section>
    <section id="release-v0.11.0"><span>Pre-release</span></section>
    <section id="release-v0.9.0"><a href="/releases/tag/v9.9.9">see also</a></section>
    <section id="release-v0.10.0"></section>
    <section id="release-v1.0.0-beta"></section>
    """
    check(UpdateCatalog.macVersions(inHTML: releases) == ["0.10.0", "0.9.0"],
          "rank stable macOS tags numerically, ignoring Windows, prereleases and release notes")
    for link in ["https://example.invalid/releases/download/v0.2.0/EnWallPaper-0.2.0.zip",
                 "/a1024053774/EnWallPaper/releases/download/windows-v0.2.0/EnWallPaper-0.2.0.zip"] {
        check(UpdateCatalog.assetURL(inHTML: #"<a href="\#(link)">"#, version: "0.2.0") == nil,
              "reject mismatched origin or tag: \(link)")
    }

    // Build a minimal signed app bundle, zip it, unpack it, and run the same validation the updater uses. This catches
    // lost plist keys, broken unzip handling and strict-signature checks without needing a release to exist.
    let root = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent("wallcheck-update-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    do {
        let app = root.appendingPathComponent("EnWallPaper.app")
        try makeUpdateTestApp(at: app, version: "9.9.9")
        check(true, "test app can be ad-hoc signed")
        try UpdateInstaller.validate(app: app, expectedVersion: "9.9.9", bundleID: "local.enwallpaper")
        check(true, "valid signed update bundle passes validation")
        do {
            try UpdateInstaller.validate(app: app, expectedVersion: "9.9.8", bundleID: "local.enwallpaper")
            check(false, "wrong update version is rejected")
        } catch { check(true, "wrong update version is rejected") }
        let thinApp = root.appendingPathComponent("Thin.app")
        try makeUpdateTestApp(at: thinApp, version: "9.9.9")
        let exe = thinApp.appendingPathComponent("Contents/MacOS/wallcheck")
        let thinExe = root.appendingPathComponent("wallcheck-x86")
        let extract = Process(); extract.executableURL = URL(fileURLWithPath: "/usr/bin/lipo")
        extract.arguments = [exe.path, "-extract", "x86_64", "-output", thinExe.path]; try extract.run(); extract.waitUntilExit()
        try FileManager.default.removeItem(at: exe)
        try FileManager.default.moveItem(at: thinExe, to: exe)
        do {
            try UpdateInstaller.validate(app: thinApp, expectedVersion: "9.9.9", bundleID: "local.enwallpaper")
            check(false, "single-architecture update is rejected")
        } catch { check(true, "single-architecture update is rejected") }
        let zip = root.appendingPathComponent("EnWallPaper-9.9.9.zip")
        let zipIt = Process(); zipIt.executableURL = URL(fileURLWithPath: "/usr/bin/ditto")
        zipIt.arguments = ["-c", "-k", "--keepParent", app.path, zip.path]; try zipIt.run(); zipIt.waitUntilExit()
        check(zipIt.terminationStatus == 0, "test update zip can be created")
        try UpdateInstaller.validateAsset(zip: zip)
        let evilZip = root.appendingPathComponent("evil.zip")
        let makeEvil = Process(); makeEvil.executableURL = URL(fileURLWithPath: "/usr/bin/python3")
        makeEvil.arguments = ["-c", "import zipfile,sys; z=zipfile.ZipFile(sys.argv[1],'w'); z.writestr('../evil.txt','bad'); z.close()", evilZip.path]
        try makeEvil.run(); makeEvil.waitUntilExit()
        do {
            try UpdateInstaller.validateAsset(zip: evilZip)
            check(false, "zip path traversal is rejected")
        } catch { check(true, "zip path traversal is rejected") }
        let linkZip = root.appendingPathComponent("link.zip")
        let makeLink = Process(); makeLink.executableURL = URL(fileURLWithPath: "/usr/bin/python3")
        makeLink.arguments = ["-c", "import zipfile,sys; z=zipfile.ZipFile(sys.argv[1],'w'); i=zipfile.ZipInfo('link'); i.external_attr=0o120777<<16; z.writestr(i,'/tmp'); z.close()", linkZip.path]
        try makeLink.run(); makeLink.waitUntilExit()
        do {
            try UpdateInstaller.validateAsset(zip: linkZip)
            check(false, "zip symbolic links are rejected")
        } catch { check(true, "zip symbolic links are rejected") }
        let unpackedRoot = root.appendingPathComponent("unpacked")
        try FileManager.default.createDirectory(at: unpackedRoot, withIntermediateDirectories: true)
        let unpacked = try UpdateInstaller.unpack(zip: zip, into: unpackedRoot)
        try UpdateInstaller.validate(app: unpacked, expectedVersion: "9.9.9", bundleID: "local.enwallpaper")
        check(true, "packed update unpacks and validates")
    } catch {
        check(false, "update validation harness failed: \(error.localizedDescription)")
    }
    print("update checks complete")
    return bad == 0 ? 0 : 1
}

/// Creates an old target and a validated new bundle, starts the real install helper, prints the test root and exits.
/// The helper only performs the swap after this process exits; the caller can then verify the target became 9.9.9.
func updateInstallSelfTest() -> Int {
    let root = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent("wallcheck-install-\(UUID().uuidString)")
    do {
        let target = root.appendingPathComponent("target/EnWallPaper.app")
        let update = root.appendingPathComponent("new/EnWallPaper.app")
        try FileManager.default.createDirectory(at: target.deletingLastPathComponent(), withIntermediateDirectories: true)
        try FileManager.default.createDirectory(at: update.deletingLastPathComponent(), withIntermediateDirectories: true)
        try makeUpdateTestApp(at: target, version: "1.0.0")
        try makeUpdateTestApp(at: update, version: "9.9.9")
        try UpdateInstaller.validate(app: update, expectedVersion: "9.9.9", bundleID: "local.enwallpaper")
        // CI runners cannot always spawn even a trivial app through LaunchServices; the swap itself is what this harness verifies.
        try UpdateInstaller.install(validatedApp: update, target: target, openAfterInstall: false)
        print(root.path)
        fflush(stdout)
        return 0
    } catch {
        print("update install self-test setup failed: \(error.localizedDescription)")
        return 1
    }
}


func checkImagePipeline() -> Int {
    var bad = 0
    func check(_ ok: Bool, _ what: String) { print("   \(ok ? "✓" : "✗") \(what)"); if !ok { bad += 1 } }
    let root = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent("wallcheck-image-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    do {
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        let file = root.appendingPathComponent("large.jpg")
        let color = CGColorSpaceCreateDeviceRGB()
        guard let ctx = CGContext(data: nil, width: 4000, height: 3000, bitsPerComponent: 8, bytesPerRow: 4000 * 4, space: color, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue) else { check(false, "synthetic large image context can be created"); return 1 }
        ctx.setFillColor(NSColor.systemRed.cgColor); ctx.fill(CGRect(x: 0, y: 0, width: 4000, height: 3000))
        guard let painted = ctx.makeImage() else { check(false, "synthetic large image can be painted"); return 1 }
        guard let dest = CGImageDestinationCreateWithURL(file as CFURL, "public.jpeg" as CFString, 1, nil) else { check(false, "JPEG destination can be created"); return 1 }
        CGImageDestinationAddImage(dest, painted, nil)
        check(CGImageDestinationFinalize(dest), "synthetic large JPEG is written")
        let small = try ImageStore.cgImage(at: file, maxPixel: 1024)
        check(max(small.width, small.height) <= 1024, "downsampled image is bounded to output pixels (\(small.width)x\(small.height))")
        check(abs(Double(small.width) / Double(small.height) - 4.0 / 3.0) < 0.02, "downsampling keeps the source aspect ratio")
        let original = try ImageStore.cgImage(at: file)
        check(original.width == 4000 && original.height == 3000, "full-size loading remains available when needed")
    } catch {
        check(false, "image pipeline harness failed: \(error.localizedDescription)")
    }
    return bad == 0 ? 0 : 1
}

func checkUserCatalog() -> Int {
    var bad = 0
    func check(_ ok: Bool, _ what: String) { print("   \(ok ? "✓" : "✗") \(what)"); if !ok { bad += 1 } }
    let root = NSTemporaryDirectory() + "/wallcheck-usercatalog-\(UUID().uuidString)"
    setenv("ENWALLPAPER_CATALOG_DIR", root, 1)
    defer { try? FileManager.default.removeItem(atPath: root) }
    func work(_ id: String, _ title: String = "Validation") -> Masterpieces.Work {
        Masterpieces.Work(id: id, title: title, image: "https://commons.wikimedia.org/wiki/Special:FilePath/validation.jpg")
    }

    try? FileManager.default.removeItem(atPath: root)
    try? FileManager.default.createDirectory(atPath: root, withIntermediateDirectories: true)
    try? Data("{bad json".utf8).write(to: URL(fileURLWithPath: root + "/user-added.json"))
    do { _ = try UserCatalog.add([work("Q1001")], built: "test"); check(false, "malformed managed JSON makes add fail") }
    catch { check((try? String(contentsOfFile: root + "/user-added.json")) == "{bad json", "malformed managed JSON is preserved") }

    try? FileManager.default.removeItem(atPath: root)
    do {
        let r = try UserCatalog.add([work("Q1001"), work("Q1001")], built: "test")
        let count = UserCatalog.works().count
        check(r.added == 1 && r.duplicates == ["Q1001"] && count == 1, "duplicate QIDs in one batch are added once")
    } catch { check(false, "duplicate QIDs in one batch are added once") }

    do {
        _ = try UserCatalog.add([work("Q1002", "")], built: "test")
        check(false, "empty titles are rejected")
    } catch { check(true, "empty titles are rejected") }

    try? FileManager.default.removeItem(atPath: root)
    try? FileManager.default.createDirectory(atPath: root, withIntermediateDirectories: true)
    chmod(root, 0o555)
    do { _ = try UserCatalog.add([work("Q1003")], built: "test"); check(false, "read-only catalogue directory reports the write failure") }
    catch { check(true, "read-only catalogue directory reports the write failure") }
    chmod(root, 0o755)

    try? FileManager.default.removeItem(atPath: root)
    DispatchQueue.concurrentPerform(iterations: 2) { i in
        _ = try? UserCatalog.add([work(i == 0 ? "Q1004" : "Q1005")], built: "test")
    }
    check(Set(UserCatalog.works().map(\.id)) == ["Q1004", "Q1005"], "concurrent adds both survive the catalogue lock")

    // A user file repeating a bundled QID must not claim ownership of the bundled work; only the genuinely new QID is user-added.
    try? FileManager.default.removeItem(atPath: root)
    let genuine = Masterpieces.Work(id: "Q20268479", title: "User Genuine", image: "https://commons.wikimedia.org/wiki/Special:FilePath/validation.jpg")
    let duplicate = Masterpieces.Work(id: "Q829270", title: "Duplicate Of Bundled", image: "https://commons.wikimedia.org/wiki/Special:FilePath/validation.jpg")
    do {
        _ = try UserCatalog.add([genuine], built: "test")
        // Simulate a hand-edited/dropped user file, not a wallart add: wallart itself rightly refuses bundled duplicates.
        var file = try JSONDecoder().decode(Masterpieces.File.self, from: Data(contentsOf: UserCatalog.managedFile))
        file.works.append(duplicate)
        try JSONEncoder().encode(file).write(to: UserCatalog.managedFile)
        let (_, userQIDs) = try Masterpieces.loadWithUserQIDs()
        check(userQIDs.contains("Q20268479") && !userQIDs.contains("Q829270"), "genuine user QIDs exclude duplicates of bundled works")
    } catch { check(false, "genuine user QIDs exclude duplicates of bundled works") }

    // Rewrites must preserve unknown catalogue metadata used by generated/imported files.
    try? FileManager.default.removeItem(atPath: root)
    try? FileManager.default.createDirectory(atPath: root, withIntermediateDirectories: true)
    let imported = """
    {"built":"imported","painters":{"Painter":{"birth":1800,"death":1880}},"works":[
      {"id":"Q2001","title":"Keep One","image":"https://commons.wikimedia.org/wiki/Special:FilePath/a.jpg","rank":7},
      {"id":"Q2002","title":"Remove Me","image":"https://commons.wikimedia.org/wiki/Special:FilePath/b.jpg","rank":8}
    ]}
    """
    try? Data(imported.utf8).write(to: URL(fileURLWithPath: root + "/imported.json"))
    do {
        _ = try UserCatalog.remove(["Q2002"])
        let raw = try JSONSerialization.jsonObject(with: Data(contentsOf: URL(fileURLWithPath: root + "/imported.json"))) as? [String: Any]
        let works = raw?["works"] as? [[String: Any]] ?? []
        check(raw?["painters"] != nil && works.count == 1 && works[0]["rank"] as? Int == 7,
              "remove preserves unknown painter and work metadata")
    } catch { check(false, "remove preserves unknown painter and work metadata") }

    try? FileManager.default.removeItem(atPath: root)
    try? FileManager.default.createDirectory(atPath: root, withIntermediateDirectories: true)
    let managedImport = """
    {"built":"imported","painters":{"Painter":{"birth":1800,"death":1880}},"works":[
      {"id":"Q2003","title":"Existing","image":"https://commons.wikimedia.org/wiki/Special:FilePath/c.jpg","rank":9}
    ]}
    """
    try? Data(managedImport.utf8).write(to: URL(fileURLWithPath: root + "/user-added.json"))
    do {
        _ = try UserCatalog.add([work("Q2004")], built: "test")
        let raw = try JSONSerialization.jsonObject(with: Data(contentsOf: URL(fileURLWithPath: root + "/user-added.json"))) as? [String: Any]
        let works = raw?["works"] as? [[String: Any]] ?? []
        check(raw?["painters"] != nil && works.count == 2 && works[0]["rank"] as? Int == 9,
              "add preserves unknown managed-file metadata")
    } catch { check(false, "add preserves unknown managed-file metadata") }

    print("user catalogue checks complete")
    return bad
}

let args = CommandLine.arguments

if args.count > 1 && args[1] == "--translation-test" { Task {
    // Validates the forced closure path without relying on the quality of Apple's translation model: the session is
    // real enough to prepare the pair, while the per-string translation function is injected and deterministic.
    var bad = 0
    func check(_ ok: Bool, _ what: String) { print("   \(ok ? "✓" : "✗") \(what)"); if !ok { bad += 1 } }
    check(Translator.path(environment: [Translator.pathEnvironmentKey: "macos14"]) == .unsupported, "forced macOS 14 path is unsupported")
    check(Translator.path(environment: [Translator.pathEnvironmentKey: "macos15"]) == .closure, "forced macOS 15–25 path is closure")
    check(Translator.Request(source: "en", target: "zh-Hans", generation: 1) != Translator.Request(source: "en", target: "zh-Hans", generation: 2),
          "translation requests carry pair + generation identity")
    if #available(macOS 26, *) {
        let source = Locale.Language(identifier: "en")
        var target = Locale.Language(identifier: "zh-Hant")
        var installed = false
        for candidate in ["zh-Hant", "zh-Hans", "ja", "fr", "de"] {
            let language = Locale.Language(identifier: candidate)
            if await LanguageAvailability().status(from: source, to: language) == .installed { target = language; installed = true; break }
        }
        print("   translation pack installed for drill target: \(installed)")
        let targetID = target.maximalIdentifier
        let session = TranslationSession(installedSource: source, target: target)
        let texts = (1...5).map { "validation caption \($0)" }
        await Translator.shared.clear()
        let first = await Translator.shared.translate(texts, from: "en", to: targetID)
        switch first {
        case .needsSession("en"), .needsDownload("en"): check(true, "five uncached captions are stashed for the closure path")
        default: check(false, "five uncached captions are stashed for the closure path (got \(first))")
        }
        let drained = await Translator.shared.drain(using: session, request: Translator.Request(source: "en", target: targetID, generation: 1), prepare: {}) { text in
            "翻译:" + text
        }
        check(drained.prepared && !drained.cancelled && drained.translated == 5 && drained.failed == 0,
              "drain translated five stashed captions (translated=\(drained.translated), failed=\(drained.failed), skipped=\(drained.skipped))")
        let cached = await Translator.shared.translate(texts, from: "en", to: targetID)
        if case .translated(let out) = cached {
            check(out == texts.map { "翻译:" + $0 }, "final captions come from the filled cache in order")
        } else { check(false, "final captions come from the filled cache in order") }

        await Translator.shared.clear()
        _ = await Translator.shared.translate(["failing fake caption"], from: "en", to: targetID)
        struct FakeFailure: Error {}
        let failedDrain = await Translator.shared.drain(using: session, request: Translator.Request(source: "en", target: targetID, generation: 2), prepare: {}) { _ in
            throw FakeFailure()
        }
        check(failedDrain.failed == 1 && !failedDrain.translatedAll, "failing fake translation is counted as a failure")
        let remembered = await Translator.shared.translate(["failing fake caption"], from: "en", to: targetID)
        if case .failed = remembered { check(true, "failure is remembered until clear()") }
        else { check(false, "failure is remembered until clear()") }

        await Translator.shared.clear()
        _ = await Translator.shared.translate(["cancelled caption"], from: "en", to: targetID)
        let cancelled = await Translator.shared.drain(using: session, request: Translator.Request(source: "en", target: targetID, generation: 3), prepare: {}) { _ in
            throw CancellationError()
        }
        check(cancelled.cancelled && !cancelled.translatedAll, "cancellation is reported separately, not as completion")
        let retry = await Translator.shared.drain(using: session, request: Translator.Request(source: "en", target: targetID, generation: 4), prepare: {}) { text in
            "重试:" + text
        }
        check(retry.translated == 1, "cancelled caption remains stashed and can be completed later")
    } else {
        check(false, "translation-test requires this macOS 26 validation host")
    }
    exit(Int32(bad == 0 ? 0 : 1))
}; RunLoop.main.run() }

if args.count > 2 && args[1] == "--http-test" { Task {
    // The caller supplies a local server URL. First invocation: two 429 responses then JSON. Second: persistent 429.
    do {
        let started = Date()
        let value = try await HTTP.json(URL(string: args[2])!)
        guard let root = value as? [String: Any], root["ok"] as? Bool == true else {
            print("   ✗ HTTP retry probe returned unexpected JSON"); exit(1)
        }
        print(String(format: "   ✓ HTTP 429 retried and succeeded after %.2fs", Date().timeIntervalSince(started)))
        exit(0)
    } catch {
        print("   ✗ HTTP retry probe failed: \(error.localizedDescription)")
        exit(1)
    }
}; RunLoop.main.run() }
if args.count > 2 && args[1] == "--http-test-fails" { Task {
    do {
        _ = try await HTTP.json(URL(string: args[2])!)
        print("   ✗ persistent HTTP 429 unexpectedly succeeded")
        exit(1)
    } catch {
        let ok = error.localizedDescription.contains("rate-limited")
        print("   \(ok ? "✓" : "✗") persistent HTTP 429 explains the rate limit: \(error.localizedDescription)")
        exit(Int32(ok ? 0 : 1))
    }
}; RunLoop.main.run() }

if args.count > 1 && args[1] == "--usercatalog-test" { exit(Int32(checkUserCatalog())) }
if args.count > 1 && args[1] == "--update-test" { exit(Int32(checkUpdate())) }
if args.count > 1 && args[1] == "--update-install-self-test" { exit(Int32(updateInstallSelfTest())) }
if args.count > 1 && args[1] == "--update-live" { Task {
    do {
        if let update = try await UpdateCatalog.fetchLatest() {
            print("latest: \(update.version) tag=\(update.tag) asset=\(update.assetURL?.absoluteString ?? "none")")
        } else {
            print("no release yet")
        }
        exit(0)
    } catch {
        print("update live check failed: \(error.localizedDescription)")
        exit(1)
    }
}; RunLoop.main.run() }
if args.count > 1 && args[1] == "--image-test" { exit(Int32(checkImagePipeline())) }
if args.count > 1 && args[1] == "--catalog" { exit(Int32(checkCatalog(args: args))) }
if args.count > 1 && args[1] == "--layout" { let a = layoutCheck(), b = curatorCheck(); exit(a + b == 0 ? 0 : 1) }
if args.count > 1 && args[1] == "--perf" { Task {
    // Local, repeatable cost model for perceived latency. No network and no user catalogue writes: the catalogue is the
    // bundled public one; image/render inputs are synthetic; the cache round-trip uses an encoder/decoder in memory.
    func ms(_ start: Date, _ divisor: Double = 1) -> String { String(format: "%.2f", Date().timeIntervalSince(start) / divisor * 1000) }
    func avg(_ label: String, iterations: Int, body: () throws -> Void) rethrows {
        let t = Date()
        for _ in 0..<iterations { try body() }
        print("\(label): \(ms(t, Double(iterations))) ms avg")
    }

    func avgAsync(_ label: String, iterations: Int, body: () async throws -> Void) async rethrows {
        let t = Date()
        for _ in 0..<iterations { try await body() }
        print("\(label): \(ms(t, Double(iterations))) ms avg")
    }

    do {
        var t = Date()
        let items = try await SourceCatalog.load(.masterpieces, options: SourceOptions())
        print("catalogue first load + transform: \(ms(t)) ms (\(items.count) works)")
        try await avgAsync("catalogue repeated load + transform", iterations: 3) { _ = try await SourceCatalog.load(.masterpieces, options: SourceOptions()) }

        t = Date(); _ = items.map { Curator.recommend($0) }
        print("curator first pass x\(items.count): \(ms(t)) ms")
        avg("curator warm pass x\(items.count)", iterations: 5) { _ = items.map { Curator.recommend($0) } }
        avg("era grouping x\(items.count)", iterations: 5) { _ = Dictionary(grouping: items) { $0.year.map(Era.bucket) ?? 0 } }
        avg("search scan accent-insensitive", iterations: 5) {
            _ = items.filter { a in
                [a.title, a.titleZh, a.artist, a.artistZh].contains { $0?.range(of: "durer", options: [.caseInsensitive, .diacriticInsensitive]) != nil }
            }
        }
        var normalizedSearch: [String] = []
        avg("build normalized search index x\(items.count)", iterations: 3) {
            normalizedSearch = items.map { a in
                [a.title, a.titleZh, a.artist, a.artistZh].compactMap { $0 }
                    .map { $0.folding(options: [.caseInsensitive, .diacriticInsensitive], locale: nil).lowercased() }
                    .joined(separator: "\n")
            }
        }
        avg("search scan pre-normalized fields", iterations: 5) { _ = normalizedSearch.filter { $0.contains("durer") } }
        try avg("artwork JSON encode x\(items.count)", iterations: 5) { _ = try JSONEncoder().encode(items) }
        let encoded = try JSONEncoder().encode(items)
        try avg("artwork JSON decode x\(items.count)", iterations: 5) { _ = try JSONDecoder().decode([Artwork].self, from: encoded) }

        let root = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent("wallcheck-perf-\(UUID().uuidString)")
        let keepArtifacts = ProcessInfo.processInfo.environment["ENWALLPAPER_PERF_KEEP"] != nil
        if keepArtifacts { print("perf artifacts: \(root.path)") }
        defer { if !keepArtifacts { try? FileManager.default.removeItem(at: root) } }
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        let sourceFile = root.appendingPathComponent("large.jpg")
        let color = CGColorSpaceCreateDeviceRGB()
        guard let ctx = CGContext(data: nil, width: 4000, height: 3000, bitsPerComponent: 8, bytesPerRow: 4000 * 4, space: color, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue),
              let dest = CGImageDestinationCreateWithURL(sourceFile as CFURL, "public.jpeg" as CFString, 1, nil) else {
            print("perf image setup failed"); exit(1)
        }
        ctx.setFillColor(NSColor.systemBlue.cgColor); ctx.fill(CGRect(x: 0, y: 0, width: 4000, height: 3000))
        guard let raw = ctx.makeImage() else { print("perf image setup failed"); exit(1) }
        CGImageDestinationAddImage(dest, raw, nil); CGImageDestinationFinalize(dest)

        try avg("4000x3000 full decode", iterations: 3) { _ = try ImageStore.cgImage(at: sourceFile) }
        try avg("4000x3000 -> 1024 thumbnail decode", iterations: 5) { _ = try ImageStore.cgImage(at: sourceFile, maxPixel: 1024) }
        let thumb = try ImageStore.cgImage(at: sourceFile, maxPixel: 1024)
        let thumbFile = root.appendingPathComponent("thumb.jpg")
        guard let thumbOut = CGImageDestinationCreateWithURL(thumbFile as CFURL, "public.jpeg" as CFString, 1, nil) else { print("perf thumb setup failed"); exit(1) }
        CGImageDestinationAddImage(thumbOut, thumb, nil); CGImageDestinationFinalize(thumbOut)
        try avg("cached 1024 thumbnail decode", iterations: 5) { _ = try ImageStore.cgImage(at: thumbFile) }

        let canvas = Canvas(size: CGSize(width: 1512, height: 982), scale: 2, topInset: 33, bottomInset: 70)
        let caption = Caption(items[0])
        try avg("wallpaper fill render 3024x1964", iterations: 3) {
            _ = try Composer.render(image: thumb, canvas: canvas, fit: .fill, caption: caption, position: .bottomRight, to: root)
        }
        t = Date()
        _ = try Composer.render(image: thumb, canvas: canvas, fit: .matte, caption: caption, position: .bottomRight, to: root)
        print("wallpaper matte render 3024x1964 cold: \(ms(t)) ms")
        try avg("wallpaper matte render 3024x1964 warm", iterations: 3) {
            _ = try Composer.render(image: thumb, canvas: canvas, fit: .matte, caption: caption, position: .bottomRight, to: root)
        }
        // A cache-miss measurement without cold-start noise: static texture tables are already warm, while rotating
        // several differently coloured paintings keeps the strictly bounded wall cache from reusing the same bitmap.
        var paletteImages: [CGImage] = []
        for (red, green, blue) in [(0.75, 0.15, 0.10), (0.08, 0.42, 0.18), (0.35, 0.12, 0.55), (0.55, 0.32, 0.10)] {
            guard let c = CGContext(data: nil, width: 1024, height: 768, bitsPerComponent: 8, bytesPerRow: 1024 * 4,
                                    space: color, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue) else { continue }
            c.setFillColor(CGColor(red: red, green: green, blue: blue, alpha: 1)); c.fill(CGRect(x: 0, y: 0, width: 1024, height: 768))
            if let img = c.makeImage() { paletteImages.append(img) }
        }
        var missIndex = 0
        try avg("wallpaper matte render 3024x1964 cache-miss", iterations: 4) {
            missIndex += 1
            let img = paletteImages.isEmpty ? thumb : paletteImages[missIndex % paletteImages.count]
            _ = try Composer.render(image: img, canvas: canvas, fit: .matte, caption: caption, position: .bottomRight, to: root)
        }
        try avg("wallpaper matte render cache-miss, lighting off", iterations: 4) {
            missIndex += 1
            let img = paletteImages.isEmpty ? thumb : paletteImages[missIndex % paletteImages.count]
            _ = try Composer.render(image: img, canvas: canvas, fit: .matte, lighting: .off, caption: caption, position: .bottomRight, to: root)
        }
        try avg("wallpaper matte render cache-miss, no lighting/caption", iterations: 4) {
            missIndex += 1
            let img = paletteImages.isEmpty ? thumb : paletteImages[missIndex % paletteImages.count]
            _ = try Composer.render(image: img, canvas: canvas, fit: .matte, lighting: .off, caption: nil, position: .off, to: root)
        }
        try avg("wallpaper matte render, lighting off", iterations: 3) {
            _ = try Composer.render(image: thumb, canvas: canvas, fit: .matte, lighting: .off, caption: caption, position: .bottomRight, to: root)
        }
        try avg("wallpaper matte render, no caption", iterations: 3) {
            _ = try Composer.render(image: thumb, canvas: canvas, fit: .matte, caption: nil, position: .off, to: root)
        }
        try avg("wallpaper matte base (lighting off, no caption)", iterations: 3) {
            _ = try Composer.render(image: thumb, canvas: canvas, fit: .matte, lighting: .off, caption: nil, position: .off, to: root)
        }
    } catch {
        print("perf benchmark failed: \(error.localizedDescription)")
        exit(1)
    }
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
