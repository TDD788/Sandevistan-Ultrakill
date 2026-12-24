# Sandevistan para ULTRAKILL

Mod de BepInEx 5 / Harmony que añade un efecto Sandevistan a ULTRAKILL: el mundo se ralentiza, el jugador conserva un reloj de movimiento independiente, ciertos enemigos reciben su propio Sandevistan y la activación puede disparar un evento raro de cyberpsicosis.

> **Estado:** la versión 2.38.1 está publicada. La compilación fresca y el ZIP Thunderstore están verificados; la integración aún requiere las comprobaciones dentro del juego enumeradas en [Verificación](#verificación). Este repositorio no redistribuye ninguna DLL de ULTRAKILL, BepInEx ni Thorn.

## Características

### Control del tiempo
- Ratios temporales independientes para el mundo y el jugador. El mundo puede correr al 1% mientras el jugador conserva un reloj de movimiento configurable del 40–100%.
- La física del jugador mantiene los valores propios de ULTRAKILL. El mod convierte el Rigidbody del jugador entre el reloj físico ralentizado y el reloj lógico del jugador, incluida la gravedad y las llamadas `AddForce`/`AddTorque` según su `ForceMode`.
- Armas, puños, disparos, cargas, recargas y el gancho (whiplash) usan un reloj propio fijo en 1.0 real, independiente del ratio del jugador y de la cyberpsicosis.

### Enemigos
- Cada enemigo recibe **una sola tirada** con entropía del sistema operativo al aparecer. La probabilidad por defecto es **10%** y el resultado queda guardado durante toda la vida de ese enemigo; activar o desactivar Sandevistan no vuelve a sortearlo.
- Todos los enemigos designados vivos al activar reciben el boost, y los que aparecen durante el efecto se boostean tras inicializarse.
- Los enemigos boosteados usan el reloj del jugador, incluidos IA, corutinas, `Invoke`, `TimeSince`, animación y Rigidbody compatibles. Sus proyectiles heredan el boost y el tinte. Los enemigos designados y sus proyectiles usan afterimages reales de su pose, capturadas solo con Sandevistan activo, visibilidad y movimiento. Comparten la configuración del trail del jugador, con intervalo mínimo de 0.05 s y un pool acotado de 2–12 copias por enemigo.
- Durante la cyberpsicosis, los enemigos designados usan la mitad del ritmo del jugador.

### Cyberpsicosis
- Probabilidad de activación por defecto: **5%**.
- La canción de cyberpsicosis no se reproduce en loop. El jugador muere cuando el `AudioSource` termina naturalmente, no cuando vence un temporizador independiente.
- Las pausas no se interpretan como finalización. `DurationSeconds` solo actúa como respaldo si falta el clip.
- El evento fuerza la muerte incluso con Invincibility o assists activos durante la llamada que la provoca.

### Afterimages, cámara y HUD
- Estela de afterimages con muestreo, vida, cantidad, separación, opacidad, brillo, curva de desvanecimiento, gradiente de cuatro colores, offset, rotación y escala manuales.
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

`package.sh` valida los metadatos de 2.38.1, ejecuta `build.sh` con `INSTALL=0`, prepara los archivos requeridos y verifica `out/Sandevistan-2.38.1.zip`. Para empaquetar explícitamente una DLL ya existente, usa `BUILD=0 ./package.sh` (opcionalmente con `ASSEMBLY=/ruta/a/Sandevistan.dll`). No existe un modo `PACKAGE=0`.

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
3. Copia `Sandevistan.dll` y los cuatro WAV (`sandevistan_start.wav`, `sandevistan_active.wav`, `sandevistan_end.wav`, `cyberpsichosis.wav`) a `BepInEx/plugins/Sandevistan/`. El plugin lee el audio de esa carpeta al iniciar; la DLL no contiene audio.
4. Pulsa Y en el juego para abrir el menú de configuración.
5. Comprueba que no haya otro `Sandevistan.dll` en otra carpeta de plugins.

## Configuración

El GUID del plugin es `com.sadevgod.sandevistan` y su configuración runtime es `BepInEx/config/com.sadevgod.sandevistan.cfg`. El menú del mod (Y) puede exponer las 43 entradas BepInEx. Thorn expone **37 de 43**; las dos entradas de `Enemies` y las cuatro de `Cyberpsychosis` solo están disponibles mediante la configuración BepInEx y el menú del mod. Thorn también descubre automáticamente `SandevistanEnergyHudModule`, así que **Sandevistan Energy** puede activarse y configurarse desde el HUD/cliente Thorn. Las antiguas opciones `HUD.Enabled` y `HUD.AccentColor` fueron retiradas junto al panel; Thorn es el único indicador de energía.

### Migrar una configuración existente

Al iniciar, si la configuración nueva no existía, el plugin importa los valores legacy compatibles de `com.example.ultrakill.sandevistan.cfg`, conserva ese archivo antiguo y convierte el valor cuadrático anterior de `AfterimageScale` a la escala lineal. Si el archivo nuevo ya existe, la importación se omite y sus valores no se sobrescriben.

Para una copia de seguridad o recuperación manual, copia el archivo antiguo **solo si el destino nuevo no existe**. Desde el directorio de ULTRAKILL en Linux:

```bash
if [ ! -e "BepInEx/config/com.sadevgod.sandevistan.cfg" ]; then
  cp -- "BepInEx/config/com.example.ultrakill.sandevistan.cfg" \
    "BepInEx/config/com.sadevgod.sandevistan.cfg"
fi
```

Una copia manual evita la conversión automática del plugin. Convierte el valor antiguo con `nuevaEscala = escalaAntigua² / 9` (en particular, el antiguo `3` pasa a `1`). Si el archivo nuevo ya existe, compara ambos y fusiona los valores manualmente. Conserva el antiguo como copia de seguridad; no lo uses para reemplazar automáticamente el nuevo.

| Sección | Clave | Default | Notas |
|---|---|---|---|
| Controls | `ToggleKey` | `Y` | Tecla de activación |
| Time | `EnemyWorldRatio` | `0.01` | Velocidad del mundo, 1–90% |
| Time | `PlayerSpeedRatio` | `0.95` | Reloj del jugador, 40–100% |
| Energy | `CapacitySeconds` | `6` | Tiempo máximo de activación |
| Energy | `RechargeSeconds` | `8` | Recarga completa |
| Enemies | `SandevistanEnabled` | `true` | Activa la designación enemiga |
| Enemies | `SandevistanChance` | `0.10` | Una tirada por enemigo al aparecer |
| Cyberpsychosis | `Enabled` | `true` | Activa el evento |
| Cyberpsychosis | `Chance` | `0.05` | Probabilidad por activación |
| Cyberpsychosis | `PlayerSpeedRatio` | `1.15` | Reloj del jugador durante el evento |
| Cyberpsychosis | `DurationSeconds` | `262` | Solo respaldo si falta el clip |
| Trail | `Enabled` | `true` | Afterimages del jugador |
| Trail | `SampleInterval` | `0.03` | Segundos entre muestras |
| Trail | `AfterimageLifetime` | `0.5` | Segundos por copia |
| Trail | `AfterimageCount` | `40` | Copias simultáneas máximas |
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
| Performance | `Quality` | `2` | 1 baja, 2 equilibrada, 3 alta |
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

Verificado localmente para la integración actual de 2.38.1:
- `./package.sh` completó una compilación fresca con **0 errores y 0 advertencias**.
- `out/Sandevistan-2.38.1.zip` superó la validación de fuente/layout y contiene exactamente los 10 archivos requeridos, sin PDB, deps JSON, cfg ni ensamblados propietarios.
- El transpiler selectivo de monedas pasó un harness Mono offline: `StartCheckingSpeed`, `ReflectRevolver` y `PiercingShotCheck` se reescribieron; `GetDeleted` y `TripleTime` quedaron intactos.

No establecido para la integración actual de 2.38.1:
- Pose de afterimages del jugador/enemigos, arma/accesorios y escala lineal 1×/2×/3×.
- Temporización de ricochet de monedas y callbacks del beam en el reloj de armamento.
- Ancho y posición de la estela enemiga en cada modelo.
- Final natural del audio de cyberpsicosis y muerte con el clip recortado a 244.75 segundos.
- Limpieza del loop de slide en todas sus rutas y valores/controles del overlay Thorn.
- Gameplay y cámara de Clash.

Compilar e instalar no demuestra el comportamiento en runtime. La lista anterior marca el límite actual de verificación.

## Estructura

```text
assets/                 WAV fuente distribuidos junto al DLL (Git LFS)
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
