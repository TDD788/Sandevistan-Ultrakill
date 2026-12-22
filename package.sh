#!/usr/bin/env bash
set -Eeuo pipefail

# Sandevistan - validated Thunderstore package
#
# Default: validate source metadata, compile fresh without installing, then
# package exactly the required DLL, four WAV files, docs, icon and manifest.
# BUILD=0 explicitly packages an existing assembly instead.

PROJECT_ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
VALIDATOR="$PROJECT_ROOT/Scripts/validate_release.py"
BUILD="${BUILD:-1}"
OUTPUT_ROOT="${OUTPUT_ROOT:-$PROJECT_ROOT/source/bin}"
ASSEMBLY="${ASSEMBLY:-$OUTPUT_ROOT/Release/netstandard2.1/Sandevistan.dll}"

command -v python3 >/dev/null 2>&1 || { echo "[ERROR] python3 is required." >&2; exit 1; }
[[ -f "$VALIDATOR" ]] || { echo "[ERROR] Missing validator: $VALIDATOR" >&2; exit 1; }
python3 "$VALIDATOR" --root "$PROJECT_ROOT"

case "$BUILD" in
    1)
        INSTALL=0 "$PROJECT_ROOT/build.sh"
        ;;
    0)
        echo "[INFO] BUILD=0: using existing assembly $ASSEMBLY"
        ;;
    *)
        echo "[ERROR] BUILD must be 1 (fresh build) or 0 (existing assembly)." >&2
        exit 1
        ;;
esac

[[ -f "$ASSEMBLY" ]] || { echo "[ERROR] Missing assembly: $ASSEMBLY" >&2; exit 1; }
VERSION="$(python3 -c 'import json, sys; print(json.load(open(sys.argv[1], encoding="utf-8"))["version_number"])' "$PROJECT_ROOT/manifest.json")"
STAGE="$PROJECT_ROOT/out/thunderstore"
OUT_ZIP="$PROJECT_ROOT/out/Sandevistan-$VERSION.zip"

rm -rf "$STAGE"
mkdir -p "$STAGE/plugins/Sandevistan"
cp "$PROJECT_ROOT/manifest.json" "$PROJECT_ROOT/icon.png" "$PROJECT_ROOT/CHANGELOG.md" "$PROJECT_ROOT/THIRD_PARTY.md" "$STAGE/"
cp "$PROJECT_ROOT/README.thunderstore.md" "$STAGE/README.md"
cp "$ASSEMBLY" "$STAGE/plugins/Sandevistan/Sandevistan.dll"
for asset in sandevistan_start.wav sandevistan_active.wav sandevistan_end.wav cyberpsichosis.wav; do
    cp "$PROJECT_ROOT/assets/$asset" "$STAGE/plugins/Sandevistan/$asset"
done

rm -f "$OUT_ZIP"
python3 - "$STAGE" "$OUT_ZIP" <<'PY'
import os
import sys
import zipfile

stage, output = sys.argv[1:]
with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED) as archive:
    for current_root, directories, files in os.walk(stage):
        directories.sort()
        for name in sorted(files):
            path = os.path.join(current_root, name)
            archive.write(path, os.path.relpath(path, stage))
PY

python3 "$VALIDATOR" --zip "$OUT_ZIP"
echo "[OK] Thunderstore package: $OUT_ZIP"
python3 - "$OUT_ZIP" <<'PY'
import sys
import zipfile

with zipfile.ZipFile(sys.argv[1]) as archive:
    for info in archive.infolist():
        print(f"  {info.file_size:>10}  {info.filename}")
PY
