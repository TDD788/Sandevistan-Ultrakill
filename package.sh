#!/usr/bin/env bash
set -Eeuo pipefail

# Sandevistan - Thunderstore package
#
# Builds out/Sandevistan-<version>.zip with the Thunderstore layout:
#   manifest.json
#   icon.png
#   README.md
#   CHANGELOG.md
#   plugins/Sandevistan/Sandevistan.dll
#   plugins/Sandevistan/*.wav
#
# The plugin assembly must exist first (run ./build.sh or ./build.sh PACKAGE=0).

PROJECT_ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
VERSION="$(sed -n 's/.*PluginVersion = "\([0-9][0-9.]*\)".*/\1/p' "$PROJECT_ROOT/source/UltrakillSandevistan/SandevistanPlugin.cs" | head -1)"
[[ -n "$VERSION" ]] || { echo "[ERROR] Could not read PluginVersion." >&2; exit 1; }

ASSEMBLY="${ASSEMBLY:-"$PROJECT_ROOT/source/bin/Release/netstandard2.1/Sandevistan.dll"}"
[[ -f "$ASSEMBLY" ]] || { echo "[ERROR] Missing $ASSEMBLY. Run ./build.sh first." >&2; exit 1; }

STAGE="$PROJECT_ROOT/out/thunderstore"
OUT_ZIP="$PROJECT_ROOT/out/Sandevistan-$VERSION.zip"

rm -rf "$STAGE"
mkdir -p "$STAGE/plugins/Sandevistan"
cp "$PROJECT_ROOT/manifest.json" "$PROJECT_ROOT/icon.png" "$PROJECT_ROOT/README.md" "$PROJECT_ROOT/CHANGELOG.md" "$STAGE/"
cp "$ASSEMBLY" "$STAGE/plugins/Sandevistan/Sandevistan.dll"
cp "$PROJECT_ROOT"/assets/sandevistan_start.wav "$PROJECT_ROOT"/assets/sandevistan_active.wav "$PROJECT_ROOT"/assets/sandevistan_end.wav "$PROJECT_ROOT"/assets/cyberpsichosis.wav "$STAGE/plugins/Sandevistan/"

# Keep the manifest version in sync with the assembly.
manifest_version="$(python3 -c "import json,sys; print(json.load(open('$PROJECT_ROOT/manifest.json'))['version_number'])")"
[[ "$manifest_version" == "$VERSION" ]] || { echo "[ERROR] manifest.json version ($manifest_version) != PluginVersion ($VERSION)." >&2; exit 1; }

mkdir -p "$PROJECT_ROOT/out"
rm -f "$OUT_ZIP"
python3 - "$STAGE" "$OUT_ZIP" <<'PY'
import os, sys, zipfile
stage, out = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for root, _dirs, files in os.walk(stage):
        for name in sorted(files):
            path = os.path.join(root, name)
            z.write(path, os.path.relpath(path, stage))
PY

echo "[OK] Thunderstore package: $OUT_ZIP"
python3 - "$OUT_ZIP" <<'PY'
import sys, zipfile
with zipfile.ZipFile(sys.argv[1]) as z:
    for info in z.infolist():
        print(f"  {info.file_size:>10}  {info.filename}")
PY
