import Foundation
import CoreGraphics
import WallCore

/// Invariants for gallery hanging, over every picture shape × screen shape × label position:
/// 1. the label never overlaps the frame; 2. frame and label stay inside the wall between menu bar and Dock;
/// 3. the picture keeps a usable size (≥ 35% of the wall's height or width at the default size, proportionally less when
/// the 画作大小 setting is turned down).
func layoutCheck() -> Int {
    let screens: [(String, CGSize)] = [("16:10", .init(width: 1512, height: 982)), ("16:9", .init(width: 1920, height: 1080)),
                                       ("21:9", .init(width: 3440, height: 1440)), ("9:16", .init(width: 1080, height: 1920)),
                                       ("4:3", .init(width: 1024, height: 768))]
    let aspects: [CGFloat] = [0.5, 0.62, 0.75, 1, 1.33, 1.6, 2, 3]
    let surrounds: [Surround] = [.none, .uniform(0.06), .init(top: 0.16, left: 0.16, bottom: 0.2, right: 0.16)]
    let label = Hanger.LabelMetrics(width: 250, fullHeight: 230, compactHeight: 64)
    var failures = 0, cases = 0, compact = 0
    for (name, size) in screens {
        let wall = CGRect(x: 0, y: 70, width: size.width, height: size.height - 70 - 33)
        for a in aspects {
            for s in surrounds {
                // 0.86/0.84 is a typical recipe; 0.96 and 0.5 are the 画作大小 slider's extremes after clamping.
                for (mw, mh) in [(0.86, 0.84), (0.96, 0.96), (0.5, 0.5)] as [(CGFloat, CGFloat)] {
                for p in CaptionPosition.allCases {
                    cases += 1
                    let h = Hanger.hang(wall: wall, aspect: a, surround: s, maxWidth: mw, maxHeight: mh,
                                        label: label, position: p)
                    var problems: [String] = []
                    if let l = h.label, l.insetBy(dx: 0.5, dy: 0.5).intersects(h.outer) { problems.append("label overlaps frame") }
                    if !wall.insetBy(dx: -0.5, dy: -0.5).contains(h.outer) { problems.append("frame off wall") }
                    if let l = h.label, !wall.insetBy(dx: -0.5, dy: -0.5).contains(l) { problems.append("label off wall") }
                    let floor = 0.35 * min(1, mh / 0.84)   // 35% at the default size; a size the user turned down shrinks it in proportion
                    if h.picture.height < wall.height * floor && h.picture.width < wall.width * floor { problems.append("picture too small \(Int(h.picture.width))x\(Int(h.picture.height))") }
                    if (p == .off) != (h.label == nil) { problems.append("label presence wrong") }
                    if h.compactLabel { compact += 1 }
                    if !problems.isEmpty {
                        failures += 1
                        if failures <= 12 { print("   ✗ \(name) aspect=\(a) max=\(mw) pos=\(p.rawValue) surround=\(s.top): \(problems.joined(separator: ", "))") }
                    }
                }
                }
            }
        }
    }
    print("layout: \(cases) cases, \(failures) failed, \(compact) used compact label")
    return failures
}

/// Curator and era parsing against hand-written expectations (from the design table, not from the code's output).
func curatorCheck() -> Int {
    func art(_ artist: String?, _ date: String? = nil, movement: String? = nil, source: SourceID = .masterpieces) -> Artwork {
        Artwork(id: "t", source: source, title: "t", artist: artist, date: date, imageURL: URL(string: "https://x/y.jpg")!, movement: movement)
    }
    let cases: [(String, Artwork, GalleryStyle, Lighting)] = [
        ("Van Gogh → midnight + spot", art("Vincent van Gogh", "1889"), .midnight, .spot),
        ("Rembrandt → salon + lamp", art("Rembrandt", "1642"), .salon, .pictureLight),
        ("Hokusai → washi", art("Katsushika Hokusai", "c. 1831"), .washi, .wash),
        ("Mondrian → white cube", art("Piet Mondrian", "1930"), .whiteCube, .wash),
        ("Monet → floater", art("Claude Monet", "1899"), .floater, .wash),
        ("unknown baroque → salon", art("Anonymous", "1650", movement: "Baroque"), .salon, .pictureLight),
        ("unknown 16th c. → salon (era)", art(nil, "16th century"), .salon, .pictureLight),
        ("unknown 1925 → white cube (era)", art(nil, "ca. 1925"), .whiteCube, .wash),
        ("Bing photo → darkroom", art(nil, "2026-12-01", source: .bing), .darkroom, .spot),
    ]
    var failed = 0
    for (name, a, s, l) in cases {
        let p = Curator.recommend(a)
        if p.style != s || p.lighting != l { failed += 1; print("   ✗ \(name): got \(p.style)/\(p.lighting)") }
    }
    let years: [(String?, Int?)] = [("ca. 1528", 1528), ("1882–83", 1882), ("16th century", 1550), ("c. 1831", 1831), ("十七世纪", nil), ("17 世纪", 1650), (nil, nil), ("undated", nil)]
    for (t, y) in years where Era.year(from: t) != y { failed += 1; print("   ✗ year(\(t ?? "nil")) = \(String(describing: Era.year(from: t))), want \(String(describing: y))") }
    // Light/dark: whatever the pick, the wall shown must be of the Mac's tone, and a swap must change tone.
    var toneCases = 0
    for st in GalleryStyle.allCases {
        for t in WallTone.allCases {
            toneCases += 1
            if st.adapted(to: t).tone != t { failed += 1; print("   ✗ \(st).adapted(to: \(t)) = \(st.adapted(to: t))") }
        }
        toneCases += 1
        if st.counterpart.tone == st.tone { failed += 1; print("   ✗ counterpart of \(st) is \(st.counterpart), same tone") }
    }
    // Hand-written from the design: the gilt salon becomes gilt on linen in light mode, the black box a white cube.
    for (a, t, want) in [(GalleryStyle.salon, WallTone.light, GalleryStyle.linen), (.darkroom, .light, .whiteCube), (.washi, .dark, .slats), (.midnight, .dark, .midnight)] {
        toneCases += 1
        if a.adapted(to: t) != want { failed += 1; print("   ✗ \(a) in \(t) = \(a.adapted(to: t)), want \(want)") }
    }
    print("curator: \(cases.count + years.count + toneCases) cases, \(failed) failed")
    return failed
}
