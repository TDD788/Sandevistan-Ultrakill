# Plugin sources

This folder contains the C# implementation of the Sandevistan BepInEx plugin.
The project file is [../Sandevistan.csproj](../Sandevistan.csproj), targets
`netstandard2.1`, and requires the ULTRAKILL managed assemblies,
`BepInEx/core`, and `ThornClient.dll` from the builder's own installation.
No proprietary assembly is required by the static release validator.

## Runtime entry points

- `SandevistanPlugin.cs` declares the BepInEx plugin, binds all 43 configuration
  entries, installs Harmony patches, and coordinates energy, player/enemy
  clocks, audio, camera/HUD effects, and pooled afterimages.
- `Patches.cs` contains the shared Harmony transpilers and scoped clock,
  rigidbody, force, `Invoke`, and coroutine helpers used by those patches.
- `CoinInteractionPatch.cs` rewrites the selected `Coin` and `RevolverBeam`
  delayed callbacks involved in ricochet hit detection and beam follow-up so
  they use the armament clock. Other coin physics and lifetime behavior stay
  outside that rewrite.
- `SandevistanEnemyBoost.cs` implements persistent spawn designation, the
  enemy/player clock conversion, projectile inheritance, tinting, and enemy
  trail setup/restoration.
- `NewMovementPatch.cs` contains scoped player jump/wall-jump/gravity patch
  helpers; their multipliers remain at the vanilla default of 1.
- `SandevistanPlayerVelocityScaler.cs` converts only the local player's
  rigidbody velocity between logical and native physics clocks.
- `SandevistanGroundState.cs` provides the independent ground probe and
  movement diagnostics.

## Afterimages and presentation

- Player afterimages use `BakeMesh(useScale: true)` for skinned parts and the
  original shared mesh for static parts, without reading vertex or normal arrays.
  Skinned snapshot transforms preserve the source parent's scale and static
  transforms preserve the full source scale. `AfterimageScale` is linear: 1 is
  the player's size, 2 is double, and 3 is triple. Deactivation recycles active
  ghosts into their pool instead of destroying it or performing a global scan.
- `SandevistanEnemyAfterimage.cs` captures real enemy poses only while
  Sandevistan is active, visible and moving. It reuses the player's interval,
  lifetime, count, spacing, opacity, intensity, fade, offsets, rotation, scale,
  palette and quality through `SandevistanTrailSettings`; a 0.05-second floor
  and 2–12 pool cap prevent per-enemy cost from matching the full player pool.
  It uses real-time sampling/fade and no vertex/normal array access.
- `SandevistanEnergyHudModule.cs` is a public Thorn `BoundedValueHudModule`
  auto-discovered by Thorn. It exposes the real energy/cyberpsychosis countdown
  and state through Thorn's positioning, style, color and client controls.
- `SlideAudioCleanupPatch.cs` stops the audio sources owned by the slide scrape,
  frictionless slide and oil-slide effects when sliding or Sandevistan ends.
- `TemporalCameraFilter.cs` builds and manages the camera-space overlay.
- `SpeedometerPatch.cs` presents logical player speed while the rigidbody uses
  the converted physical clock.
- `PlayerWaitForSeconds.cs`, `PlayerWeaponWaitForSeconds.cs`, and
  `EnemyWaitForSeconds.cs` are yield instructions for the player, fixed 1.0
  armament, and boosted-enemy clocks respectively.

## Configuration surfaces

`SandevistanSettingsModule.cs` exposes **37 of the 43** BepInEx entries in
Thorn and synchronizes those controls with the plugin. The remaining six
entries—two under `Enemies` and four under `Cyberpsychosis`—are intentionally
available only through **BepInEx configuration and the in-game menu**, not as Thorn
controls. Their forwarded changes are handled without registering additional
Thorn UI.

`com.sadevgod.sandevistan.cfg` is the build-time configuration template. At
runtime BepInEx uses `BepInEx/config/com.sadevgod.sandevistan.cfg`. The old
`com.example.ultrakill.sandevistan.cfg` name belongs to the previous plugin
GUID. When no new configuration exists at startup, the plugin imports matching
legacy values, preserves the old file, and converts the former quadratic scale
to linear sizing. The root installation guide also documents a manual,
non-overwriting backup/recovery copy. A manual copy must convert the old scale
with `newScale = oldScale² / 9` because it bypasses the automatic conversion.

## Verification boundary

These descriptions come from source inspection; they are not claims of new
runtime verification. The following still requires in-game validation after
integration:

- player/enemy afterimage pose, weapon/accessory placement, and the visible
  1×/2×/3× scale progression;
- coin ricochet and beam follow-up timing;
- enemy boost behavior plus trail width and placement across enemy models;
- cyberpsychosis audio completion/death with the trimmed 244.75-second clip;
- slide-loop cleanup and the Thorn overlay's live values/client controls;
- Clash camera/gameplay behavior.

The production/documentation lane did not run the integrated build. The orchestrator subsequently completed `./package.sh` with 0 errors and 0 warnings and validated the 10-file Thunderstore ZIP. Runtime behavior remains unverified.
See the repository root [README](../../README.md) for build, package, and
installation commands.
