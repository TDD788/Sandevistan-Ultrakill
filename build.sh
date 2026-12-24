#!/usr/bin/env bash
set -Eeuo pipefail

# Sandevistan - Linux build
#
# Compiles the BepInEx plugin against a local ULTRAKILL installation.
# The game assemblies, BepInEx core and ThornClient.dll are NOT distributed
# with this repository; point the script at your own installation.
#
# Usage:
#   GAME_ROOT=/path/to/ULTRAKILL ./build.sh
#   GAME_ROOT=/path/to/ULTRAKILL INSTALL=1 ./build.sh
#
# Optional overrides:
#   MANAGED, BEPINEX_CORE, THORN_CORE_DIR, THORN_CLIENT_DLL,
#   OUTPUT_ROOT, PLUGIN_DIR, DOTNET

PROJECT_ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
ASSETS_DIR="$PROJECT_ROOT/assets"

GAME_ROOT="${GAME_ROOT:-}"
if [[ -z "$GAME_ROOT" ]]; then
    if [[ -d "$PROJECT_ROOT/../ULTRAKILL" ]]; then
        GAME_ROOT="$PROJECT_ROOT/../ULTRAKILL"
    else
        echo "[ERROR] Set GAME_ROOT to your ULTRAKILL installation." >&2
        exit 1
    fi
fi
[[ -d "$GAME_ROOT" ]] || { echo "[ERROR] GAME_ROOT not found: $GAME_ROOT" >&2; exit 1; }
GAME_ROOT="$(cd -- "$GAME_ROOT" && pwd)"

MANAGED="${MANAGED:-"$GAME_ROOT/ULTRAKILL_Data/Managed"}"
BEPINEX_CORE="${BEPINEX_CORE:-"$GAME_ROOT/BepInEx/core"}"
BEPINEX_ROOT="$(dirname -- "$BEPINEX_CORE")"
THORN_CORE_DIR="${THORN_CORE_DIR:-}"
THORN_CLIENT_DLL="${THORN_CLIENT_DLL:-}"

OUTPUT_ROOT="${OUTPUT_ROOT:-"$PROJECT_ROOT/source/bin"}"
TARGET_FRAMEWORK="netstandard2.1"
OUTPUT_DIR="$OUTPUT_ROOT/Release/$TARGET_FRAMEWORK"
ASSEMBLY="$OUTPUT_DIR/Sandevistan.dll"

# Installation is opt-in. Set INSTALL=1 to copy the build into BepInEx/plugins.
INSTALL="${INSTALL:-0}"
PLUGIN_DIR="${PLUGIN_DIR:-"$BEPINEX_ROOT/plugins/Sandevistan"}"

DOTNET="${DOTNET:-}"
if [[ -z "$DOTNET" ]]; then
    DOTNET="$(command -v dotnet || true)"
fi
[[ -n "$DOTNET" && -x "$DOTNET" ]] || { echo "[ERROR] .NET SDK not found. Set DOTNET=/path/to/dotnet." >&2; exit 1; }

die() { echo "[ERROR] $*" >&2; exit 1; }
info() { echo -e "\033[36m[INFO]\033[0m $*"; }
success() { echo -e "\033[32m[OK]\033[0m $*"; }
check_file() { [[ -f "$1" ]] || die "Missing required file: $1"; }

PYTHON="${PYTHON:-$(command -v python3 || true)}"
[[ -n "$PYTHON" && -x "$PYTHON" ]] || die "Python 3 is required for source and audio validation."
"$PYTHON" "$PROJECT_ROOT/Scripts/validate_release.py" --root "$PROJECT_ROOT"

[[ -d "$MANAGED" ]] || die "Game Managed directory not found: $MANAGED"
[[ -d "$BEPINEX_CORE" ]] || die "BepInEx core directory not found: $BEPINEX_CORE"
MANAGED="$(cd -- "$MANAGED" && pwd)"
BEPINEX_CORE="$(cd -- "$BEPINEX_CORE" && pwd)"
BEPINEX_ROOT="$(cd -- "$(dirname -- "$BEPINEX_CORE")" && pwd)"

# Thorn Core is a hard dependency of the plugin.
if [[ -z "$THORN_CLIENT_DLL" ]]; then
    if [[ -n "$THORN_CORE_DIR" ]]; then
        if [[ -f "$THORN_CORE_DIR" ]]; then
            THORN_CLIENT_DLL="$THORN_CORE_DIR"
        else
            THORN_CLIENT_DLL="$THORN_CORE_DIR/ThornClient.dll"
        fi
    else
        THORN_CLIENT_DLL="$BEPINEX_ROOT/plugins/end_4-Thorn_Core/Thorn_Core/ThornClient.dll"
    fi
fi
if [[ ! -f "$THORN_CLIENT_DLL" ]]; then
    THORN_CLIENT_DLL="$(find "$BEPINEX_ROOT/plugins" -type f -name ThornClient.dll -print -quit 2>/dev/null || true)"
fi
[[ -n "$THORN_CLIENT_DLL" && -f "$THORN_CLIENT_DLL" ]] || die "ThornClient.dll not found. Install Thorn Core or set THORN_CLIENT_DLL."
THORN_CLIENT_DLL="$(realpath -- "$THORN_CLIENT_DLL")"
THORN_CORE_DIR="$(dirname -- "$THORN_CLIENT_DLL")"

for assembly in \
    Assembly-CSharp.dll \
    UnityEngine.dll \
    UnityEngine.CoreModule.dll \
    UnityEngine.AIModule.dll \
    UnityEngine.PhysicsModule.dll \
    UnityEngine.AnimationModule.dll \
    UnityEngine.AudioModule.dll \
    UnityEngine.InputLegacyModule.dll \
    UnityEngine.IMGUIModule.dll \
    UnityEngine.ParticleSystemModule.dll \
    UnityEngine.TextRenderingModule.dll
do
    check_file "$MANAGED/$assembly"
done
check_file "$BEPINEX_CORE/BepInEx.dll"
check_file "$BEPINEX_CORE/0Harmony.dll"
check_file "$THORN_CLIENT_DLL"
check_file "$PROJECT_ROOT/source/Sandevistan.csproj"

mkdir -p "$OUTPUT_DIR"
info "Compiling Sandevistan with $DOTNET"
"$DOTNET" build "$PROJECT_ROOT/source/Sandevistan.csproj" \
    -c Release \
    -o "$OUTPUT_DIR" \
    -p:GameManagedDirectory="$MANAGED" \
    -p:BepInExCoreDirectory="$BEPINEX_CORE" \
    -p:ThornCoreDirectory="$THORN_CORE_DIR"

check_file "$ASSEMBLY"
success "Compilation produced $ASSEMBLY"
sha256sum "$ASSEMBLY"

if [[ "$INSTALL" == "1" ]]; then
    mkdir -p "$PLUGIN_DIR"
    install -m 0644 "$ASSEMBLY" "$PLUGIN_DIR/Sandevistan.dll"
    cmp --silent "$ASSEMBLY" "$PLUGIN_DIR/Sandevistan.dll" || die "Installed DLL differs from built DLL."

    for asset in sandevistan_start.wav sandevistan_active.wav sandevistan_end.wav cyberpsichosis.wav; do
        check_file "$ASSETS_DIR/$asset"
        install -m 0644 "$ASSETS_DIR/$asset" "$PLUGIN_DIR/$asset"
        cmp --silent "$ASSETS_DIR/$asset" "$PLUGIN_DIR/$asset" || die "Installed audio differs: $asset"
    done

    success "Installed and verified byte-identical DLL and audio assets: $PLUGIN_DIR"
else
    info "Build only. Copy Sandevistan.dll and the four WAV files from:"
    info "  $OUTPUT_DIR"
    info "  $ASSETS_DIR"
    info "to BepInEx/plugins/Sandevistan/ (or rerun with INSTALL=1)."
fi
