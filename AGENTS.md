# EnWallPaper agent notes

Native macOS wallpaper app, SwiftPM only (no `.xcodeproj`). Read `README.md` first; it describes the feature set.

## Build and verify

Use Command Line Tools or Xcode; do not require full Xcode:

```bash
swift build
scripts/build-app.sh --public
swift build --product wallcheck && .build/debug/wallcheck --layout
```

The packaged app is universal (arm64 + x86_64) with minimum system macOS 14. Validate release artifacts with:

```bash
lipo -info build/EnWallPaper.app/Contents/MacOS/EnWallPaper
vtool -show-build build/EnWallPaper.app/Contents/MacOS/EnWallPaper
```

`wallart` must also be present and signed at `build/EnWallPaper.app/Contents/Helpers/wallart`.

## Hard constraints

1. No SwiftUI macros: `@State`, `@Entry`, `#Preview`, `@Previewable`. Command Line Tools builds do not ship their plugin. Use `Box` + `@StateObject` in `Sources/EnWallPaper/Theme.swift`. Before delivery this command must print nothing:

   ```bash
   grep -rnE '@State\b|@Entry|#Preview|@Previewable' Sources
   ```

2. The owner has a git-ignored `Sources/WallCore/Local/LocalSources.swift` built with `LOCAL_SOURCES`. You cannot see or compile it. Keep every `#if LOCAL_SOURCES` block and do not change the public symbols it depends on: `SourceID` (including `privateArt` and `privateAI`), `Artwork.init`, `HTTP.json`, `HTTP.url`, `SourceError.badResponse`, `Masterpieces.catalogURLs`, and the access points in `Curator.swift` and `L10n.swift`. If a change truly requires one of those signatures, stop and explain in the PR instead of working around it. `scripts/build-app.sh --public` must keep passing its `LocalSource` check.

3. All interface strings go through `Sources/EnWallPaper/L10n.swift`, in Chinese and English.

4. Network requests keep the existing User-Agent and rate limiting (including `Retry-After` on HTTP 429). Do not add account/key-based sources and do not bundle third-party images.

5. Do not add third-party dependencies without prior owner approval in the PR.

6. Do not commit ignored output (`evidence/`, `wallcheck-out/`, `design/`, build products). Put validation artifacts in PR comments or attachments.

7. Do not touch `windows/` or `.github/workflows/windows.yml` from macOS branches.

## Validation expectations

Prefer end-to-end evidence over isolated tests. Keep reproducible commands and outputs. Do not weaken existing checks to make them pass; expected values must come from requirements or independent sources, not from the implementation being tested.
