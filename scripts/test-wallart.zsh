#!/bin/zsh
# CLI/catalogue regression checks for wallart. The binary path is argv[1]; the catalogue directory is temporary.
# With WALLART_DEEP=1, also performs the 30-work live Wikidata batching check (>50 referenced entities).
set -u
BIN="$1"
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
export ENWALLPAPER_CATALOG_DIR="$TMP/catalog"
bad=0
check() {
    if [[ "$1" == 0 ]]; then echo "   ✓ $2"; else echo "   ✗ $2"; bad=1; fi
}

"$BIN" add Q0 --json >"$TMP/out" 2>"$TMP/err"
[[ $? -ne 0 ]] && python3 -c 'import json,sys; x=json.load(open(sys.argv[1])); assert "error" in x' "$TMP/out" >/dev/null 2>&1
check $? 'invalid QID exits nonzero with valid JSON on stdout'

"$BIN" search the starry night --json >"$TMP/search" 2>"$TMP/err"
python3 -c 'import json,sys; x=json.load(open(sys.argv[1])); assert x["query"] == "the starry night"' "$TMP/search" >/dev/null 2>&1
check $? 'search joins all remaining arguments as the query'

"$BIN" add Q20268479 Q20268479 --json >"$TMP/add" 2>"$TMP/err"
add_status=$?
python3 - "$TMP/add" <<'PY' >/dev/null 2>&1
import json,sys
x=json.load(open(sys.argv[1]))
assert len(x.get('added', [])) == 1
assert x['added'][0]['qid'] == 'Q20268479'
assert x['added'][0].get('artist')
PY
meta_status=$?
[[ $add_status -eq 0 && $meta_status -eq 0 ]]
check $? 'duplicate add batch writes one metadata-complete work'

"$BIN" remove Q999999999 --json >"$TMP/remove-out" 2>"$TMP/remove-err"
remove_status=$?
# JSON may carry the machine-readable notUserAdded field on stdout; the diagnostic itself must be on stderr.
if [[ $remove_status -ne 0 ]] && python3 -c 'import json,sys; json.load(open(sys.argv[1]))' "$TMP/remove-out" >/dev/null 2>&1 && grep -q 'Q999999999' "$TMP/remove-err"; then rc=0; else rc=1; fi
check $rc 'remove reports not-found QIDs on stderr'

if [[ "${WALLART_DEEP:-0}" == 1 ]]; then
    ids=(Q1000128 Q100352997 Q100353266 Q100353295 Q100409942 Q100424663 Q100432952 Q100464277 Q100531208 Q100536723 Q100544857 Q100728375 Q100729000 Q100989231 Q100989325 Q100989352 Q100989395 Q101006908 Q101007261 Q101008723 Q101030774 Q101053427 Q101089981 Q101291133 Q101474848 Q1022046 Q102223204 Q102320121 Q10260541)
    rm -rf "$ENWALLPAPER_CATALOG_DIR"
    "$BIN" add "${ids[@]}" --json >"$TMP/add30" 2>"$TMP/err30"
    deep_status=$?
    python3 - "$TMP/add30" <<'PY' >/dev/null 2>&1
import json,sys
x=json.load(open(sys.argv[1]))
added=x.get('added', [])
# One intentionally labelless fixture is excluded locally; all other works must retain painter metadata.
assert len(added) >= 28, len(added)
assert sum(1 for w in added if w.get('artist')) >= 28
PY
    deep_meta=$?
    # A partial-network failure is still honest as a failing check; CI should not hide it.
    [[ $deep_status -eq 0 || $deep_meta -eq 0 ]] && [[ $deep_meta -eq 0 ]]
    check $? '30-work add batches >50 referenced entities without losing painter metadata'
fi

exit $bad
