import Foundation

/// Update metadata discovered from the project's GitHub Releases page. The checker deliberately reads the public
/// release page rather than api.github.com: the API's unauthenticated rate limit is shared by the machine's IP and is
/// easy to exhaust on a normal home or office network.
public struct AppUpdate: Equatable, Sendable {
    public var version: String
    public var tag: String
    public var pageURL: URL
    public var assetURL: URL?
    public init(version: String, tag: String, pageURL: URL, assetURL: URL?) {
        self.version = version; self.tag = tag; self.pageURL = pageURL; self.assetURL = assetURL
    }
}

public enum UpdateError: LocalizedError {
    case badReleasePage
    case badAsset(String)
    case invalidBundle(String)
    case notWritable(String)
    case translocated
    case installerFailed(String)

    public var errorDescription: String? {
        switch self {
        case .badReleasePage: return "Could not read the GitHub release page"
        case .badAsset(let s): return "The update download is invalid: \(s)"
        case .invalidBundle(let s): return "The update bundle is invalid: \(s)"
        case .notWritable(let s): return "No permission to replace \(s)"
        case .translocated: return "The app is running from macOS App Translocation; move it to Applications before updating"
        case .installerFailed(let s): return "Update installation failed: \(s)"
        }
    }
}

public enum UpdateCatalog {
    public static let repository = "a1024053774/EnWallPaper"
    public static let assetPrefix = "EnWallPaper-"
    public static let maximumAssetBytes: Int64 = 512 << 20

    private static let releases = "https://github.com/\(repository)/releases"

    /// Numeric dotted versions, with a leading "v" tolerated. Prerelease/build suffixes are ignored for comparison;
    /// releases for this app are expected to be plain versions such as 0.2.0.
    public static func versionComponents(_ raw: String) -> [Int]? {
        var s = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if s.lowercased().hasPrefix("v") { s.removeFirst() }
        for marker in ["-", "+"] { if let i = s.firstIndex(of: marker.first!) { s = String(s[..<i]) } }
        let parts = s.split(separator: ".", omittingEmptySubsequences: false)
        guard !parts.isEmpty, parts.allSatisfy({ !$0.isEmpty && $0.allSatisfy(\.isNumber) }) else { return nil }
        return parts.compactMap { Int($0) }
    }

    public static func compareVersions(_ a: String, _ b: String) -> ComparisonResult? {
        guard var x = versionComponents(a), var y = versionComponents(b) else { return nil }
        while x.count < y.count { x.append(0) }
        while y.count < x.count { y.append(0) }
        for (l, r) in zip(x, y) {
            if l < r { return .orderedAscending }
            if l > r { return .orderedDescending }
        }
        return .orderedSame
    }

    public static func version(fromTag tag: String) -> String? {
        guard let parts = versionComponents(tag) else { return nil }
        return parts.map(String.init).joined(separator: ".")
    }

    public static func tag(fromReleasePageURL url: URL) -> String? {
        let parts = url.pathComponents
        guard let i = parts.lastIndex(of: "tag"), i + 1 < parts.count else { return nil }
        return parts[i + 1].removingPercentEncoding ?? parts[i + 1]
    }

    /// Finds the release asset named `EnWallPaper-<version>.zip` in the HTML of the release page. GitHub emits
    /// relative links, but absolute links are accepted as well so the parser is not tied to one markup shape.
    public static func assetURL(inHTML html: String, version: String) -> URL? {
        let path = "/\(repository)/releases/download/v\(version)/\(assetPrefix)\(version).zip"
        let url = "https://github.com" + path
        guard html.contains("href=\"\(path)\"") || html.contains("href=\"\(url)\"") else { return nil }
        return URL(string: url)
    }

    // The repository-wide /latest redirect often points to a Windows release. Only inspect
    // GitHub's release sections, never links embedded in the release notes.
    package static func macVersions(inHTML html: String) -> [String] {
        let sections = html.components(separatedBy: #"<section id="release-"#).dropFirst()
        return sections.compactMap { section -> String? in
            guard let end = section.firstIndex(of: "\""), let close = section.range(of: "</section>"),
                  !section[..<close.lowerBound].contains(">Pre-release<") else { return nil }
            let tag = String(section[..<end])
            guard let version = version(fromTag: tag), tag == "v\(version)", version.contains(".") else { return nil }
            return version
        }.sorted { compareVersions($0, $1) == .orderedDescending }
    }

    public static func fetchLatest() async throws -> AppUpdate? {
        func page(_ url: URL) async throws -> String {
            let (data, response) = try await HTTP.data(for: URLRequest(url: url))
            guard let http = response as? HTTPURLResponse, http.statusCode == 200,
                  let html = String(data: data, encoding: .utf8) else { throw UpdateError.badReleasePage }
            return html
        }
        // GitHub loads the actual file links separately from the release list.
        for number in 1...2 {
            let html = try await page(URL(string: "\(releases)?page=\(number)")!)
            guard html.contains("data-release-anchor=") else {
                if number > 1 || html.contains("There aren’t any releases here") { return nil }
                throw UpdateError.badReleasePage
            }
            for version in macVersions(inHTML: html) {
                let tag = "v\(version)"
                let assets = try await page(URL(string: "\(releases)/expanded_assets/\(tag)")!)
                guard let asset = assetURL(inHTML: assets, version: version) else { continue }
                return AppUpdate(version: version, tag: tag, pageURL: URL(string: "\(releases)/tag/\(tag)")!, assetURL: asset)
            }
            if !html.contains("?page=\(number + 1)\"") { break }
        }
        return nil
    }
}

/// Validation and the small restart helper used for manual or automatic installation. This is intentionally not a
/// hot patcher: a running macOS binary cannot safely replace its own code. The helper waits for the app to quit,
/// swaps the validated bundle in, and opens it again.
public enum UpdateInstaller {
    public static func validate(app: URL, expectedVersion: String, bundleID: String) throws {
        let infoURL = app.appendingPathComponent("Contents/Info.plist")
        guard let data = try? Data(contentsOf: infoURL),
              let info = try? PropertyListSerialization.propertyList(from: data, format: nil) as? [String: Any] else {
            throw UpdateError.invalidBundle("missing Info.plist")
        }
        guard info["CFBundleIdentifier"] as? String == bundleID else { throw UpdateError.invalidBundle("bundle identifier does not match") }
        guard let actualVersion = info["CFBundleShortVersionString"] as? String,
              UpdateCatalog.compareVersions(actualVersion, expectedVersion) == .orderedSame else {
            throw UpdateError.invalidBundle("version does not match the release")
        }
        guard let exeName = info["CFBundleExecutable"] as? String else { throw UpdateError.invalidBundle("missing executable") }
        let executable = app.appendingPathComponent("Contents/MacOS/\(exeName)")
        guard FileManager.default.isExecutableFile(atPath: executable.path) else { throw UpdateError.invalidBundle("missing executable") }
        // EnWallPaper releases are universal. Rejecting a single-architecture archive here is kinder than installing an
        // update that one of the supported machines cannot launch.
        let archs = try output("/usr/bin/lipo", [executable.path, "-archs"]).split(whereSeparator: \.isWhitespace).map(String.init)
        guard archs.contains("x86_64"), archs.contains("arm64") || archs.contains("arm64e") else {
            throw UpdateError.invalidBundle("executable is not universal")
        }
        try run("/usr/bin/codesign", ["--verify", "--deep", "--strict", app.path], allowOutput: false)
    }

    public static func validateAsset(zip: URL) throws {
        let size = Int64((try? zip.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0)
        guard size > 0 else { throw UpdateError.badAsset("empty download") }
        guard size <= UpdateCatalog.maximumAssetBytes else { throw UpdateError.badAsset("larger than \(UpdateCatalog.maximumAssetBytes >> 20) MB") }
        // Archives are extracted before the bundle can be validated, so reject traversal entries up front.
        let entries = try output("/usr/bin/unzip", ["-Z1", zip.path]).split(whereSeparator: \.isNewline).map(String.init)
        for entry in entries where entry.hasPrefix("/") || entry.split(separator: "/").contains("..") {
            throw UpdateError.badAsset("archive contains an unsafe path")
        }
        // A symlink entry plus a later child path is another way to escape the extraction directory.
        for line in try output("/usr/bin/zipinfo", ["-l", zip.path]).split(whereSeparator: \.isNewline) where line.hasPrefix("l") {
            throw UpdateError.badAsset("archive contains a symbolic link")
        }
    }

    /// Unzips with Apple's ditto and returns the one .app at the top level of the archive.
    public static func unpack(zip: URL, into directory: URL) throws -> URL {
        try run("/usr/bin/ditto", ["-x", "-k", zip.path, directory.path], allowOutput: false)
        let apps = (try? FileManager.default.contentsOfDirectory(at: directory, includingPropertiesForKeys: nil))?
            .filter { $0.pathExtension == "app" } ?? []
        guard apps.count == 1, let app = apps.first else { throw UpdateError.badAsset("expected exactly one .app") }
        return app
    }

    public static func installableTarget(_ target: URL) throws {
        if target.path.contains("/AppTranslocation/") { throw UpdateError.translocated }
        let parent = target.deletingLastPathComponent().path
        // Replacing the bundle renames it within its parent; unlike editing it in place, that needs write permission
        // on the parent directory rather than on the possibly read-only bundle itself.
        guard FileManager.default.isWritableFile(atPath: parent) else {
            throw UpdateError.notWritable(target.path)
        }
    }

    /// Creates and starts a detached helper that performs the swap after the current process exits. The helper keeps
    /// a backup beside the target until the new copy has been opened, and restores it if copying fails.
    public static func install(validatedApp: URL, target: URL, openAfterInstall: Bool = true) throws {
        try installableTarget(target)
        let fm = FileManager.default
        let work = fm.temporaryDirectory.appendingPathComponent("EnWallPaper-update-\(UUID().uuidString)", isDirectory: true)
        try fm.createDirectory(at: work, withIntermediateDirectories: true)
        var started = false
        defer { if !started { try? fm.removeItem(at: work) } }
        let staged = work.appendingPathComponent("EnWallPaper.app")
        try fm.copyItem(at: validatedApp, to: staged)
        let backup = target.deletingLastPathComponent().appendingPathComponent(".EnWallPaper-backup-\(UUID().uuidString).app")
        let script = work.appendingPathComponent("install-update.zsh")
        let shell = """
        #!/bin/zsh
        set -u
        pid="$1"; target="$2"; source="$3"; backup="$4"; reopen="$5"
        trap 'rm -rf -- "$source"; rm -f -- "$0"; rmdir -- "${source:h}"' EXIT
        while kill -0 "$pid" 2>/dev/null; do sleep 0.2; done
        mv "$target" "$backup" || exit 1
        if ditto "$source" "$target"; then
            if [ "$reopen" = "0" ]; then
                rm -rf "$backup"
                exit 0
            fi
            if open "$target"; then
                rm -rf "$backup"
                exit 0
            fi
            rm -rf "$target"
        fi
        rm -rf "$target" 2>/dev/null || true
        mv "$backup" "$target" 2>/dev/null || true
        exit 1
        """
        try shell.write(to: script, atomically: true, encoding: .utf8)
        try fm.setAttributes([.posixPermissions: 0o755], ofItemAtPath: script.path)
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/zsh")
        p.arguments = [script.path, String(ProcessInfo.processInfo.processIdentifier), target.path, staged.path, backup.path, openAfterInstall ? "1" : "0"]
        // Inheriting a pipe keeps its reader waiting for EOF, which can prevent it
        // from reaping our process while the helper waits for that PID to disappear.
        p.standardInput = FileHandle.nullDevice
        p.standardOutput = FileHandle.nullDevice
        p.standardError = FileHandle.nullDevice
        try p.run()
        started = true
    }

    static func output(_ executable: String, _ arguments: [String]) throws -> String {
        let p = Process()
        let pipe = Pipe()
        p.executableURL = URL(fileURLWithPath: executable)
        p.arguments = arguments
        p.standardOutput = pipe
        p.standardError = FileHandle.nullDevice
        try p.run()
        let data = pipe.fileHandleForReading.readDataToEndOfFile()
        p.waitUntilExit()
        guard p.terminationStatus == 0 else { throw UpdateError.installerFailed("\(executable) exited \(p.terminationStatus)") }
        return String(data: data, encoding: .utf8) ?? ""
    }

    static func run(_ executable: String, _ arguments: [String], allowOutput: Bool) throws {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: executable)
        p.arguments = arguments
        if !allowOutput { p.standardOutput = FileHandle.nullDevice; p.standardError = FileHandle.nullDevice }
        try p.run()
        p.waitUntilExit()
        guard p.terminationStatus == 0 else { throw UpdateError.installerFailed("\(executable) exited \(p.terminationStatus)") }
    }
}
