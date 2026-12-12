#!/bin/zsh
# Builds EnWallPaper.app into ./build (release, ad-hoc signed).
# Usage: scripts/build-app.sh [--install] [--public]
#   --public  build without the git-ignored local sources (Sources/WallCore/Local/) and zip it for a GitHub release
set -euo pipefail
cd "$(dirname "$0")/.."

INSTALL=0; PUBLIC=0
for a in "$@"; do
    case "$a" in --install) INSTALL=1 ;; --public) PUBLIC=1 ;; *) echo "unknown option $a"; exit 2 ;; esac
done
# Universal binary: each architecture is compiled on its own --triple (works with only Command Line Tools
# installed; no Xcode needed), then lipo merges the two slices.
TRIPLES=(arm64-apple-macosx14.0 x86_64-apple-macosx14.0)
BASE=.build
if (( PUBLIC )); then
    export ENWALLPAPER_PUBLIC=1
    BASE=.build-public   # its own build folder, so the local and public builds never share objects
fi
for triple in "${TRIPLES[@]}"; do
    swift build -c release --triple "$triple" --product EnWallPaper --build-path "$BASE-$triple"
    swift build -c release --triple "$triple" --product wallart --build-path "$BASE-$triple"
done
BINS=(); HELPERS=()
for triple in "${TRIPLES[@]}"; do
    BINPATH="$(swift build -c release --triple "$triple" --product EnWallPaper --build-path "$BASE-$triple" --show-bin-path)"
    BINS+=("$BINPATH/EnWallPaper")
    HELPERS+=("$BINPATH/wallart")
done
UNIVERSAL="$BASE-universal/EnWallPaper"
mkdir -p "$(dirname "$UNIVERSAL")"
lipo -create "${BINS[@]}" -output "$UNIVERSAL"
lipo -create "${HELPERS[@]}" -output "$BASE-universal/wallart"
BIN="$UNIVERSAL"

APP=build/EnWallPaper.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$APP/Contents/Helpers"
cp "$BIN" "$APP/Contents/MacOS/EnWallPaper"
# wallart: the catalogue CLI for AI assistants, at a fixed documented path inside the bundle.
cp "$BASE-universal/wallart" "$APP/Contents/Helpers/wallart"
[[ -f Resources/AppIcon.icns ]] && cp Resources/AppIcon.icns "$APP/Contents/Resources/"
cp -R Resources/Previews "$APP/Contents/Resources/"   # pre-rendered walls and lights for the settings previews
mkdir -p "$APP/Contents/Resources/Atmospheres"
for wall in Sources/WallCore/Resources/Atmospheres/*.jpg; do
    [[ "${wall:t}" == ts-* ]] || cp "$wall" "$APP/Contents/Resources/Atmospheres/"
done
cp Sources/WallCore/Resources/masterpieces.json "$APP/Contents/Resources/"
# Local builds also carry the owner's extra catalogues kept beside the local sources.
if (( ! PUBLIC )); then
    for f in Sources/WallCore/Local/*.json(N); do cp "$f" "$APP/Contents/Resources/"; done
fi

cat > "$APP/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleIdentifier</key><string>local.enwallpaper</string>
    <key>CFBundleName</key><string>EnWallPaper</string>
    <key>CFBundleDisplayName</key><string>EnWallPaper</string>
    <key>CFBundleExecutable</key><string>EnWallPaper</string>
    <key>CFBundleIconFile</key><string>AppIcon</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleShortVersionString</key><string>0.2.3</string>
    <key>CFBundleVersion</key><string>5</string>
    <key>LSMinimumSystemVersion</key><string>14.0</string>
    <key>LSApplicationCategoryType</key><string>public.app-category.lifestyle</string>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST

codesign --force --sign - "$APP/Contents/Helpers/wallart"   # nested executables first, then the bundle
codesign --force --sign - "$APP"
echo "Built $APP"

if (( PUBLIC )); then
    scripts/check-public-app.zsh "$APP"
    VERSION=$(/usr/libexec/PlistBuddy -c "Print CFBundleShortVersionString" "$APP/Contents/Info.plist")
    (cd build && rm -f "EnWallPaper-$VERSION.zip" && ditto -c -k --keepParent EnWallPaper.app "EnWallPaper-$VERSION.zip")
    echo "Zipped build/EnWallPaper-$VERSION.zip"
fi

if (( INSTALL )); then
    rm -rf /Applications/EnWallPaper.app
    cp -R "$APP" /Applications/
    echo "Installed /Applications/EnWallPaper.app"
fi
