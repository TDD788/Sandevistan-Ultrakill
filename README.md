# Sandevistan for ULTRAKILL

A BepInEx 5 / Harmony mod that adds a Sandevistan-style time manipulation effect to ULTRAKILL: the world slows down, the player keeps a separate movement clock, selected enemies receive their own Sandevistan, and the activation can trigger a rare cyberpsychosis event.

> **Status:** source compiles with 0 errors and 0 warnings. Runtime behavior has been partially verified in game; the remaining validation items are listed in [Verification](#verification). This repository does not redistribute any ULTRAKILL, BepInEx or Thorn assembly.

## Features

### Time control
- Independent world and player temporal ratios. The world can run at 1% while the player keeps a configurable 40–100% movement clock.
- Player physics keeps ULTRAKILL's own values. The mod converts the player's rigidbody between the slowed physics clock and the player's logical clock, including gravity and `AddForce`/`AddTorque` calls by `ForceMode`.
- Weapons, punches, firing, charges, reloads and the whiplash hook run on a dedicated real-time 1.0 clock, independent of the player ratio and cyberpsychosis.

### Enemies
- Each enemy receives **one** OS-entropy roll when it spawns. The default chance is **10%** and the result is stored for that enemy's lifetime; activating or deactivating Sandevistan never rerolls it.
- Every designated enemy alive when Sandevistan activates is boosted, and enemies that spawn during the effect are boosted after initialization.
- Boosted enemies use the player's clock, including AI, coroutines, `Invoke`, `TimeSince`, animation and compatible rigidbodies. Their projectiles inherit the boost, tint and a magenta/purple/red trail.
- During cyberpsychosis, designated enemies use half of the player's rate.

### Cyberpsychosis
- Default activation chance: **5%**.
- The cyberpsychosis track does not loop. The player dies when the `AudioSource` finishes naturally, not when an independent timer expires.
- Pauses are not treated as completion. The configured `DurationSeconds` is only a fallback when the audio clip is missing.
- The event forces death even with Invincibility or assists enabled for the duration of the killing call.

### Afterimages, camera and HUD
- Player afterimage trail with configurable sampling, lifetime, count, spacing, opacity, brightness, fade curve, four-color gradient, manual offset, rotation and scale.
- Camera-space temporal filter, world ambient tint, activation flash and optional FOV pulse.
- Compact energy HUD with configurable accent color.
- Visual quality presets: low, balanced and high.

### Clash
- Native `PlatformerMovement` support for the local Clash actor: movement clock, forces, `Spin`, `Slam`, animation and cyberpsychosis death.
- No network synchronization is implemented. `NetworkPlayer` and remote rigs are not modified.

## Requirements

### Runtime
- ULTRAKILL with BepInEx 5.4.x.
- **Thorn Core 0.5.0** (`end_4-Thorn_Core`, GUID `com.github.end-4.thornClient`). It is a hard dependency: the plugin does not load without it. The full Thorn visual module package is not required.
- Configgy is optional. If installed, it builds its menu from the same BepInEx entries.

### Build
- .NET SDK 10 (the project targets `netstandard2.1` with `LangVersion 14`).
- The ULTRAKILL managed assemblies from your own installation.
- `BepInEx.dll` and `0Harmony.dll` from `BepInEx/core`.
- `ThornClient.dll` from your Thorn Core installation.

The repository intentionally does **not** include any game, BepInEx or Thorn assembly. See [reference/README.md](reference/README.md).

## Build

### Linux
```bash
GAME_ROOT=/path/to/ULTRAKILL ./build.sh
```

Install the result directly into the same profile:
```bash
GAME_ROOT=/path/to/ULTRAKILL INSTALL=1 ./build.sh
```

Useful overrides: `MANAGED`, `BEPINEX_CORE`, `THORN_CORE_DIR`, `THORN_CLIENT_DLL`, `OUTPUT_ROOT`, `PLUGIN_DIR`, `DOTNET`.

### Windows
```powershell
.\build.ps1 `
  -GameManagedDirectory "C:\path\to\ULTRAKILL\ULTRAKILL_Data\Managed" `
  -BepInExCoreDirectory "C:\path\to\ULTRAKILL\BepInEx\core"
```

If Thorn Core is in a non-standard location:
```powershell
.\build.ps1 `
  -GameManagedDirectory "C:\path\to\ULTRAKILL\ULTRAKILL_Data\Managed" `
  -BepInExCoreDirectory "C:\path\to\ULTRAKILL\BepInEx\core" `
  -ThornCoreDirectory "C:\path\to\BepInEx\plugins\end_4-Thorn_Core\Thorn_Core"
```

Output: `source/bin/Release/netstandard2.1/Sandevistan.dll`.

## Install

1. Install BepInEx for ULTRAKILL.
2. Install **Thorn Core 0.5.0** in the same profile. Keep `ThornClient.dll` in its own folder; do not copy it into the Sandevistan folder.
3. Copy `Sandevistan.dll` and the four WAV files (`sandevistan_start.wav`, `sandevistan_active.wav`, `sandevistan_end.wav`, `cyberpsichosis.wav`) to `BepInEx/plugins/Sandevistan/`. The plugin reads the audio from that folder at startup; the DLL does not contain audio.
4. Configgy is optional.
5. Make sure no other `Sandevistan.dll` exists in another plugin folder.

## Configuration

The BepInEx file is `BepInEx/config/com.example.ultrakill.sandevistan.cfg`. The same entries are exposed in Thorn and, optionally, Configgy. The plugin GUID `com.example.ultrakill.sandevistan` is intentionally kept so existing configuration files keep working.

| Section | Key | Default | Notes |
|---|---|---|---|
| Controls | `ToggleKey` | `Y` | Activation key |
| Time | `EnemyWorldRatio` | `0.01` | World speed, 1–90% |
| Time | `PlayerSpeedRatio` | `0.95` | Player clock, 40–100% |
| Energy | `CapacitySeconds` | `6` | Maximum activation time |
| Energy | `RechargeSeconds` | `8` | Full recharge time |
| Enemies | `SandevistanEnabled` | `true` | Enable enemy designation |
| Enemies | `SandevistanChance` | `0.10` | One roll per enemy at spawn |
| Cyberpsychosis | `Enabled` | `true` | Enable the event |
| Cyberpsychosis | `Chance` | `0.05` | Probability per activation |
| Cyberpsychosis | `PlayerSpeedRatio` | `1.15` | Player clock during the event |
| Cyberpsychosis | `DurationSeconds` | `262` | Fallback only when the clip is missing |
| Trail | `Enabled` | `true` | Player afterimages |
| Trail | `SampleInterval` | `0.03` | Seconds between samples |
| Trail | `AfterimageLifetime` | `0.5` | Seconds per copy |
| Trail | `AfterimageCount` | `40` | Maximum simultaneous copies |
| Trail | `AfterimageScale` | `1` | 1 is calibrated; above 1 expands quadratically |
| Audio | `Volume` | `0.8` | Activation, loop and deactivation sounds |
| Camera | `SandevistanFov` | `2` | Degrees, 0 disables |
| Performance | `Quality` | `2` | 1 low, 2 balanced, 3 high |
| Debug | `DebugLog` | `false` | Diagnostic logging |

Color values accept `#RRGGBB`. An invalid value falls back to that effect's default color.

## Compatibility

- **Source-movement-ultrakill (bhop):** while Sandevistan is active, the mod temporarily disables that mod's `ModEnabled` entry and restores the previous value when Sandevistan deactivates, the scene changes or the plugin shuts down. Both mods write the player's rigidbody velocity, so running them at the same time would reintroduce an already-scaled velocity.
- **Polarite / network play:** not supported. The mod does not synchronize remote players and does not modify `NetworkPlayer`.
- **Configgy:** optional; reads and writes the same BepInEx entries.
- **Thorn:** required at runtime and at compile time.

## Verification

Verified:
- `dotnet build` completes with 0 errors and 0 warnings.
- The installed DLL is compared byte-for-byte with the build output.
- Offline Harmony harness: `PlatformerMovement.Update`, `FixedUpdate`, `Spin` and `Slam` patch successfully.
- Source scan contains no removed dorsal-model types or GLB loader references.

Still requires in-game validation:
- Afterimage alignment, weapon alignment and trail scale.
- Enemy trail width and position on every enemy model.
- Cyberpsychosis natural audio completion and death.
- Clash gameplay and camera behavior.

Compilation and installation do not prove runtime behavior. Treat the list above as the current verification boundary.

## Project layout

```text
assets/                 Source WAV files distributed next to the DLL (Git LFS)
install/                Player-facing installation notes
reference/              How to supply your own game assemblies
Scripts/                Optional diagnostic scripts
source/                 C# plugin sources and Sandevistan.csproj
build.sh                Linux build (and optional install)
build.ps1               Windows build
CHANGELOG.md            Version history
THIRD_PARTY.md          Third-party notices
```

## License

Source code: MIT. See [LICENSE](LICENSE).

ULTRAKILL, BepInEx, HarmonyX and Thorn Core are not distributed here and remain under their own terms. Audio and other assets are covered in [THIRD_PARTY.md](THIRD_PARTY.md).

## Español

[Leer en español](README.es.md)
