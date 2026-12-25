# AGENTS.md — Sandevistan de ULTRAKILL (BepInEx mod)

Resumen rápido para agentes que trabajan en este repositorio.

## Repositorio

- Ruta real: `/home/thedarkdeath788/SANDEVISTAN-Ultrakill/Sandevistan-Ultrakill/`
- No tocar `Sandevistan/` (lateral) ni otros directorios fuera de este.
- GUID: `com.sadevgod.sandevistan` | Versión actual: 3.3.0 (manifest.json / thunderstore.toml / SandevistanPlugin.cs / Scripts/validate_release.py)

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

- `SandevistanPlugin.cs` — plugin principal (partial): campos, Awake, lifecycle, Update/LateUpdate, SetActive, cyberpsychosis, HUD/OnGUI, resolución de jugador, estáticos de tiempo.
- `SandevistanPlugin.Harmony.cs` — partial: SetupHarmony, TryPatch*, PatchBoostedEnemyClasses, PatchExternalCameraMod, helpers de reflection.
- `SandevistanPlugin.Ghosts.cs` — partial: afterimages del jugador (TrySpawnGhost, CreateGhostSnapshot, CaptureGhost, UpdateGhosts, CleanupGhosts, materiales/shader).
- `SandevistanPlugin.Audio.cs` — partial: carga/decodificación de WAV (LoadWavAsset, DecodeWav, IsGitLfsPointer), síntesis de clips, PlaySfx.
- `Patches.cs` — transpilers Harmony (tiempo del jugador, armas, enemigos, proyectiles, cohetes montados, invokes, rigidbody).
- `CoinInteractionPatch.cs` — transpiler de monedas/armamento: reescribe `Invoke`/`CancelInvoke` de 6 callbacks (`StartCheckingSpeed`, `ReflectRevolver`, `PiercingShotCheck`, `TripleTime`, `TripleTimeEnd`, `DoubleTime`) en `Coin` y `RevolverBeam` al reloj de armamento, e inserta `CoinRedirectDelay` antes del `Invoke` de `ReflectRevolver` (0.5s default, 0=vanilla).
- `SandevistanEnemyBoost.cs` — boost de enemigos sandevistados (tiempo del jugador, IA, animador, NavMesh, marcador visual/glow persistente, `Reactivate()`).
- `SandevistanEnemyAfterimage.cs` — afterimages de enemigos (pool clamp 4–64, rediscovery, frustum).
- `SandevistanV2Loader.cs` — carga del prefab V2 desde Addressables (catálogo del juego, sin referencia en build).
- `SandevistanCyberFx.cs`, `SandevistanFx.cs`, `SandevistanRibbon.cs`, `ScreenGlitchFilter.cs`, `GlitchCameraFilter.cs`, `TemporalCameraFilter.cs` — efectos visuales.
- `SandevistanPlayerVelocityScaler.cs` — compensación de física del jugador bajo timeScale reducido (fuerzas, gravedad, límite de velocidad angular, guarda anti-descontrol).
- `SandevistanGroundState.cs` — estado de suelo (postfix de `GroundCheck.isGrounded`, timers de salto, heavy fall).
- `NewMovementPatch.cs` — multiplicadores no destructivos de jump/wall-jump/gravity (prefix+finalizer, default 1 = vanilla).
- `SpeedometerPatch.cs` — velocidad lógica del jugador visible en el speedometer del juego.
- `SlideAudioCleanupPatch.cs` — limpieza de audio de slide al terminar (postfix de `StopSlide`).
- `PlayerWaitForSeconds.cs`, `PlayerWeaponWaitForSeconds.cs`, `EnemyWaitForSeconds.cs` — esperas en el reloj de jugador / armamento / enemigo.
- `SandevistanConfig.cs` — wrapper BepInEx ConfigFile.
- `SandevistanConfigMenu.cs` — menú en juego (tecla Y), amarilla = cambiado del default, reset `↻`.
- `SandevistanConfigPreview.cs` — preview animado por categoría del menú in-game.
- `SandevistanSettingsModule.cs` — módulo Thorn (45 controles) con sincronización bidireccional anti-bucle.
- `SandevistanEnergyHudModule.cs` — widget HUD de energía nativo de Thorn.
- `SandevistanGameBridge.cs` — pausa / input del juego (reflection cacheada de OptionsManager).
- `SandevistanHallucinations.cs` — alucinaciones V2 durante cyberpsychosis (acumulables, estáticas, material glitch).
- `SandevistanEnemyDesignation` — designación persistente de enemigo sandevistan (clase dentro de `SandevistanEnemyBoost.cs`; no existe archivo propio).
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
