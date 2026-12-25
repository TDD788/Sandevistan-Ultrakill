# Sandevistan para ULTRAKILL

Mod de BepInEx 5 / Harmony que añade un efecto Sandevistan a ULTRAKILL: el mundo se ralentiza, el jugador conserva un reloj de movimiento independiente, ciertos enemigos reciben su propio Sandevistan y la activación puede disparar un evento raro de cyberpsicosis.

> **Versión de la fuente:** 3.3.0. La validación estática comprueba la correspondencia de las 61 entradas BepInEx, las 45 opciones Thorn y la plantilla `.cfg`. La compilación integrada y las pruebas dentro del juego siguen pendientes en el entorno actual. Este repositorio no redistribuye DLL de ULTRAKILL, BepInEx ni Thorn.

## Características

### Control del tiempo
- Ratios temporales independientes para el mundo y el jugador. El mundo puede correr al 1% mientras el jugador conserva un reloj de movimiento configurable del 40–100%.
- La física del jugador mantiene los valores propios de ULTRAKILL. El mod convierte el Rigidbody del jugador entre el reloj físico ralentizado y el reloj lógico del jugador, incluida la gravedad y las llamadas `AddForce`/`AddTorque` según su `ForceMode`.
- Armas, puños, disparos, cargas, recargas y el gancho (whiplash) usan un reloj propio fijo en 1.0 real, independiente del ratio del jugador y de la cyberpsicosis.

### Enemigos
- Cada enemigo recibe **una sola tirada** con entropía del sistema operativo al aparecer. La probabilidad por defecto es **10%** y el resultado queda guardado durante toda la vida de ese enemigo; activar o desactivar Sandevistan no vuelve a sortearlo.
- Todos los enemigos designados vivos al activar reciben el boost, y los que aparecen durante el efecto se boostean tras inicializarse.
- Los enemigos boosteados usan el reloj del jugador, incluidos IA, corutinas, `Invoke`, `TimeSince`, animación y Rigidbody compatibles. Sus proyectiles heredan el boost y el tinte. Los enemigos designados y sus proyectiles usan afterimages reales de su pose, capturadas solo con Sandevistan activo, visibilidad y movimiento. Comparten la configuración del trail del jugador, con intervalo mínimo de 0.05 s y un pool acotado de 4–64 copias por enemigo.
- Durante la cyberpsicosis, los enemigos designados usan la mitad del ritmo del jugador.

### Cyberpsicosis
- Probabilidad de activación por defecto: **5%**.
- La canción de cyberpsicosis no se reproduce en loop. El jugador muere cuando el `AudioSource` termina naturalmente, no cuando vence un temporizador independiente.
- Las pausas no se interpretan como finalización. `DurationSeconds` solo actúa como respaldo si falta el clip.
- El evento fuerza la muerte incluso con Invincibility o assists activos durante la llamada que la provoca.

### Afterimages, cámara y HUD
- Estela de afterimages con muestreo, vida, cantidad, separación, opacidad, brillo, curva de desvanecimiento, gradiente de seis colores, offset, rotación y escala manuales.
- Filtro temporal de cámara, tinte ambiental del mundo, flash de activación y pulso de FOV opcional.
- Interferencia de glitch estilo Cyberpunk: Edgerunners (ruido, sacudida, frames de dropout) que crece al agotarse la energía y estalla al máximo justo antes de la muerte por cyberpsicosis: `Visuals.GlitchEffects` y `Visuals.GlitchStrength`.
- Widget nativo **Sandevistan Energy** de Thorn con energía/cuenta atrás, estado activo/recarga/cyberpsicosis, posición movible, estilos y controles desde Thorn. El antiguo panel OnGUI fue eliminado.
- Presets de calidad visual: baja, equilibrada y alta.

### Clash
- Soporte nativo de `PlatformerMovement` para el actor local de Clash: reloj de movimiento, fuerzas, `Spin`, `Slam`, animación y muerte por cyberpsicosis.
- No hay sincronización de red. No se modifican `NetworkPlayer` ni los rigs remotos.

## Requisitos

### Runtime
- ULTRAKILL con BepInEx 5.4.x.
- **Thorn Core 0.5.0** (`end_4-Thorn_Core`, GUID `com.github.end-4.thornClient`). Es una dependencia dura: el plugin no carga sin él. No hace falta instalar el paquete visual completo de Thorn.
- La configuración se edita en el juego con la tecla **Y**.

### Compilación
- .NET SDK 10 (el proyecto apunta a `netstandard2.1` con `LangVersion 14`).
- Los ensamblados administrados de tu propia instalación de ULTRAKILL.
- `BepInEx.dll` y `0Harmony.dll` de `BepInEx/core`.
- `ThornClient.dll` de tu instalación de Thorn Core.

El repositorio **no** incluye ninguna DLL del juego, de BepInEx ni de Thorn. Ver [reference/README.md](reference/README.md).

## Compilación

### Linux
```bash
GAME_ROOT=/ruta/a/ULTRAKILL ./build.sh
```

Para instalar el resultado directamente en el mismo perfil:
```bash
GAME_ROOT=/ruta/a/ULTRAKILL INSTALL=1 ./build.sh
```

Overrides útiles: `MANAGED`, `BEPINEX_CORE`, `THORN_CORE_DIR`, `THORN_CLIENT_DLL`, `OUTPUT_ROOT`, `PLUGIN_DIR`, `DOTNET`.

### Windows
```powershell
.\build.ps1 `
  -GameManagedDirectory "C:\ruta\a\ULTRAKILL\ULTRAKILL_Data\Managed" `
  -BepInExCoreDirectory "C:\ruta\a\ULTRAKILL\BepInEx\core"
```

Si Thorn Core está en otra ubicación:
```powershell
.\build.ps1 `
  -GameManagedDirectory "C:\ruta\a\ULTRAKILL\ULTRAKILL_Data\Managed" `
  -BepInExCoreDirectory "C:\ruta\a\ULTRAKILL\BepInEx\core" `
  -ThornCoreDirectory "C:\ruta\a\BepInEx\plugins\end_4-Thorn_Core\Thorn_Core"
```

Salida: `source/bin/Release/netstandard2.1/Sandevistan.dll`. `build.ps1` solo compila: no instala el plugin ni crea un ZIP.

### Paquete Thunderstore fresco (Linux/WSL)

```bash
GAME_ROOT=/ruta/a/ULTRAKILL ./package.sh
```

`package.sh` lee la versión desde `manifest.json` (actualmente 3.3.0), ejecuta `build.sh` con `INSTALL=0`, prepara los archivos requeridos y verifica `out/Sandevistan-3.3.0.zip`. Para empaquetar explícitamente una DLL ya existente, usa `BUILD=0 ./package.sh` (opcionalmente con `ASSEMBLY=/ruta/a/Sandevistan.dll`). No existe un modo `PACKAGE=0`.

Estructura del ZIP:

```text
manifest.json
icon.png
README.md
CHANGELOG.md
THIRD_PARTY.md
plugins/Sandevistan/Sandevistan.dll
plugins/Sandevistan/sandevistan_start.wav
plugins/Sandevistan/sandevistan_active.wav
plugins/Sandevistan/sandevistan_end.wav
plugins/Sandevistan/cyberpsichosis.wav
```

No se incluyen PDB, `.deps.json`, plantillas de configuración ni DLL propietarias de dependencias.

## Instalación

1. Instala BepInEx para ULTRAKILL.
2. Instala **Thorn Core 0.5.0** en el mismo perfil. Deja `ThornClient.dll` en su propia carpeta; no lo copies dentro de la carpeta de Sandevistan.
3. Copia `Sandevistan.dll` y los cuatro WAV (`sandevistan_start.wav`, `sandevistan_active.wav`, `sandevistan_end.wav`, `cyberpsichosis.wav`) a `BepInEx/plugins/Sandevistan/`. El plugin lee el audio de esa carpeta al iniciar; la DLL no contiene audio. También puede leerlos desde una subcarpeta `assets/` dentro de esa misma carpeta. Los WAV del repositorio son objetos Git LFS: en un clon Git ejecuta `git lfs pull` antes de compilar. Si usaste un ZIP sin carpeta `.git`, copia los cuatro WAV reales desde tu instalación anterior; los punteros de texto no son audio válido.
4. Pulsa Y en el juego para abrir el menú de configuración.
5. Comprueba que no haya otro `Sandevistan.dll` en otra carpeta de plugins.

## Configuración

El GUID del plugin es `com.sadevgod.sandevistan` y su configuración runtime es `BepInEx/config/com.sadevgod.sandevistan.cfg`. El menú del mod edita las **61 entradas BepInEx**. Thorn expone **45 de esas 61** como controles nativos; las otras 16 siguen disponibles en el archivo BepInEx y en el menú del mod, pero no tienen controles propios en Thorn. Thorn también descubre automáticamente `SandevistanEnergyHudModule`, así que **Sandevistan Energy** puede activarse y configurarse desde el HUD/cliente Thorn. Las antiguas opciones `HUD.Enabled` y `HUD.AccentColor` fueron retiradas junto al panel; Thorn es el único indicador de energía.

### Migrar una configuración existente

Al iniciar, si la configuración nueva todavía no contiene valores, el plugin importa los valores legacy compatibles de `com.example.ultrakill.sandevistan.cfg`, conserva ese archivo antiguo y convierte el valor cuadrático anterior de `AfterimageScale` a la escala lineal. Si el archivo nuevo ya contiene valores, la importación se omite y sus valores no se sobrescriben.

No copies el archivo antiguo encima del nuevo: eso impide la migración automática y deja sin aplicar los cambios de nombres y escala. Conserva el archivo antiguo en su ubicación; el plugin lo lee sin modificarlo ni eliminarlo. Si el archivo nuevo ya contiene valores, la migración se omite para proteger la configuración actual.

| Sección | Clave | Default | Notas |
|---|---|---|---|
| Controls | `ToggleKey` | `LeftShift` | Tecla de activación |
| Controls | `ConfigMenuKey` | `Y` | Tecla del menú de configuración |
| Time | `EnemyWorldRatio` | `0.01` | Velocidad del mundo, 1–90% |
| Time | `PlayerSpeedRatio` | `0.95` | Reloj del jugador, 40–100% |
| Energy | `CapacitySeconds` | `6` | Tiempo máximo de activación |
| Energy | `RechargeSeconds` | `8` | Recarga completa |
| Enemies | `EnemySandevistanEnabled` | `true` | Activa la designación enemiga |
| Enemies | `SandevistanChance` | `0.10` | Una tirada por enemigo al aparecer |
| Cyberpsychosis | `Enabled` | `true` | Activa el evento |
| Cyberpsychosis | `Chance` | `0.05` | Probabilidad por activación |
| Cyberpsychosis | `CyberpsychosisPlayerSpeed` | `1.15` | Reloj del jugador durante el evento |
| Cyberpsychosis | `DurationSeconds` | `262` | Solo respaldo si falta el clip |
| Trail | `Enabled` | `true` | Afterimages del jugador |
| Trail | `SampleInterval` | `0.03` | Segundos entre muestras |
| Trail | `AfterimageLifetime` | `1.2` | Segundos por copia |
| Trail | `AfterimageCount` | `96` | Copias simultáneas máximas |
| Trail | `AfterimageScale` | `1` | Lineal: 1 = tamaño del jugador, 2 = doble, 3 = triple |
| Audio | `Volume` | `0.8` | Sonidos de activación, loop y desactivación |
| Camera | `SandevistanFov` | `2` | Grados; 0 lo desactiva |
| Visuals | `Enabled` | `true` | Efectos visuales maestros |
| Visuals | `WorldEffects` | `true` | Pulsado ambiental del mundo |
| Visuals | `TemporalFilterEnabled` | `true` | Filtro temporal de cámara |
| Visuals | `TemporalFilterStrength` | `0.32` | Intensidad del filtro, 0–0.5 |
| Visuals | `TemporalFilterColor` | `#3CE87C` | Tinte del filtro, `#RRGGBB` |
| Visuals | `WorldAmbientColor` | `#0B2E1E` | Tinte ambiental del mundo |
| Visuals | `ActivationFlashIntensity` | `0.55` | Flash de activación/desactivación, 0–1 |
| Visuals | `ActivationFlashColor` | `#1FEFFF` | Color del flash, `#RRGGBB` |
| Visuals | `GlitchEffects` | `true` | Glitch en pantalla estilo Edgerunners |
| Visuals | `GlitchStrength` | `0.6` | Intensidad del glitch, 0–1; 0 lo desactiva |
| Performance | `Quality` | `2` | 1 baja, 2 equilibrada, 3 alta, 4 ultra |
| Debug | `DebugLog` | `false` | Registro de diagnóstico |

Los colores aceptan `#RRGGBB`. Un valor inválido vuelve al color predeterminado de ese efecto.

## Compatibilidad

- **Source-movement-ultrakill (bhop):** mientras Sandevistan está activo, el mod desactiva temporalmente la entrada `ModEnabled` de ese mod y restaura el valor anterior al desactivar, cambiar de escena o cerrar el plugin. Ambos escriben la velocidad del Rigidbody del jugador; ejecutarlos a la vez reintroduciría una velocidad ya escalada.
- **Polarite / juego en red:** no soportado. El mod no sincroniza jugadores remotos ni modifica `NetworkPlayer`.
- **Menú del mod (Y):** lee y escribe las entradas BepInEx.
- **Thorn:** obligatorio en runtime y en compilación.

## Verificación

Verificado previamente en builds anteriores:
- `dotnet build` terminó con 0 errores y 0 advertencias.
- La DLL instalada se comparó byte a byte con la salida de compilación.
- Harness Harmony offline: `PlatformerMovement.Update`, `FixedUpdate`, `Spin` y `Slam` se parchearon correctamente.
- El escaneo de fuentes no contenía tipos del modelo dorsal retirado ni referencias al loader GLB.

Validación estática de la fuente actual 3.3.0:
- Tras ejecutar `git lfs pull`, `python3 Scripts/validate_release.py` comprueba 61 bindings BepInEx contra la plantilla, 45 controles Thorn contra sus mapas de sincronización, los rangos del menú y que los cuatro WAV sean audio real, no punteros LFS.
- `python3 -m py_compile Scripts/validate_release.py` pasa.

No verificado en este entorno:
- Compilación C# integrada: no hay `dotnet`, `csc`, `msbuild` ni las DLL de ULTRAKILL/BepInEx/Thorn necesarias.
- Comportamiento real dentro del juego: persistencia en BepInEx, interacción Thorn, menú, presets visuales, trails, cyberpsicosis y compatibilidad con otros mods.

La validación estática detecta desajustes entre las superficies de configuración y bloquea paquetes con WAV ausentes o incompletos, pero no reemplaza una prueba dentro del juego.

## Estructura

```text
assets/                 WAV fuente en Git LFS; ejecutar `git lfs pull` antes de compilar
install/                Notas de instalación para el jugador
reference/              Cómo aportar tus propios ensamblados del juego
Scripts/                Scripts de diagnóstico opcionales
source/                 Fuentes C# y Sandevistan.csproj
build.sh                Build de Linux (e instalación opcional)
build.ps1               Solo compilación en Windows
package.sh              Build fresco y ZIP Thunderstore validado
CHANGELOG.md            Historial de versiones
THIRD_PARTY.md          Avisos de terceros
```

## Licencia

Código fuente: MIT. Ver [LICENSE](LICENSE).

ULTRAKILL, BepInEx, HarmonyX y Thorn Core no se distribuyen aquí y conservan sus propios términos. Los audios y otros assets se detallan en [THIRD_PARTY.md](THIRD_PARTY.md).

## English

[Read in English](README.md)
