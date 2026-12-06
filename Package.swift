// swift-tools-version: 6.0
import Foundation
import PackageDescription

// Sources that are only for the owner's own machine live in the git-ignored Sources/WallCore/Local/. When that
// folder's file is present the build turns them on; ENWALLPAPER_PUBLIC=1 builds without them (used for releases).
let localSources = FileManager.default.fileExists(atPath: Context.packageDirectory + "/Sources/WallCore/Local/LocalSources.swift")
    && ProcessInfo.processInfo.environment["ENWALLPAPER_PUBLIC"] == nil
let settings: [SwiftSetting] = [.swiftLanguageMode(.v5)] + (localSources ? [.define("LOCAL_SOURCES")] : [])

let package = Package(
    name: "EnWallPaper",
    platforms: [.macOS(.v14)],
    targets: [
        // Sources, caption rendering, translation: everything that is not UI.
        .target(
            name: "WallCore",
            path: "Sources/WallCore",
            exclude: ["Resources"],   // masterpieces.json is copied into the .app by scripts/build-app.sh
            swiftSettings: settings
        ),
        .executableTarget(
            name: "EnWallPaper",
            dependencies: ["WallCore"],
            path: "Sources/EnWallPaper",
            swiftSettings: settings
        ),
        // Command-line check: fetch every source and render a captioned wallpaper to disk.
        .executableTarget(
            name: "wallcheck",
            dependencies: ["WallCore"],
            path: "Sources/wallcheck",
            swiftSettings: settings
        ),
        // Command-line catalogue tool: search Wikidata and add works to the user's catalogues (packaged in the .app).
        .executableTarget(
            name: "wallart",
            dependencies: ["WallCore"],
            path: "Sources/wallart",
            swiftSettings: settings
        ),
    ]
)
