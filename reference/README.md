# Game references

This directory intentionally contains only this file. ULTRAKILL, BepInEx and
Thorn assemblies are not redistributed.

To build, point the build script at your own installation:

- `ULTRAKILL_Data/Managed/Assembly-CSharp.dll`
- `UnityEngine.dll` and the required Unity modules
  (`CoreModule`, `AIModule`, `PhysicsModule`, `AnimationModule`,
  `AudioModule`, `InputLegacyModule`, `IMGUIModule`,
  `ParticleSystemModule`, `TextRenderingModule`)
- `BepInEx/core/BepInEx.dll`
- `BepInEx/core/0Harmony.dll`
- `BepInEx/plugins/.../ThornClient.dll`

Linux:

```bash
GAME_ROOT=/path/to/ULTRAKILL ./build.sh
```

Windows:

```powershell
.\build.ps1 `
  -GameManagedDirectory "C:\path\to\ULTRAKILL\ULTRAKILL_Data\Managed" `
  -BepInExCoreDirectory "C:\path\to\ULTRAKILL\BepInEx\core"
```

The `.gitignore` excludes `reference/Managed/` and every `*.dll` so these files
cannot be committed by accident.
