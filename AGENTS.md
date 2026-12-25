# AGENTS.md — Sandevistan de ULTRAKILL (BepInEx mod)

Resumen rápido para agentes que trabajan en este repositorio.

## Repositorio

- Ruta real: `/home/thedarkdeath788/SANDEVISTAN-Ultrakill/Sandevistan-Ultrakill/`
- No tocar `Sandevistan/` (lateral) ni otros directorios fuera de este.
- GUID: `com.sadevgod.sandevistan` | Versión actual: 3.2.2 (manifest.json / thunderstore.toml / SandevistanPlugin.cs / Scripts/validate_release.py)

## Stack

- BepInEx 5.4.x + Harmony + Thorn Core 0.5.0
- C# netstandard2.1, .NET SDK (`dotnet`)
- Ensamblados del juego leídos desde `ULTRAKILL/ULTRAKILL_Data/Managed/` (no distribuidos)
- Config vía `SandevistanConfig` (wrapper sobre BepInEx ConfigFile) sincronizada con Thorn (hidden keys, sin UI) y con el menú propio en juego (`SandevistanConfigMenu.cs`)

## Comandos clave

Desde `Sandevistan-Ultrakill/`:

```bash
# Compilar (build only, sin instalar)
OUTPUT_ROOT=/tmp/opencode/buildX bash build.sh

# Compilar + instalar en ULTRAKILL/BepInEx/plugins/Sandevistan (DLL + 4 WAV)
GAME_ROOT=/home/thedarkdeath788/SANDEVISTAN-Ultrakill/ULTRAKILL INSTALL=1 bash build.sh

# Validar metadatos, template cfg y versión
python3 Scripts/validate_release.py

# Construir ZIP de Thunderstore (incluye DLL + 4 WAV + docs + icon)
bash package.sh
# -> out/Sandevistan-<version>.zip
```

Requisitos: `GAME_ROOT` apuntando a la instalación de ULTRAKILL, `.NET SDK`, `git lfs` (para los WAV en el repo).

## Estructura de código (source/UltrakillSandevistan/)

Archivos principales:

- `SandevistanPlugin.cs` — plugin principal; config, estado, cyberpsychosis, lockout, OnGUI/HUD, parches Harmony, entrada de teclas.
- `Patches.cs` — transpilers Harmony (tiempo del jugador, armas, enemigos, proyectiles, cohetes montados, invokes, rigidbody).
- `CoinInteractionPatch.cs` — transpiler del delay de redirección de moneda (`Coin::DelayedReflectRevolver`: `ldstr "ReflectRevolver"` → `ldc.r4 0.1` → `Invoke`).
- `SandevistanEnemyBoost.cs` — boost de enemigos sandevistados (tiempo del jugador, IA, animador, NavMesh, marcador visual/glow persistente, `Reactivate()`).
- `SandevistanEnemyAfterimage.cs` — afterimages de enemigos (cap, rediscovery, frustum).
- `SandevistanCyberFx.cs`, `SandevistanFx.cs`, `SandevistanRibbon.cs`, `ScreenGlitchFilter.cs`, `GlitchCameraFilter.cs`, `TemporalCameraFilter.cs` — efectos visuales.
- `SandevistanConfig.cs` — wrapper BepInEx ConfigFile.
- `SandevistanConfigMenu.cs` — menú en juego (tecla Y), amarilla = cambiado del default, reset `↻`.
- `SandevistanGameBridge.cs` — pausa / input del juego.
- `SandevistanHallucinations.cs` — alucinaciones V2 durante cyberpsychosis (acumulables, estáticas, material glitch).
- `SandevistanEnemyDesignation.cs` — designación persistente de enemigo sandevistan.
- `com.sadevgod.sandevistan.cfg` — template de config.

## Teclas por defecto

- `LeftShift`: activar/desactivar Sandevistan (cuando no hay menú abierto).
- `Y`: abrir/cerrar menú de configuración.

## Reglas de trabajo

- Un cambio por commit, mensaje en inglés, formato conventional commits (`feat:`, `fix:`, `refactor:`, etc.).
- No hacer `git push --force` sin razón; el historial ya fue reescrito una vez (todos en inglés).
- Validar antes de commitear: `python3 Scripts/validate_release.py` y build limpio (0 warnings/0 errores).
- No hay verificación de runtime posible aquí (ULTRAKILL no corre en este entorno); solo compilación/estática/IL.
- Thunderstore: `tcli publish` falla con `NullReferenceException` en `SubmitPackage` (problema servidor/CLI, no del paquete). El ZIP se sube completo pero no se publica; requiere upload manual desde la web de Thunderstore.

## Archivos de sonido (assets/)

Cuatro WAV obligatorios en `assets/` y empaquetados en `plugins/Sandevistan/`:
- `sandevistan_start.wav`, `sandevistan_active.wav`, `sandevistan_end.wav`, `cyberpsichosis.wav`

Si se toca el build/package, verificar que los 4 WAV estén incluidos (package.sh ya los copia).
