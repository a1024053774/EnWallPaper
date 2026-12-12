import Foundation
import ImageIO

/// Local, declarative v1 sections. One immutable catalogue per launch, shared by
/// browsing, historical redraws and the renderer. Never scan a Taylor Swift pack.
package struct LocalSection: Identifiable, Sendable {
    package static let directory = AlbumPack.directory.deletingLastPathComponent().appendingPathComponent("Sections")
    package static let catalog = scan(directory)
    package let id, title: String
    package let group: SourceGroup
    package let works: [Artwork]
    private let order: Int
    private let day, night: Scene

    struct Beam: Decodable, Equatable, Sendable {
        let x, y, rx, ry: CGFloat
        let color, blend: String
        let curve: [CGFloat]

        var valid: Bool {
            (0...1).contains(x) && (0...1).contains(y) && (0.01...2).contains(rx) && (0.01...2).contains(ry)
            && color.wholeMatch(of: #/#[A-Fa-f0-9]{6}/#) != nil && ["screen", "multiply"].contains(blend)
            && (2...16).contains(curve.count) && curve.last == 0 && curve.allSatisfy { (0...1).contains($0) }
        }
    }

    struct Scene: Sendable {
        let style: GalleryStyle
        let light: Lighting
        let finish: WallFinish
        let image: URL?
        let opacity: CGFloat
        let beams: [Beam]
    }

    private struct Manifest: Decodable {
        struct Picture: Decodable {
            let file, title: String
            let artist: String?
        }
        struct Look: Decodable {
            let style: GalleryStyle
            let light: Lighting
            let finish: String
            let wallpaper: String?
            let opacity: CGFloat?
            let beams: [Beam]?
        }
        let version, order: Int
        let title, group: String
        let pictures: [Picture]
        let day, night: Look
    }

    static func scan(_ root: URL) -> (sections: [Self], rejected: [String]) {
        var sections = [Self](), rejected = [String]()
        let fm = FileManager.default
        guard fm.fileExists(atPath: root.path) else { return ([], []) }
        do {
            guard try fm.attributesOfItem(atPath: root.path)[.type] as? FileAttributeType == .typeDirectory else {
                return ([], [root.lastPathComponent])
            }
            for folder in try fm.contentsOfDirectory(at: root, includingPropertiesForKeys: nil, options: .skipsHiddenFiles) {
                do { sections.append(try Self(folder)) }
                catch { rejected.append(folder.lastPathComponent) }
            }
        } catch { rejected.append(root.lastPathComponent) }
        return (sections.sorted { ($0.order, $0.id) < ($1.order, $1.id) }, rejected.sorted())
    }

    private init(_ folder: URL) throws {
        let bad = CocoaError(.fileReadCorruptFile)
        let fm = FileManager.default
        let slug = folder.lastPathComponent
        let url = folder.appendingPathComponent("section.json")
        guard slug.wholeMatch(of: #/[a-z][a-z0-9-]{0,39}/#) != nil,
              try fm.attributesOfItem(atPath: folder.path)[.type] as? FileAttributeType == .typeDirectory else { throw bad }
        let attrs = try fm.attributesOfItem(atPath: url.path)
        guard attrs[.type] as? FileAttributeType == .typeRegular,
              let size = attrs[.size] as? NSNumber, size.intValue <= 1048576 else { throw bad }
        let m = try JSONDecoder().decode(Manifest.self, from: Data(contentsOf: url))
        guard m.version == 1, let category = SourceGroup(rawValue: m.group), (0...999).contains(m.order),
              !m.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty, m.title.count <= 40,
              (1...500).contains(m.pictures.count), Set(m.pictures.map(\.file)).count == m.pictures.count else { throw bad }

        func file(_ name: String) throws -> URL {
            guard name.wholeMatch(of: #/[a-z0-9]+\.(jpg|jpeg|png)/#) != nil else { throw bad }
            let file = folder.appendingPathComponent(name)
            guard try fm.attributesOfItem(atPath: file.path)[.type] as? FileAttributeType == .typeRegular,
                  let source = CGImageSourceCreateWithURL(file as CFURL, nil),
                  let type = CGImageSourceGetType(source) as String?, ["public.jpeg", "public.png"].contains(type),
                  CGImageSourceCopyPropertiesAtIndex(source, 0, nil) != nil else { throw bad }
            return file
        }
        func scene(_ look: Manifest.Look, _ tone: WallTone) throws -> Scene {
            let beams = look.beams ?? []
            guard look.style.tone == tone, beams.count <= 8, beams.allSatisfy(\.valid) else { throw bad }
            let finish: WallFinish
            if look.finish == "wallpaper" {
                guard look.wallpaper != nil, let opacity = look.opacity, (0...1).contains(opacity) else { throw bad }
                finish = .original
            } else {
                guard let value = WallFinish(rawValue: look.finish), value != .recommended,
                      look.wallpaper == nil, look.opacity == nil else { throw bad }
                finish = value
            }
            return Scene(style: look.style, light: look.light, finish: finish, image: try look.wallpaper.map(file),
                         opacity: look.opacity ?? 0, beams: beams)
        }
        let key = "section:" + slug
        id = key
        title = m.title
        group = category
        order = m.order
        day = try scene(m.day, .light)
        night = try scene(m.night, .dark)
        works = try m.pictures.map { entry in
            guard !entry.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { throw bad }
            let image = try file(entry.file)
            return Artwork(id: key + ":" + entry.file, source: .local, title: entry.title,
                           artist: entry.artist, imageURL: image, thumbURL: image)
        }
    }

    /// Notes are editable while the app runs. Keep the manifest as the reset value.
    package func artworks() -> [Artwork] {
        let notes = LocalNotes.all()
        var list = works
        for i in list.indices {
            let note = notes[list[i].imageURL.path]
            note?.apply(to: &list[i])
        }
        return list
    }

    package static func section(of art: Artwork) -> Self? {
        guard art.id.hasPrefix("section:") else { return nil }
        return catalog.sections.first { art.id.hasPrefix($0.id + ":") }
    }

    func scene(_ tone: WallTone) -> Scene { tone == .light ? day : night }
    package func wallSample(for tone: WallTone) -> URL? { scene(tone).image }
}
