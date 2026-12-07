import AppKit
import WallCore

/// Changes the real wallpaper of one screen 12 times and checks what a user would see: the desktop shows every new
/// picture, the other screens keep theirs, and neither our renders nor macOS's copies of them pile up.
/// Needs Screen Recording and Full Disk Access for the terminal. The screen's wallpaper is put back at the end.
@MainActor
func desktopCheck() async -> Int {
    var bad = 0
    func check(_ ok: Bool, _ what: String) { print("   \(ok ? "✓" : "✗") \(what)"); if !ok { bad += 1 } }
    let fm = FileManager.default, ws = NSWorkspace.shared
    let screen = NSScreen.screens.last!, others = NSScreen.screens.dropLast()
    let target = Display.connected.last!
    let tmp = fm.temporaryDirectory.appendingPathComponent("wallcheck-desktop-\(UUID().uuidString)")
    try! fm.createDirectory(at: tmp, withIntermediateDirectories: true)
    defer { try? fm.removeItem(at: tmp) }
    let original = ws.desktopImageURL(for: screen)!
    let backup = tmp.appendingPathComponent("original")
    let hasBackup = (try? fm.copyItem(at: original, to: backup)) != nil     // pruning may remove it while other pictures are up
    let before = others.map { ws.desktopImageURL(for: $0) }
    func renders() -> [String] { ((try? fm.contentsOfDirectory(atPath: Wallpaper.renderDirectory.path)) ?? []).filter { $0.hasPrefix("wall-") } }
    let shownElsewhere = (Wallpaper.shownRenders() ?? []).intersection(renders())

    print("\(target.name): 12 wallpapers")
    var o = ApplyOptions(); o.position = .off
    var files: [URL] = [], wrong = 0
    for i in 0..<12 {
        let hue = CGFloat((i * 5) % 12) / 12
        let picture = tmp.appendingPathComponent("\(i).png")
        let ctx = CGContext(data: nil, width: 640, height: 400, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                            bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)!
        ctx.setFillColor(NSColor(colorSpace: .sRGB, hue: hue, saturation: 1, brightness: 0.8, alpha: 1).cgColor)
        ctx.fill(CGRect(x: 0, y: 0, width: 640, height: 400))
        try! NSBitmapImageRep(cgImage: ctx.makeImage()!).representation(using: .png, properties: [:])!.write(to: picture)
        do {
            files += try await Wallpaper.apply(Artwork(id: "check:\(i)", source: .local, title: "\(i)", imageURL: picture), options: o, to: [target.id]).files
        } catch { check(false, "apply: \(error.localizedDescription)") }
        try? await Task.sleep(for: .seconds(2.5))
        let seen = desktopHue(screen, tmp)
        let off = seen.map { min(abs($0 - hue), 1 - abs($0 - hue)) } ?? 1
        if off > 0.06 { wrong += 1; print("   picture \(i): want hue \(hue), desktop shows \(seen.map { "\($0)" } ?? "nothing readable")") }
    }
    check(wrong == 0, "the desktop showed each new picture (\(wrong) of 12 wrong)")
    check(files.count == 12, "one render per change, for the chosen screen only (\(files.count))")
    check(others.map { ws.desktopImageURL(for: $0) } == before, "the other \(others.count) screen(s) kept their wallpaper")
    let left = files.filter { fm.fileExists(atPath: $0.path) }.count
    check(left <= 6, "renders left of the 12: \(left)")
    check(shownElsewhere.isSubset(of: renders() + [original.lastPathComponent]), "renders other Spaces and screens show were kept (\(shownElsewhere.count))")
    if SystemWallpaperCache.size() == nil {
        check(false, "no access to macOS's wallpaper cache; run from a terminal with Full Disk Access")
    } else {
        let copies = files.reduce(0) { $0 + (SystemWallpaperCache.copies(of: $1.path)?.count ?? 0) }
        check((1...6).contains(copies), "macOS's copies left of the 12: \(copies)")
    }

    if hasBackup, !fm.fileExists(atPath: original.path) { try? fm.copyItem(at: backup, to: original) }
    try? ws.setDesktopImageURL(original, for: screen, options: [.imageScaling: NSImageScaling.scaleProportionallyUpOrDown.rawValue, .allowClipping: true])
    try? await Task.sleep(for: .seconds(2))
    check(ws.desktopImageURL(for: screen) == original, "put back \(original.lastPathComponent)")
    return bad
}

/// Hue at the middle of the wallpaper window itself, so windows in front do not matter.
@MainActor
private func desktopHue(_ screen: NSScreen, _ tmp: URL) -> CGFloat? {
    let id = screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as! CGDirectDisplayID
    let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
    guard let n = windows.first(where: {
        CGRect(dictionaryRepresentation: $0[kCGWindowBounds as String] as! CFDictionary) == CGDisplayBounds(id)
            && ($0[kCGWindowName as String] as? String ?? "").lowercased().contains("wallpaper")
    })?[kCGWindowNumber as String] as? Int else { return nil }
    let shot = tmp.appendingPathComponent("shot.png")
    let p = Process()
    p.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture")
    p.arguments = ["-x", "-o", "-l", "\(n)", shot.path]
    try? p.run(); p.waitUntilExit()
    guard let d = try? Data(contentsOf: shot), let r = NSBitmapImageRep(data: d) else { return nil }
    return r.colorAt(x: r.pixelsWide / 2, y: r.pixelsHigh / 2)?.usingColorSpace(.sRGB)?.hueComponent
}
