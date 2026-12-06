# Third-party notices

## ULTRAKILL

ULTRAKILL and its assemblies are property of Arsi "Hakita" Patala and New Blood
Interactive. No game assembly is distributed in this repository. The build
requires the user's own installation.

## BepInEx and HarmonyX

BepInEx 5 and HarmonyX are used as runtime and compile-time dependencies. Their
assemblies are not distributed in this repository.

## Thorn Core (end_4)

- Package: `end_4-Thorn_Core-0.5.0`
- GUID: `com.github.end-4.thornClient`
- Role: hard runtime dependency and compile-time reference (`ThornClient.dll`).
- `ThornClient.dll` is not distributed in this repository.

## Audio assets

The following files are embedded as resources inside `Sandevistan.dll` and
decoded into memory at runtime:

- `assets/sandevistan_start.wav`
- `assets/sandevistan_active.wav`
- `assets/sandevistan_end.wav`
- `assets/cyberpsichosis.wav` (262 s stereo track used by the cyberpsychosis event)

The repository author is responsible for confirming the redistribution rights
of these audio files. If you fork or redistribute this project, verify that you
have permission to redistribute the audio, or replace the files with tracks you
are allowed to publish. The source code license (MIT) does not grant rights over
the audio.

## Low-poly Cyberpunk Exoskeleton Sandevistan (historical)

- Original file: `assets/sandevistan.glb`
- Author: DarianDS / Syndicate_fury
- Source: https://sketchfab.com/3d-models/low-poly-cyberpunk-exoskeleton-sandevistan-01a65f54ef1e489486da658471926b22
- License: Creative Commons Attribution 4.0 International (CC BY 4.0)
- License text: https://creativecommons.org/licenses/by/4.0/

The model was removed from the mod in version 2.36.1 and is no longer loaded,
installed or distributed. This attribution is retained for historical reference.
