# Sandevistan para ULTRAKILL

Mod de BepInEx 5 / Harmony que añade un efecto Sandevistan a ULTRAKILL: el mundo se ralentiza, el jugador conserva un reloj de movimiento independiente, ciertos enemigos reciben su propio Sandevistan y la activación puede disparar un evento raro de cyberpsicosis.

> **Estado:** el código compila con 0 errores y 0 advertencias. El comportamiento en runtime está verificado en parte dentro del juego; los puntos pendientes figuran en [Verificación](#verificación). Este repositorio no redistribuye ninguna DLL de ULTRAKILL, BepInEx ni Thorn.

## Características

### Control del tiempo
- Ratios temporales independientes para el mundo y el jugador. El mundo puede correr al 1% mientras el jugador conserva un reloj de movimiento configurable del 40–100%.
- La física del jugador mantiene los valores propios de ULTRAKILL. El mod convierte el Rigidbody del jugador entre el reloj físico ralentizado y el reloj lógico del jugador, incluida la gravedad y las llamadas `AddForce`/`AddTorque` según su `ForceMode`.
- Armas, puños, disparos, cargas, recargas y el gancho (whiplash) usan un reloj propio fijo en 1.0 real, independiente del ratio del jugador y de la cyberpsicosis.

### Enemigos
- Cada enemigo recibe **una sola tirada** con entropía del sistema operativo al aparecer. La probabilidad por defecto es **10%** y el resultado queda guardado durante toda la vida de ese enemigo; activar o desactivar Sandevistan no vuelve a sortearlo.
- Todos los enemigos designados vivos al activar reciben el boost, y los que aparecen durante el efecto se boostean tras inicializarse.
- Los enemigos boosteados usan el reloj del jugador, incluidos IA, corutinas, `Invoke`, `TimeSince`, animación y Rigidbody compatibles. Sus proyectiles heredan el boost, el tinte y una estela magenta/morada/roja.
- Durante la cyberpsicosis, los enemigos designados usan la mitad del ritmo del jugador.

### Cyberpsicosis
- Probabilidad de activación por defecto: **5%**.
- La canción de cyberpsicosis no se reproduce en loop. El jugador muere cuando el `AudioSource` termina naturalmente, no cuando vence un temporizador independiente.
- Las pausas no se interpretan como finalización. `DurationSeconds` solo actúa como respaldo si falta el clip.
- El evento fuerza la muerte incluso con Invincibility o assists activos durante la llamada que la provoca.

### Afterimages, cámara y HUD
- Estela de afterimages con muestreo, vida, cantidad, separación, opacidad, brillo, curva de desvanecimiento, gradiente de cuatro colores, offset, rotación y escala manuales.
- Filtro temporal de cámara, tinte ambiental del mundo, flash de activación y pulso de FOV opcional.
- HUD compacto de energía con color de acento configurable.
- Presets de calidad visual: baja, equilibrada y alta.

### Clash
- Soporte nativo de `PlatformerMovement` para el actor local de Clash: reloj de movimiento, fuerzas, `Spin`, `Slam`, animación y muerte por cyberpsicosis.
- No hay sincronización de red. No se modifican `NetworkPlayer` ni los rigs remotos.

## Requisitos

### Runtime
- ULTRAKILL con BepInEx 5.4.x.
- **Thorn Core 0.5.0** (`end_4-Thorn_Core`, GUID `com.github.end-4.thornClient`). Es una dependencia dura: el plugin no carga sin él. No hace falta instalar el paquete visual completo de Thorn.
- Configgy es opcional. Si está instalado, genera su menú a partir de las mismas entradas BepInEx.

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

Salida: `source/bin/Release/netstandard2.1/Sandevistan.dll`.

## Instalación

1. Instala BepInEx para ULTRAKILL.
2. Instala **Thorn Core 0.5.0** en el mismo perfil. Deja `ThornClient.dll` en su propia carpeta; no lo copies dentro de la carpeta de Sandevistan.
3. Copia `Sandevistan.dll` y los cuatro WAV (`sandevistan_start.wav`, `sandevistan_active.wav`, `sandevistan_end.wav`, `cyberpsichosis.wav`) a `BepInEx/plugins/Sandevistan/`. El plugin lee el audio de esa carpeta al iniciar; la DLL no contiene audio.
4. Configgy es opcional.
5. Comprueba que no haya otro `Sandevistan.dll` en otra carpeta de plugins.

## Configuración

El archivo BepInEx es `BepInEx/config/com.example.ultrakill.sandevistan.cfg`. Las mismas entradas se exponen en Thorn y, opcionalmente, en Configgy. El GUID `com.example.ultrakill.sandevistan` se conserva a propósito para no romper configuraciones existentes.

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
| Trail | `AfterimageScale` | `1` | 1 está calibrado; por encima crece cuadráticamente |
| Audio | `Volume` | `0.8` | Sonidos de activación, loop y desactivación |
| Camera | `SandevistanFov` | `2` | Grados; 0 lo desactiva |
| Performance | `Quality` | `2` | 1 baja, 2 equilibrada, 3 alta |
| Debug | `DebugLog` | `false` | Registro de diagnóstico |

Los colores aceptan `#RRGGBB`. Un valor inválido vuelve al color predeterminado de ese efecto.

## Compatibilidad

- **Source-movement-ultrakill (bhop):** mientras Sandevistan está activo, el mod desactiva temporalmente la entrada `ModEnabled` de ese mod y restaura el valor anterior al desactivar, cambiar de escena o cerrar el plugin. Ambos escriben la velocidad del Rigidbody del jugador; ejecutarlos a la vez reintroduciría una velocidad ya escalada.
- **Polarite / juego en red:** no soportado. El mod no sincroniza jugadores remotos ni modifica `NetworkPlayer`.
- **Configgy:** opcional; lee y escribe las mismas entradas BepInEx.
- **Thorn:** obligatorio en runtime y en compilación.

## Verificación

Verificado:
- `dotnet build` termina con 0 errores y 0 advertencias.
- La DLL instalada se compara byte a byte con la salida de compilación.
- Harness Harmony offline: `PlatformerMovement.Update`, `FixedUpdate`, `Spin` y `Slam` se parchean correctamente.
- El escaneo de fuentes no contiene tipos del modelo dorsal retirado ni referencias al loader GLB.

Pendiente de validación dentro del juego:
- Alineación de afterimages, alineación del arma y escala de la estela.
- Ancho y posición de la estela enemiga en cada modelo.
- Final natural del audio de cyberpsicosis y muerte.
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
build.ps1               Build de Windows
CHANGELOG.md            Historial de versiones
THIRD_PARTY.md          Avisos de terceros
```

## Licencia

Código fuente: MIT. Ver [LICENSE](LICENSE).

ULTRAKILL, BepInEx, HarmonyX y Thorn Core no se distribuyen aquí y conservan sus propios términos. Los audios y otros assets se detallan en [THIRD_PARTY.md](THIRD_PARTY.md).

## English

[Read in English](README.md)
