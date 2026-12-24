# Sandevistan for ULTRAKILL

A BepInEx / Harmony mod that slows the world while leaving the player on a separate clock. Weapons keep running at normal speed, selected enemies get their own Sandevistan, and some activations trigger a rare event called **cyberpsychosis**. Version **3.2.2**.

## Requirements

- ULTRAKILL with **BepInEx 5.4.x**.
- **Thorn Core 0.5.0** (`end_4-Thorn_Core`) in the same BepInEx profile. Thorn Core is required; the full Thorn package is not.
- **In-game menu (Y)** to configure everything. LeftShift toggles Sandevistan.

## Install

### Thunderstore or another package manager

Install BepInEx, Thorn Core, and Sandevistan. The package manager should create `BepInEx/plugins/Sandevistan/`. Keep `ThornClient.dll` in Thorn Core's own folder, not in Sandevistan.

### Manual install

Copy `Sandevistan.dll` into `BepInEx/plugins/Sandevistan/`. If you are not using a package that already supplied the audio, copy these four files into the same folder:

```text
sandevistan_start.wav
sandevistan_active.wav
sandevistan_end.wav
cyberpsichosis.wav
```

Remove any other `Sandevistan.dll` in your BepInEx plugins folders. Start the game, then check `BepInEx/config/com.sadevgod.sandevistan.cfg`. The game creates that file if it does not exist.

## Play

Press **LeftShift** by default (`Controls.ToggleKey`) to activate or deactivate Sandevistan. Press **Y** by default (`Controls.ConfigMenuKey`) to open the in-game configuration menu.

- **Energy.** You start with `Energy.CapacitySeconds = 6` seconds. `Energy.RechargeSeconds = 8` controls how long a full recharge takes. You cannot activate an empty reserve, and you cannot activate while the game is paused.
- **World speed.** `Time.EnemyWorldRatio = 0.01` means the world runs at 1% speed. The shipped minimum is 1%, the maximum is 90%.
- **Player speed.** `Time.PlayerSpeedRatio = 0.95` controls your movement clock. The shipped range is 40%–100%. ULTRAKILL's normal physics values are kept; jump force, gravity, and acceleration are not changed.
- **Weapons.** Punches, firing, charges, reloads, and whiplash run at real time. They are not slowed with the world or your movement.
- **Enemies.** `Enemies.EnemySandevistanEnabled = true` enables extra enemy effects. Each enemy rolls once when it spawns; `Enemies.SandevistanChance = 0.10` means 10%. Boosted enemies run faster and leave afterimages. Designated enemies already alive are included when you activate, and newly spawned ones can join during the effect.
- **Visuals.** Afterimages, camera filtering, ambient tint, activation flash, and optional FOV pulse are controlled under `Trail`, `Visuals`, `Camera`, and `Performance`. `Visuals.Enabled = false` turns off the visual extras; it does not turn off time slowdown.
- **Clash.** Local Clash movement is supported. Multiplayer is not: remote players and networked rigs are unaffected.

## What to tune

Everything can stay at its shipped value. If you want to adjust something, these are the settings players are most likely to want:

| Section | Key | Default | What it does |
|---|---|---:|---|
| `Controls` | `ToggleKey` | `LeftShift` | Key used to turn Sandevistan on and off. |
| `Controls` | `ConfigMenuKey` | `Y` | Key used to open the in-game configuration menu. |
| `Time` | `EnemyWorldRatio` | `0.01` | World speed; lower is slower. |
| `Time` | `PlayerSpeedRatio` | `0.95` | Player movement speed. |
| `Energy` | `CapacitySeconds` | `6` | Maximum activation time. |
| `Energy` | `RechargeSeconds` | `8` | Time needed to fully recharge. |
| `Enemies` | `EnemySandevistanEnabled` | `true` | Let selected enemies use Sandevistan. |
| `Enemies` | `SandevistanChance` | `0.10` | Chance per enemy at spawn; `0.10` = 10%. |
| `Cyberpsychosis` | `Enabled` | `true` | Allow cyberpsychosis. |
| `Cyberpsychosis` | `Chance` | `0.05` | Chance per activation; `0.05` = 5%. Set `0` to disable it. |
| `Trail` | `Enabled` | `true` | Show player afterimages. |
| `Trail` | `AfterimageScale` | `1` | `1` normal size, `2` double, `3` triple. |
| `Trail` | `AfterimageCount` | `96` | Maximum afterimages. |
| `Trail` | `AfterimageLifetime` | `1.2` | How long each afterimage lasts. |
| `Audio` | `Volume` | `0.8` | Sound volume. `0` mutes sounds. |
| `Camera` | `SandevistanFov` | `2` | Temporary FOV increase; `0` disables it. |
| `Performance` | `Quality` | `2` | `1` low, `2` balanced, `3` high, `4` ultra. |

The generated `.cfg` lists all settings, defaults, comments, and allowed ranges. Save a backup before experimenting. If you change a value and do not see it, check the section/key name and restart.

### Thorn and the in-game menu

The **Sandevistan Energy** widget in Thorn shows your energy, countdown, active/recharging state, and cyberpsychosis. Enable it in the Thorn HUD and adjust its position/style there. Thorn exposes most settings; a small number are only in the `.cfg` or the in-game menu (Y). The in-game menu (Y) edits every entry. No separate HUD addon is required.

## Cyberpsychosis

When cyberpsychosis triggers:

- Player and enemy effects change for its duration; your player speed is controlled by `Cyberpsychosis.CyberpsychosisPlayerSpeed`.
- The cyberpsychosis sound plays once; it does not loop.
- **The player dies when the sound finishes naturally.** Pausing does not end it early. It can force death even when Invincibility or assists would otherwise prevent it.
- **You cannot toggle Sandevistan off to cancel it.**
- Set `Cyberpsychosis.Enabled = false`, or `Cyberpsychosis.Chance = 0`, if you do not want it in normal play.

If the sound file is missing, a fallback timer is used; it does not restore the missing music. Restore all four audio files in `BepInEx/plugins/Sandevistan/` and restart.

## Compatibility

- **Source-movement-ultrakill (bhop):** Sandevistan temporarily turns off that mod's `ModEnabled` setting while active and restores it afterward. Both mods affect player movement, so do not use both at once without checking.
- **The Timestopper:** disable its time control while using Sandevistan. Two mods controlling time can block Sandevistan or interfere with one another.
- **Other time/physics mods:** Sandevistan needs normal Unity FixedUpdate physics. It stops if another mod takes over time or physics. Check the log before changing physics settings.
- **Polarite / multiplayer:** not supported. There is no network synchronization.
- **Thorn:** required.

## If it does not work

1. Confirm BepInEx starts and Sandevistan has no error in `BepInEx/LogOutput.log`.
2. Confirm BepInEx 5.4.x, Thorn Core 0.5.0, and `ThornClient.dll` are installed. Confirm only one `Sandevistan.dll` exists.
3. Confirm `Sandevistan.dll`, `sandevistan_start.wav`, `sandevistan_active.wav`, `sandevistan_end.wav`, and `cyberpsichosis.wav` are in `BepInEx/plugins/Sandevistan/`. Filenames must match exactly.
4. Check `Controls.ToggleKey`, key conflicts, remaining energy, cursor lock, and whether you are in a menu.
5. Check whether The Timestopper, Source-movement-ultrakill, another time/physics mod, or an incompatible multiplayer session is active.
6. If trails are missing, check `Visuals.Enabled`, `Trail.Enabled`, opacity, lifetime, count, and scale. If sound is missing, check `Audio.Volume`.
7. If Thorn is missing, confirm its client loaded and look for **Sandevistan** settings and **Sandevistan Energy** in the Thorn HUD.
8. Restart the game after correcting files or configuration. Do not overwrite a working `.cfg` with an old one; compare values instead.

## Notes

Source code is MIT licensed. See [THIRD_PARTY.md](THIRD_PARTY.md) for other notices. ULTRAKILL, BepInEx, Thorn Core, and other game/mod assets are not covered by the source-code license. No proprietary game or BepInEx assemblies are included.