# Changelog

## 3.2.0 -- 2026-12-22

### Fixed

- Cyberpsychosis lockout (KillOnEmpty=false) was cleared right after being set.
- The cyberpsychosis end glitch burst was never drawn.
- Player trail stopped adding echoes when the pool was full.
- Enemy trails rebuilt all pooled meshes every second.

### Added
- V2 model is loaded from Addressables when no level has it in memory.
- V2 visions with black glitch clouds, V2 skins on random enemies (one guaranteed per 15), `HallucinationFrequencyBonus` and `MaxHallucinations`.
- Fixed: could not shoot (visions no longer clone game objects; the menu no longer locks game input).
- Cyberpunk menu style and an animated live preview per category.
- Own in-game configuration menu (Y): categories, search, sliders, toggles, key rebinding, colors, reset. LeftShift toggles Sandevistan and old Y bindings are migrated.

- Low-breath red vignette (<20%), activation flicker, corrupted HUD glyphs, cyan-to-red noise.
- Light trail on boosted enemy projectiles.
- Screen distortion (RGB split, slice tearing), speed lines, light tails and rainbow echoes.
- Cyberpsychosis takeover: heartbeat vignette, spasms, glitch bars, corrupted HUD, countdown, red world.
- `Visuals.CyberFxIntensity` and `Visuals.ScreenDistortion`.

### Changed

- New activation/deactivation shockwave, animated banner, eased FOV kick (peak is now 2x SandevistanFov).
- World filter fades in/out; glitch filter updates at 18 Hz with softer flicker and no dropout frames.
- Trail echoes get a birth flash and slight shrink.

## 3.2.0 -- 2026-12-22

### Fixed
- Cyberpsychosis lockout (KillOnEmpty=false) was cleared right after being set.
- The cyberpsychosis end glitch burst was never drawn.
- Player trail stopped adding echoes when the pool was full.
- Enemy trails rebuilt all pooled meshes every second.

### Added
- Low-breath red vignette (<20%), activation flicker, corrupted HUD glyphs, cyan-to-red noise.
- Light trail on boosted enemy projectiles.
- Screen distortion (RGB split, slice tearing), speed lines, light tails and rainbow echoes.
- Cyberpsychosis takeover: heartbeat vignette, spasms, glitch bars, corrupted HUD, countdown, red world.
- `Visuals.CyberFxIntensity` and `Visuals.ScreenDistortion`.

### Changed
- New activation/deactivation shockwave, animated banner, eased FOV kick (peak is now 2x SandevistanFov).
- World filter fades in/out; glitch filter updates at 18 Hz with softer flicker and no dropout frames.
- Trail echoes get a birth flash and slight shrink.

## 3.1.0 -- 2026-12-22

### Added

- Configurable cyberpsychosis ending: `Cyberpsychosis.KillOnEmpty` (default true = death) and `Cyberpsychosis.LockoutSeconds` (default 20, range 1-600) forced deactivation + cooldown.
- Configurable coin redirect delay: `Combat.CoinRedirectDelaySeconds` (default 0.5, range 0-2, 0 = vanilla timing).
- Improved enemy afterimage: larger snapshot budget, renderer rediscovery, frustum visibility, per-source material caching.

### Changed

- Version bumped to 3.1.0 across manifest, plugin, validator, and Thunderstore config.
- `TrackConfigEntry` count 45 -> 48; Thorn `SettingKeys` stays 37 (new keys are hidden).

## 2.38.2 -- 2026-12-22

### Fixed

- Thunderstore CLI SubmitPackage NullReferenceException resolved by adding required thunderstore.toml project configuration.
- Validator TrackConfigEntry count updated from 43 to 45 to match actual plugin entries (new GlitchEffects and GlitchStrength settings).

### Changed

- Version bumped to 2.38.2 across manifest, plugin, validator, and Thunderstore config.
- thunderstore.toml added for proper CLI publishing workflow.
- Internal validator validate_release.py aligned with current codebase.

### Housekeeping

- Removed stale com.example.ultrakill.sandevistan.cfg legacy template reference from validator (already deleted from source).
- Build scripts (build.sh, build.ps1) and packaging (package.sh) kept stable.

---
[object Object]