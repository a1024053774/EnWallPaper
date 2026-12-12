import Foundation

/// Albums combine credited photographs, cover art and optional local files.
/// Artwork identifiers carry the album so history redraws keep their original setting.
package struct SwiftAlbum: Decodable, Identifiable, Sendable {
    package let id: String
    package let title: String
    let day, night: GalleryStyle
    let dayLight, nightLight: Lighting
    let archive: URL
    let photos: [URL]
    struct Photograph: Decodable, Sendable {
        let id, title, credit: String
        let image, thumb, page: URL
    }
    let cover: Photograph
    // The 0.2.2 pack format calls individually credited photographs “live”.
    let live: [Photograph]

    private static let installed = (try? AlbumPack.load(AlbumPack.directory)) ?? []
    package static var all: [SwiftAlbum] {
        // Do not initialize the lazy catalogue before the first explicit installation.
        guard FileManager.default.fileExists(atPath: AlbumPack.directory.path) else { return [] }
        return installed
    }

    package static func album(of art: Artwork) -> SwiftAlbum? {
        guard art.id.hasPrefix("ts:") else { return nil }
        return all.first { art.id.hasPrefix("ts:" + $0.id + ":") }
    }

    func mural(for tone: WallTone) -> String {
        "ts-" + id + (id == "1989tv" && tone == .dark ? "-night" : "")
    }

    package func wallSample(for tone: WallTone) -> URL? {
        AlbumPack.directory.appendingPathComponent("Atmospheres/\(mural(for: tone)).jpg")
    }

    package func artworks(folder: URL?) -> [Artwork] {
        let prefix = "ts:" + id + ":"
        let plates = id == "ttpd" ? live + [cover] : [cover] + live
        var works = plates.map { photo in
            Artwork(id: prefix + photo.id, source: photo.page.host == "commons.wikimedia.org" ? .wikimedia : .local, title: photo.title, artist: "Taylor Swift",
                    credit: photo.credit, imageURL: photo.image, thumbURL: photo.thumb, pageURL: photo.page)
        }
        works += photos.enumerated().map { index, url in
            Artwork(id: prefix + url.absoluteString, source: .local, title: title + " · " + String(format: "%02d", index + 1),
                    artist: "Taylor Swift", credit: "The Taylor Swift Archive", imageURL: url, thumbURL: url, pageURL: archive)
        }
        if let folder {
            works += Local.load(folders: [folder]).map { original in
                var item = original
                item.id = prefix + item.id
                return item
            }
        }
        return works
    }
}
