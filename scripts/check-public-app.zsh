#!/bin/zsh
# Verifies that no Mach-O file in a public .app contains the owner's private LocalSource symbols.
# Checks every architecture of every Mach-O file without a nm|grep pipeline: under pipefail, grep's early
# exit can SIGPIPE nm and make the whole pipeline falsely succeed as a shell condition.
set -euo pipefail

if [[ $# -ne 1 ]]; then
    echo "usage: $0 /path/to/EnWallPaper.app" >&2
    exit 2
fi
APP="$1"
TMP=$(mktemp)
trap 'rm -f "$TMP"' EXIT
bad=0
while IFS= read -r -d '' f; do
    # nm errors on JSON, images and plist files; only successful Mach-O reads are inspected.
    if nm -arch all "$f" >"$TMP" 2>/dev/null; then
        if grep -q 'LocalSource' "$TMP"; then
            echo "public build contains LocalSource symbols: $f" >&2
            bad=1
        fi
    fi
done < <(find "$APP" -type f -print0)
exit "$bad"
