# Changelog

## Unreleased

### Fixed
- Player jump/wall-jump/launch timers run on the player clock with their vanilla durations.
- Repeated delayed calls with the same name no longer cancel each other.
- Dying ends Sandevistan (and cyberpsychosis) and it cannot be activated while dead.
- Boosted enemies already in flight keep their speed when the effect starts.
- Enemy afterimage distance fade uses the player camera.
- A failed player bind is retried instead of being treated as ready.
- Config menu numeric fields accept decimals (dot or comma).
- Coin redirect delay now defaults to 0 (original game timing).
- Minimum energy to activate: Sandevistan won't turn on below `MinEnergySeconds` (default 1s), preventing activation with a nearly-empty reserve.
- Neural overload replaces the flat 5 % cyberpsychosis roll: chance climbs with repeated activation (`NeuralOverloadBaseChance` + `overload × NeuralOverloadFactor`) and decays while Sandevistan is off (`NeuralOverloadDecayRate`).
- Honest menu: `PlayerSpeedRatio` now really changes the player's speed while Sandevistan is active (was only affecting animations). 1.0 = real-time speed; lower values make the player move and act slower.
- Photosensitive mode: `PhotosensitiveMode` (Visuals, default false) removes seizure-like spasms, flashing glitch bars, pulsing low-breath warnings and activation flicker during cyberpsychosis, leaving a soft static red vignette instead.

## 3.4.3 -- 2026-12-25

### Fixed
- Boosted airborne enemies no longer stay floating/stuck after Sandevistan ends: on boost restore, rigidbody velocities are converted back from boosted-physical to logical speed (same inverse as the player scaler).
- Version bumped to 3.4.3 across manifest, plugin, Thunderstore config and release validator.

## 3.4.2 -- 2026-12-25

### Fixed
- Blood healing runs on real time while Sandevistan is active instead of the slowed world clock, so blood healing feels normal again.
- Coin redirect delay no longer forces a fixed 0.5 s override on Revolver reflect while Sandevistan is active: parrying the coin feels responsive again.
- Version bumped to 3.4.2 across manifest, plugin, Thunderstore config and release validator.

## 3.4.1 -- 2026-12-25

### Fixed
- Coin redirect delay no longer forces a fixed 0.5 s override on Revolver reflect while Sandevistan is active: parrying the coin feels responsive again.
- Version bumped to 3.4.1 across manifest, plugin, Thunderstore config and release validator.

## 3.4.0 -- 2026-12-25

### Version bump
- Version 3.4.0 across manifest, plugin, Thunderstore config and release validator.
- StyleHUD included in player-time patches: weapon freshness meter no longer freezes while Sandevistan is active (closes issue #1).
- Enemies spawn at normal speed; Sandevistan boost applies only on activation (no more leap attacks floating on the world clock).
- Enemy gravity compensation is CustomGravity-aware; full arc for leap/dash-forward attacks.
- Coin armament callback scan widened (4→8 instructions); unrewritten Invoke logs a warning instead of failing silently.
- New `Enemies.EnemyGlow` config entry (default false): cyan emission overlay no longer blocks aim when disabled.
- Config menu redesigned: live implant state + energy header, per-section icons, slider knobs, descriptions, reset-only-when-modified.
- GameBridge input lock uses Input System actions (disable/restore) instead of disabling behaviours.

## 3.3.0 -- 2026-12-25

### Enemy fixes
- Sandevistan enemies no longer stop moving after turning your Sandevistan off and on again.
- Boosted enemy leaps get full gravity for the whole arc instead of dropping halfway.
- Enemy CustomGravity no longer runs on the player clock.

### Config menu
- Redesigned header (live implant state and energy), sidebar icons with modified markers, lit slider knobs, setting descriptions, section transitions, detailed preview silhouette, lighter scanlines.
- Behaves as a real pause: blocks movement, camera, fire and use, pauses audio, and Esc closes it.
- Reset buttons appear only when a value differs from its default.
- Opening the menu no longer rewrites out-of-range values; preset arrows are visible.

### Fixed
- Coin redirect delay now transforms whatever delay expression precedes `Invoke` instead of matching a hard-coded `ldc.r4`, and preserves instruction labels/blocks when inserting the redirect call.
- Player, weapon and platformer time transpilers also rewrite `CancelInvoke`/`CancelInvoke()` to clock-safe variants and handle `callvirt` time reads.
- Hook-arm anti-HP fixed-delta reads are snapshotted before in-place instruction mutation so the vanilla reads are restored correctly.
- Ridden rocket speed restore and enemy scope exit run as finalizers: state is restored even when the original method throws.
- Enemy clock member detection uses `PatchProcessor.ReadMethodBody` with a cached member set instead of raw IL byte scanning.
- Cyberpsychosis no longer drains energy, kills or locks out while the game is paused; a fallback drain starts if the audio device fails to begin playback.
- Restoring `fixedDeltaTime` after an external write no longer corrupts an already-normal baseline value.
- Player afterimage stutter is anchored to each ghost's captured origin instead of accumulating drift; ghosts pause with the game.
- Screen glitch filter follows camera switches, is destroyed on scene change and shutdown, draws only on `Repaint`, and restores GL state in a `finally` block.
- Designated-enemy glow materials are created once per enemy and reused across activation cycles (no more material re-cloning); they are destroyed cleanly.
- Enemy waits, enemy boost updates and the ribbon pause while `timeScale` is zero; enemy waits are fixed-step aware.
- Thorn-to-config sync parses with invariant culture and rejects NaN/Infinity values.
- Additive scene loads re-patch player classes; scene changes clear input-lock state, ground state and velocity scaler.
- Null guards for config menu/toggle key, slide-audio install, temporal-filter overlay collider and ribbon shader fallback; `SandevistanFx.Punch` guards division by zero.
- Cyberpsychosis log reports the actual configured chance; trail color 4 description corrected.
- Boosted enemies carrying an active CustomGravity component now receive the same gravity compensation as native-gravity bodies; their leap and dash-forward attacks complete instead of floating on the slowed world clock.

### Changed
- Cached reflection lookups (external time getters, timestopper fields, enemy clock members, component fields, OptionsManager, shader property IDs) and a shared ribbon material reduce per-frame reflection and allocation overhead.
- Quality 4 raises the afterimage budget; `AfterimageTrailMultiplier` now scales trail lifetime.
- Cyberpsychosis activation rolls from OS entropy (same source as enemy spawn designation) instead of Unity's seeded PRNG.
- `cyberpsichosis.wav` compressed to 22.05 kHz mono PCM16 (43.2 MB -> 10.8 MB); the Thunderstore ZIP drops from ~43 MB to ~11 MB.
- Release validation now fails when a config template `# Default value:` comment disagrees with the actual value, and warns when a coin interaction method is missing.
- Version bumped to 3.3.0 across manifest, plugin, validator, and Thunderstore config.

## 3.2.2 -- 2026-12-24

### Fixed
- Audio lookup now supports both the plugin folder and `assets/` under the plugin directory; WAV decoding handles common PCM and IEEE-float variants and logs malformed files or Git LFS pointer stubs clearly.
- Release validation explicitly guards afterimage lifetime defaults/ranges, player pool limits, and enemy snapshot budgets so related settings cannot silently drift apart.
- Installation notes explain how to restore the four original WAVs when using a source ZIP that does not contain Git LFS objects.

## 3.2.1 -- 2026-12-24

### Fixed
- Afterimage lifetime now defaults to 1.2 seconds and can be configured up to 2 seconds; preset snapshot budgets and the runtime player pool cap now support the longer trail.
- Enemy afterimage pools size themselves from the configured lifetime and sample cadence, with a bounded per-enemy cap.
- Audio loading accepts both the plugin folder and its `assets/` subfolder, validates RIFF/WAVE headers, and reports Git LFS pointer files instead of silently treating them as audio.
- WAV decoding now handles PCM 8/16/24/32-bit and IEEE float 32-bit data, including extensible WAV format headers.
- Source and package validation rejects Git LFS pointer stubs and malformed WAV assets before release/build.

## 3.2.0 -- 2026-12-22

### Fixed

- Config changes no longer reapply the selected visual preset and overwrite manual visual adjustments.
- Thorn-to-BepInEx and BepInEx-to-Thorn synchronization now distinguish user edits from mirrored values, preventing callback feedback during initial sync.
- Thorn numeric controls now publish the same ranges as the BepInEx entries; visual preset values and default colors are aligned.
- In-game config search previews the section of the matching result, and legacy config migration now imports compatible values without replacing the old file.
- Config template, binding, Thorn-control and slider-range validation no longer depends on obsolete fixed entry counts.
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
