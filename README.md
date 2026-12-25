# Sandevistan for ULTRAKILL

A BepInEx 5 / Harmony mod that adds separate world and player clocks. The world slows down, player movement uses a configurable rate, weapons run at real time, selected enemies receive a Sandevistan boost, and individual activations can trigger cyberpsychosis. Version **3.3.0**.

**Audiences:** this repository README covers development, packaging, and technical reference. [README.thunderstore.md](README.thunderstore.md) is the shorter player-facing document. `package.sh` puts `README.thunderstore.md` into the Thunderstore ZIP as `README.md`. [Spanish repository guide](README.es.md).

## Requirements

### Runtime

- ULTRAKILL with BepInEx **5.4.x**.
- **Thorn Core 0.5.0** (`end_4-Thorn_Core`, GUID `com.github.end-4.thornClient`) in the same profile. Thorn is a hard runtime and compile-time dependency; the full Thorn visual package is not required.
- **In-game menu (Y).** Configure every BepInEx entry without leaving the game.
- The four runtime WAV files are shipped separately, not embedded in `Sandevistan.dll`. They are Git LFS objects: run `git lfs pull` in a Git checkout before building; the validator rejects pointer stubs.
- **Unity FixedUpdate physics.** Sandevistan refuses to start or stops if another mod has taken control of time/physics simulation. In particular, disable The Timestopper's time control. Source-movement-ultrakill (bhop) is temporarily disabled while Sandevistan is active and restored afterward.
- No remote/multiplayer synchronization. Only the local `NewMovement` or `PlatformerMovement` actor is supported; `NetworkPlayer`, remote rigs, and Polarite are not.

### Build

- **.NET SDK 10**; project targets `netstandard2.1`, C# `LangVersion 14`.
- ULTRAKILL managed assemblies from the builder's own installation.
- `BepInEx.dll` and `0Harmony.dll` from `BepInEx/core`.
- `ThornClient.dll` from Thorn Core.
- Python 3 for `package.sh`; Bash on Linux or WSL for the provided packaging script.

Required references include `Assembly-CSharp.dll`, `UnityEngine.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.AIModule.dll`, `UnityEngine.PhysicsModule.dll`, `UnityEngine.AnimationModule.dll`, `UnityEngine.AudioModule.dll`, `UnityEngine.InputLegacyModule.dll`, `UnityEngine.IMGUIModule.dll`, `UnityEngine.ParticleSystemModule.dll`, and `UnityEngine.TextRenderingModule.dll`. No game, BepInEx, HarmonyX, or Thorn binary is checked into this project. See [reference/README.md](reference/README.md).

## What it implements

### Time, player, and armament

- `EnemyWorldRatio`: world speed while active, 0.01–0.9; default `0.01`.
- `PlayerSpeedRatio`: player logical movement clock, 0.4–1; default `0.95`.
- Player rigidbody velocity, gravity, `AddForce`/`AddTorque`, and `ForceMode` conversions are isolated between world and player clocks. ULTRAKILL's own physics values are retained; no extra jump-force, gravity, acceleration, or physics configuration is added. `NewMovementPatch` multipliers remain at vanilla `1`.
- Punches, weapons, firing, charges, reloads, `TimeSince`, `Invoke`, `WaitForSeconds`, and whiplash/HookArm paths have scoped armament timing at real-time **1.0**, independent of world, player, and cyberpsychosis ratios. Pause still stops time.
- Speedometer output reports logical player speed while physical velocity is converted.

### Enemies and projectiles

- One persistent designation roll per enemy at spawn, using OS entropy. `Enemies.EnemySandevistanEnabled = true`; `Enemies.SandevistanChance = 0.10`. The result is never rerolled on activation. Chance per enemy, not a global enemy limit.
- All designated living enemies are boosted on activation; designated enemies spawning during the effect are added after initialization. No requirement that only one enemy be boosted.
- Supported enemy AI, coroutines, `Invoke`, `TimeSince`, animation, `NavMeshAgent`, rigidbody/force, `ConfigureSpeed`, and `ApplySpeedModifiers` paths are adjusted. Projectiles inherit boost/tint and receive appropriate scoped timing.
- Boosted enemies use the player clock. During cyberpsychosis, `EnemyPlayerClockMultiplier = 0.5`. Special attack and movement corrections remain limited to verified methods; no generic blanket patch.
- Enemy real-pose afterimages are pooled per enemy. Capture occurs while Sandevistan is active, the renderer is visible, and motion is above threshold. Trail settings are shared, with per-enemy minimum interval `0.05 s`, bounded **4–64** snapshots, and lower cost than a full player pool.
- On scene change, Sandevistan inactive, or plugin shutdown, temporary boosts, tints, invokes, audio, time scale, physics, animation, source-bhop state, and afterimage state are restored/cleared where implemented.

### Cyberpsychosis

- `Cyberpsychosis.Enabled = true`; `Cyberpsychosis.Chance = 0.05` per activation.
- `Cyberpsychosis.CyberpsychosisPlayerSpeed = 1.15`, clamped to 0.4–2.0.
- `Cyberpsychosis.DurationSeconds = 262`, clamped 1–300, **only** when no audio clip exists. With `cyberpsichosis.wav`, actual audio-clip length is used.
- The `AudioSource` is not looped. The player dies on natural audio completion, not an independent timer. Pauses, `AudioListener.pause`, `Time.timeScale = 0`, and cyberpsychosis's own pause handling are not treated as completion. Activation sound is not doubled on top of cyberpsychosis audio.
- Once triggered, it cannot be toggled off. The killing call temporarily overrides Invincibility/assists, restores their prior values immediately, and if needed triggers death/state restoration directly. Ordinary `Explode(ignoreInvincible: true)` is used for Clash where applicable.
- Cyberpsychosis audio is `cyberpsichosis.wav`; activation, active-loop, and deactivation sounds are `sandevistan_start.wav`, `sandevistan_active.wav`, and `sandevistan_end.wav`. `Audio.Volume` controls volume.

### Afterimages, camera, HUD, and Clash

- Player real-pose afterimage pool. The default lifetime is 1.2 seconds (configurable up to 2 seconds), with 96 simultaneous snapshots by default. Configure `SampleInterval`, `AfterimageLifetime`, `AfterimageCount`, `AfterimageSpacing`, `AfterimageOpacity`, `Intensity`, `FadeExponent`, `AfterimageOffsetX/Y/Z`, `AfterimagePitch/Yaw/Roll`, `AfterimageScale`, `Color1..Color6`, `AfterimageFadeDistance`, and `VisualPreset`. Skinned parts use `BakeMesh(useScale: true)`; static meshes reuse shared meshes without reading vertex/normal arrays. No vertex CPU baking of source poses is required.
- `AfterimageScale` is linear: **1 = player size, 2 = double, 3 = triple**. Active ghosts are recycled on deactivation, not destroyed/globally scanned. Weapon/accessory restoration is scoped to player hierarchy.
- `Visuals.Enabled`, `Visuals.WorldEffects`, `Visuals.TemporalFilterEnabled`, `Visuals.TemporalFilterStrength`, `Visuals.TemporalFilterColor`, `Visuals.WorldAmbientColor`, `Visuals.ActivationFlashIntensity`, `Visuals.ActivationFlashColor`, `Visuals.GlitchEffects`, `Visuals.GlitchStrength`.
- `Visuals.GlitchEffects` (`true`) and `Visuals.GlitchStrength` (`0.6`): Cyberpunk: Edgerunners-style screen glitch while Sandevistan is active — static noise, shake and dropout frames. It ramps up as energy runs out (the "peak moment" before deactivation) and flashes at maximum right before cyberpsychosis death. Strength clamps to 0–1; `0` disables the glitch.
- `Camera.SandevistanFov` temporary FOV increase, 0–4, `0` disables. `Camera.AfterimageCameraClearance`. Temporal camera filter; ambient tint; activation/deactivation flash. Clash uses `PlatformerMovement.platformerCamera`, with `Camera.main` fallback.
- `Performance.Quality`: 1 low, 2 balanced, 3 high, 4 ultra; changes trail density/count only.
- `SandevistanEnergyHudModule`, a public Thorn `BoundedValueHudModule`, auto-discovered as **Sandevistan Energy**. Shows energy/countdown, active/recharging/cyberpsychosis, native Thorn positioning/style/color/client controls. Old OnGUI energy panel and `HUD.Enabled` / `HUD.AccentColor` are removed.
- **Clash:** local `PlatformerMovement` `Update`, `FixedUpdate`, `Spin`, `Slam`, jump/dodge and related supported movement paths, forces, animation, `TimeSince`, movement clock, FOV/filter, and cyberpsychosis death. No `NetworkPlayer`/remote rigs.
- Audio cleanup stops slide scrape, frictionless slide, and oil-slide sources when slide ends or Sandevistan ends, without stopping unrelated sounds.

## Install and packaged contents

The repository contains source; build outputs and proprietary references are not committed. For player installation, use [README.thunderstore.md](README.thunderstore.md). Manual destination:

```text
BepInEx/plugins/Sandevistan/
├── Sandevistan.dll
├── sandevistan_start.wav
├── sandevistan_active.wav
├── sandevistan_end.wav
└── cyberpsichosis.wav
```

Keep `ThornClient.dll` in Thorn Core's own directory. Remove duplicate `Sandevistan.dll` copies. Check `BepInEx/config/com.sadevgod.sandevistan.cfg`, plugin GUID `com.sadevgod.sandevistan`, plugin name `Sandevistan`, version `3.3.0`. The in-game menu edits all **61 BepInEx entries**. Thorn exposes **45 of 61** as native controls; the other 16 remain available in BepInEx configuration and the in-game menu. Thorn and the menu synchronize their changes through the same ConfigEntry values. Thorn module ID: `com.sadevgod.sandevistan.settings`. The generated `.cfg` has all keys, defaults, comments, and acceptable ranges.

The source build-time template is `source/UltrakillSandevistan/com.sadevgod.sandevistan.cfg`; it is not installed as runtime config. Defaults in the generated template come from `SandevistanPlugin`. Configuration values are clamped. Colors accept `#RRGGBB`; invalid colors use effect defaults. `ToggleKey` defaults to Unity `KeyCode.LeftShift`; `ConfigMenuKey` defaults to `KeyCode.Y`. `Audio` and `Cyberpsychosis` naming in this repository uses `Cyberpsychosis`, while the packaged audio filename retains `cyberpsichosis`.

### Migration from older versions

When the new `com.sadevgod.sandevistan.cfg` has no existing settings at startup, compatible values are imported from `com.example.ultrakill.sandevistan.cfg`; the old file is read-only and preserved. If the new file already exists, migration is skipped and no current values are overwritten. The old enemy and cyberpsychosis key names are mapped to their current names. Legacy `AfterimageScale` is converted from the old quadratic value with `newScale = oldScale² / 9` (old `3` becomes new `1`). Legacy `HUD.*` options no longer apply.

## Build

### Linux

```bash
GAME_ROOT=/path/to/ULTRAKILL ./build.sh
```

Optional install into the same profile:

```bash
GAME_ROOT=/path/to/ULTRAKILL INSTALL=1 ./build.sh
```

Output: `source/bin/Release/netstandard2.1/Sandevistan.dll`. Assets come from `assets/`. `INSTALL=1` copies and byte-compares DLL + four WAV files to `BepInEx/plugins/Sandevistan`; default `INSTALL=0` only builds. `GAME_ROOT` otherwise defaults to `../ULTRAKILL` when present. Overrides: `MANAGED`, `BEPINEX_CORE`, `THORN_CORE_DIR`, `THORN_CLIENT_DLL`, `OUTPUT_ROOT`, `PLUGIN_DIR`, `DOTNET`. Install destination defaults to `BepInEx/plugins/Sandevistan` under the BepInEx root, or `PLUGIN_DIR`.

### Windows

```powershell
.\build.ps1 `
  -GameManagedDirectory "C:\path\to\ULTRAKILL\ULTRAKILL_Data\Managed" `
  -BepInExCoreDirectory "C:\path\to\ULTRAKILL\BepInEx\core"
```

Optional Thorn location:

```powershell
.\build.ps1 `
  -GameManagedDirectory "C:\path\to\ULTRAKILL\ULTRAKILL_Data\Managed" `
  -BepInExCoreDirectory "C:\path\to\ULTRAKILL\BepInEx\core" `
  -ThornCoreDirectory "C:\path\to\BepInEx\plugins\end_4-Thorn_Core\Thorn_Core"
```

Output: `source/bin/Release/netstandard2.1/Sandevistan.dll`. `build.ps1` is build-only; it does not install or package. Copy `Sandevistan.dll` + four WAVs, or package on Linux/WSL. It resolves MSBuild-relative paths and checks all required game/BepInEx/Thorn references.

### Thunderstore ZIP

```bash
GAME_ROOT=/path/to/ULTRAKILL ./package.sh
```

`package.sh` validates source metadata, runs fresh `build.sh` with `INSTALL=0`, stages files, runs `Scripts/validate_release.py`, and writes `out/Sandevistan-3.3.0.zip`. It reads version from `manifest.json`. `BUILD=0` packages an existing assembly; `ASSEMBLY=/path/to/Sandevistan.dll` selects it explicitly. Default assembly is `$OUTPUT_ROOT/Release/netstandard2.1/Sandevistan.dll`, `OUTPUT_ROOT=source/bin`. There is no `PACKAGE=0`. With `BUILD=0`, GAME_ROOT is not needed for compilation. Python 3 is required.

ZIP root:

```text
manifest.json
icon.png
README.md                         <- README.thunderstore.md
CHANGELOG.md
THIRD_PARTY.md
plugins/Sandevistan/Sandevistan.dll
plugins/Sandevistan/sandevistan_start.wav
plugins/Sandevistan/sandevistan_active.wav
plugins/Sandevistan/sandevistan_end.wav
plugins/Sandevistan/cyberpsichosis.wav
```

Exactly ten files; no PDB, `.deps.json`, `.cfg`, proprietary assemblies, config templates, or unrelated assets. `manifest.json` dependencies include `BepInEx-BepInExPack-5.4.2100` and `end_4-Thorn_Core-0.5.0`. Source author `TDD788`; Thunderstore namespace `TDD788s`; package name `Sandevistan`; repository `https://github.com/TDD788/Sandevistan-Ultrakill`. **Last publication recorded by this repository:** `TDD788s-Sandevistan` version **2.38.1** at https://thunderstore.io/c/ultrakill/p/TDD788s/Sandevistan/. This does not establish that the current source version 3.3.0 has been published.

## Verification

Run source checks:

```bash
python3 Scripts/validate_release.py
git diff --check
```

Package checks:

```bash
python3 Scripts/validate_release.py --zip out/Sandevistan-3.3.0.zip
```

Release validator checks plugin/manifest version `3.3.0`, GUID `com.sadevgod.sandevistan`, source and player README presence, generated config template, `AfterimageScale` defaults/text, all BepInEx bindings against the config template, all Thorn controls against the sync maps, and the in-game slider ranges against AcceptableValueRange, Thorn registration/synchronization, the 16 settings without native Thorn controls, required audio, required package documents, Windows references, external audio (no `EmbeddedResource`), old-config absence, exact ZIP layout, duplicate names, CRC, and forbidden PDB/`.deps.json`/`.cfg` files. `package.sh` itself checks packaging references.

**Compilation, installation, packaging, static checks, and offline harnesses do not prove in-game runtime behavior.** Runtime verification still required: afterimage pose and weapon/accessory placement; 1×/2×/3× scale; player and enemy trails; coin/beam timing; enemy AI/speed/projectiles; enemy trail placement; slide cleanup; natural cyberpsychosis audio completion/death; Thorn live values/controls; Clash camera/gameplay; bhop/Timestopper/other time-mod conflicts; Clash/network boundaries. Check BepInEx log and build warnings.

## Project layout

```text
assets/                                  Four distributed WAV files (Git LFS)
source/UltrakillSandevistan/             C# plugin sources
source/Sandevistan.csproj                .NET project
source/UltrakillSandevistan/com.sadevgod.sandevistan.cfg  Config template
build.sh                                 Linux build + optional install
build.ps1                                Windows build only
package.sh                               Thunderstore packaging
Scripts/                                 Release validator + diagnostics
reference/                               Supplying your own references
install/                                 Player notes
README.thunderstore.md                   Player-facing ZIP README
README.es.md                             Spanish repository guide
manifest.json                            Thunderstore metadata
CHANGELOG.md                             Version history
THIRD_PARTY.md                           Notices
LICENSE                                  MIT source license
```

## License

Source code is **MIT**; see [LICENSE](LICENSE). ULTRAKILL, BepInEx, HarmonyX, Thorn Core, and other third-party assets retain their own terms; see [THIRD_PARTY.md](THIRD_PARTY.md). Source-code license does not grant rights to redistribute proprietary game assets or other third-party content. Audio/other asset redistribution rights must be verified; no proprietary dependency DLL is distributed.