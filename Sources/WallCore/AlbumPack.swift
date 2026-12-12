import Foundation

/// Extensions live outside the app bundle so a normal update leaves them in place.
package enum AlbumPack {
    package static let directory = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        .appendingPathComponent("EnWallPaper/Extensions/TaylorSwift", isDirectory: true)
    static let asset = URL(string: "https://github.com/a1024053774/EnWallPaper/releases/download/v0.2.2/Taylor-Swift-Gallery.zip")!

    static func load(_ root: URL) throws -> [SwiftAlbum] {
        let albums = try JSONDecoder().decode([SwiftAlbum].self, from: Data(contentsOf: root.appendingPathComponent("albums.json")))
        guard albums.count == 16, Set(albums.map(\.id)).count == albums.count,
              albums.allSatisfy({ $0.id.range(of: "^[a-z0-9]+$", options: .regularExpression) != nil }) else {
            throw CocoaError(.fileReadCorruptFile)
        }
        return albums
    }

    package static func download() async throws {
        let (zip, response) = try await HTTP.download(from: asset)
        defer { try? FileManager.default.removeItem(at: zip) }
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw URLError(.badServerResponse) }
        try install(zip, at: directory)
    }

    package static func install(_ zip: URL, at target: URL) throws {
        try UpdateInstaller.validateAsset(zip: zip)
        let fm = FileManager.default
        let stage = target.deletingLastPathComponent().appendingPathComponent(UUID().uuidString)
        try fm.createDirectory(at: stage, withIntermediateDirectories: true)
        defer { try? fm.removeItem(at: stage) }
        try UpdateInstaller.run("/usr/bin/ditto", ["-x", "-k", zip.path, stage.path], allowOutput: false)
        for album in try load(stage) {
            for tone in [WallTone.light, .dark] {
                let url = stage.appendingPathComponent("Atmospheres/\(album.mural(for: tone)).jpg")
                _ = try ImageStore.cgImage(at: url, maxPixel: 32)
            }
        }
        try fm.moveItem(at: stage, to: target)
    }
}
