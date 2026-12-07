import CryptoKit
import Foundation

/// The decoded copy macOS keeps of every picture that was ever a wallpaper: an uncompressed BMP, about 25 MB for a 4K
/// screen, which macOS does not remove when the picture is replaced or deleted. Its file name is
/// "<sha256 of the picture's path>-<width>-<height>-0-<modification time>.bmp".
///
/// Reusing file names does not help: macOS then keeps showing the old picture from memory, and once it does read the
/// new one it stores another copy. So every render gets a fresh name (see Composer) and the copies of replaced renders
/// are removed here. The folder belongs to another app's container, so this needs Full Disk Access; without it the
/// paths are remembered and removed after the user grants it.
public enum SystemWallpaperCache {
    public static let directory = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent(
        "Library/Containers/com.apple.wallpaper.agent/Data/Library/Caches/com.apple.wallpaper.caches/extension-com.apple.wallpaper.extension.image")

    /// Paths of deleted renders whose copies are still to be removed, one per line.
    static let pendingFile = Wallpaper.renderDirectory.deletingLastPathComponent().appendingPathComponent("stale-renders.txt")

    /// Bytes on disk, or nil when the app may not look inside.
    public static func size() -> Int64? {
        guard let files = entries() else { return nil }
        return files.reduce(0) { $0 + Int64((try? $1.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0) }
    }

    /// Copies macOS holds of the picture at `path` (one per screen size it was shown at).
    public static func copies(of path: String) -> [URL]? {
        let key = key(path)
        return entries()?.filter { $0.lastPathComponent.hasPrefix(key) }
    }

    /// Removes the copies of these deleted renders, and of any left over from when the app had no access.
    public static func forget(_ paths: [String]) {
        let pending = ((try? String(contentsOf: pendingFile, encoding: .utf8)) ?? "").split(separator: "\n").map(String.init) + paths
        guard !pending.isEmpty else { return }
        guard let files = entries() else {
            try? pending.joined(separator: "\n").write(to: pendingFile, atomically: true, encoding: .utf8)
            return
        }
        let keys = Set(pending.map(key))
        for f in files where keys.contains(String(f.lastPathComponent.prefix(64))) { try? FileManager.default.removeItem(at: f) }
        try? FileManager.default.removeItem(at: pendingFile)
    }

    private static func key(_ path: String) -> String {
        SHA256.hash(data: Data(path.utf8)).map { String(format: "%02x", $0) }.joined()
    }

    private static func entries() -> [URL]? {
        do {
            return try FileManager.default.contentsOfDirectory(at: directory, includingPropertiesForKeys: [.fileSizeKey])
        } catch CocoaError.fileReadNoSuchFile {
            return []
        } catch {
            return nil
        }
    }
}
