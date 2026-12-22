# Changelog

## 2.38.1 — documentación separada para repo y jugadores

- **GitHub:** `README.md` conserva la documentación técnica completa; `README.thunderstore.md` contiene una guía sencilla para jugadores.
- **Thunderstore:** `package.sh` empaqueta `README.thunderstore.md` como `README.md` en la raíz del ZIP, sin añadir archivos. El paquete sigue conteniendo exactamente los mismos 10 archivos.
- **Validación:** `Scripts/validate_release.py` comprueba la presencia de la documentación de jugador y la versión **2.38.1**; se verificó la construcción y el contenido real del ZIP.
- Sin cambios funcionales del mod respecto a **2.38.0**; la subida es una actualización de documentación y empaquetado.

## 2.38.0 — versión publicada

- **Afterimages:** se retiró el procesamiento CPU de vértices/normales que producía errores `isReadable` y tirones. Las partes skinned usan `BakeMesh(useScale: true)` y conservan la escala del padre; las estáticas comparten su malla sin leerla. `AfterimageScale` es lineal: **1 = jugador, 2 = doble, 3 = triple**. Al desactivar, los ghosts activos vuelven al pool y las armas se rebasan solo dentro de la jerarquía del jugador. Pose, arma y escala requieren nueva validación visual.
- **Monedas y armamento:** `CoinInteractionPatch.cs` mueve solo `StartCheckingSpeed`, `ReflectRevolver` y `PiercingShotCheck` al reloj de armamento. El scheduler conserva reemplazo por nombre y `CancelInvoke`, evitando callbacks duplicados; física, borrado y otras ventanas de la moneda permanecen intactos. Falta verificación en partida.
- **Enemigos:** `SandevistanEnemyAfterimage.cs` sustituye la cinta por siluetas reales de pose solo con Sandevistan activo. Comparte intervalo, vida, cantidad, spacing, opacidad, intensidad, fade, offsets, rotación, escala, paleta y calidad con el jugador; limita el coste a intervalo ≥0.05 s y 2–12 snapshots por enemigo. Se normaliza `Enemy.defaultSpeed`, se cancelan invokes pendientes al desactivar y se amplía la corrección `Animator.speed`→Rigidbody a Ferryman, Gutterman, Mannequin, Mindflayer y Minotaur. Falta validación visual e IA en partida.
- **Audio:** `cyberpsichosis.wav` se recorta de 262.246 s a 244.751 s eliminando 17.495 s de cola casi silenciosa (umbral PCM 128 + 0.25 s de margen); el original queda preservado fuera del paquete. `SlideAudioCleanupPatch.cs` detiene fuentes de scrape, frictionless slide y oil-slide al terminar el slide o desactivar, sin tocar otros sonidos. Ambos requieren confirmación en partida.
- **Overlay Thorn:** nuevo `SandevistanEnergyHudModule`, un `BoundedValueHudModule` público descubierto automáticamente por Thorn. Muestra energía/cuenta atrás y estados activo/recarga/cyberpsicosis con posición, estilo, color y configuración nativos del cliente Thorn. El antiguo panel de energía OnGUI y sus opciones `HUD.Enabled`/`HUD.AccentColor` fueron eliminados: Thorn es la única barra de energía.
- **Sincronización de ajustes:** Thorn expone 37 de 43 entradas. Los cambios BepInEx/Configgy de `Enemies` y `Cyberpsychosis` ya no caen en el caso desconocido de `SetSetting`, sin añadir controles Thorn nuevos. Los defaults de colores de Thorn se alinean con el plugin y la plantilla.
- **GUID y configuración:** el plugin pasa a `com.sadevgod.sandevistan`; la plantilla y la ruta runtime pasan a `com.sadevgod.sandevistan.cfg`. Si el destino nuevo no existía al iniciar, el plugin importa los valores legacy compatibles, conserva el archivo antiguo y convierte `AfterimageScale` de la escala cuadrática anterior a la lineal. Si el destino ya existe, no lo sobrescribe. La documentación incluye además una copia manual segura solo cuando el destino no exista.
- **Producción:** `package.sh` compila en fresco por defecto con `INSTALL=0`, admite `BUILD=0` explícito, valida GUID/versión/plantilla y exige un ZIP con la DLL, cuatro WAV, documentación, icono y manifest, sin PDB, `.deps.json` ni `.cfg`. `build.ps1` comprueba también `UnityEngine.AIModule.dll` y se documenta como build-only.
- **Estado de entrega:** publicada en Thunderstore. `./package.sh` compiló la integración con 0 errores y 0 advertencias y validó el ZIP de 10 archivos. El transpiler selectivo de monedas pasó su harness Mono offline. Las pruebas visuales y de comportamiento dentro de ULTRAKILL siguen pendientes.

## 2.37.1 — audio externo restaurado

- Se revierte el embebido de 2.37.0: los cuatro WAV vuelven a distribuirse junto a `Sandevistan.dll` y `ReadWavBytes` solo lee archivos locales. El DLL vuelve a ~146 KB y no contiene recursos de audio.
- `build.sh` con `INSTALL=1` copia la DLL y los cuatro WAV, y verifica ambos byte-identical. `package.sh` los incluye en `plugins/Sandevistan/`.
- Se actualizan README, guía de instalación, THIRD_PARTY y la validación de CI para exigir audio externo.
- Compilación con 0 errores/0 advertencias; DLL verificada sin recursos embebidos con `monodis --manifest`.

## 2.37.0 — audio embebido en el ensamblado

- Los cuatro WAV (`sandevistan_start`, `sandevistan_active`, `sandevistan_end`, `cyberpsichosis`) pasan a ser recursos embebidos (`EmbeddedResource`) dentro de `Sandevistan.dll`; ya no se copian junto al plugin.
- El cargador lee los bytes con `Assembly.GetManifestResourceStream` y los decodifica con el mismo parser PCM 16-bit hacia `AudioClip.Create` + `SetData`. Si existe un WAV del mismo nombre junto al DLL, ese archivo tiene prioridad y sustituye al recurso embebido.
- `build.sh` / `build.ps1` solo instalan o copian la DLL; `INSTALL=1` verifica la DLL byte-identical.
- Coste: el DLL crece a ~47,8 MB y la pista de cyberpsicosis decodifica ~92,5 MB de PCM en RAM al cargar (igual que antes, cuando el archivo estaba presente).
- Compilación con 0 errores/0 advertencias. Recursos verificados con `monodis --manifest`: 4 entradas `Sandevistan.Assets.*`.

## 2.36.1 — retiro del modelo 3D dorsal

- Se elimina por decisión del usuario todo el uso de sandevistan.glb: loader GLB, anclaje a spine.003, cambio de emisión, materiales especiales de afterimages, referencia Newtonsoft y empaquetado/instalación del asset.
- El archivo original se conserva sin cambios en assets, pero no se carga. La copia instalada fue retirada y la DLL no contiene tipos SandevistanBackDevice/Gltf.
- Compilación e instalación byte-identical con 0 errores/0 advertencias.
- **Empaquetado de producción:** repositorio público con licencia MIT, WAV en Git LFS, build sin auto-instalación ni autoarranque, plantilla de configuración sincronizada con los valores reales del código y versión del plugin alineada con este changelog.


## 2.36.0 — Clash local, dispositivo dorsal y corrección de afterimages

- **Clash / Platformer:** Sandevistan resuelve el actor local mediante PlayerTracker, cambiando entre NewMovement y PlatformerMovement sin conservar un Rigidbody antiguo. La cámara de Clash usa PlatformerMovement.platformerCamera para FOV y filtro. Los métodos de PlatformerMovement que realmente usan reloj o Rigidbody reciben scope local, conversión de fuerzas y reloj de movimiento, incluidos Update, FixedUpdate, Jump, Dodge, Spin y Slam. TimeSince se restaura al desactivar y la muerte de cyberpsicosis usa Explode(ignoreInvincible: true) en Clash. No se modifican NetworkPlayer ni rigs remotos; Polarite no está instalado y no se declara sincronización de red.
- **Dispositivo dorsal:** nuevo loader GLB interno para sandevistan.glb, sin dependencias de modelos externas. Conserva 31 submeshes/materiales y KHR_materials_emissive_strength, combina una sola malla, recentra por bounds y ancla a spine.003 en layer 30. El renderer queda disponible para las afterimages. GLB instalado byte-identical; atribución CC BY 4.0 en THIRD_PARTY.md.
- **Afterimages (comportamiento histórico de esta build):** captura plana por renderer con posición, rotación y escala del momento; no reconstruye huesos ya horneados. En aquella versión la escala 1 se calibraba al tamaño que antes correspondía a 0.3206244; esta calibración quedó sustituida por la escala lineal de 2.38.0. Las partes skinned usaban BakeMesh(useScale: true) y escala unitaria; arma, tamaño y alineación requerían confirmación visual.
- **Rendimiento:** la resolución del jugador usa las instancias locales de NewMovement/PlatformerMovement en vez de barrer assemblies y FindObjectsOfType. Los parches de Platformer se filtran por IL y el dispositivo solo reintenta su anclaje a 1 Hz hasta disponer del esqueleto.
- **Cyberpsicosis dirigida por audio:** loop desactivado y muerte al final natural del AudioSource, no por un temporizador independiente. Se detecta primero el inicio real y se ignoran pausa/AudioListener.pause/Time.timeScale=0 para no confundirlas con el final. El HUD descuenta desde AudioSource.time. El temporizador configurado solo es fallback si falta el clip. Registra el final natural y elapsed/audioSamples/clipLength al morir.
- **Escala y colores del dispositivo:** compensa spine.lossyScale para mantener una altura aproximada de 0.85 unidades antes del escalado del trail y evita offsets de espalda multiplicados por V1. Las afterimages usan clones cacheados de los materiales originales; las piezas negras/grises ya no se aplastan en una superficie verde. La emisión verde/roja y el anclaje inactivo se conservan.
- **Dispositivo con estado:** conserva sus materiales negro/gris originales; la emisión es verde con Sandevistan activo y roja apagado. Se ancla al descubrir el modelo, incluso antes de la primera activación. En afterimages recibe un tinte verde propio intenso para no perderse en el gradiente del cuerpo.
- **Pivote y dispositivo:** el trail escala alrededor del origen del modelo third-person, no del transform del jugador a los pies; así evita hundirse al aumentar escala. El dispositivo solo se ancla al spine.003 dentro del mismo _playerModelRoot capturado, no a otra jerarquía de brazos/cámara.
- **Escala de afterimages en Clash (comportamiento histórico de esta build):** se conservaba 1 como tamaño calibrado y los valores superiores expandían cuadráticamente; 3 producía 3× la escala visual máxima anterior. La escala lineal de 2.38.0 sustituye ese comportamiento. La cámara de Clash pasó a buscar Camera en platformerCamera y sus hijos, con fallback a Camera.main, para que el filtro no quedara sin objetivo.
- **Trail enemigo:** el ancho ya no es una constante para todos. Se calcula desde los bounds reales del modelo (12% de su altura), el punto de emisión sigue su centro y el TrailRenderer queda desacoplado de la escala del transform enemigo. Material unlit con fallback; no se modifica la escala del enemigo.
- Compilación e instalación byte-identical con 0 errores/0 advertencias. Harness Harmony offline: Update, FixedUpdate, Spin y Slam OK. Pruebas visuales de arma/tamaño/dispositivo, trail enemigo y gameplay Clash pendientes.


## Notas históricas sin versión asignada — designación persistente y armamento a velocidad real

> Esta sección era el antiguo encabezado «Próxima build». Se conserva como historial de desarrollo posterior a 2.36.0, no como una versión publicada independiente ni como trabajo aún pendiente.

- **Designación al aparecer:** se elimina el sorteo global al activar y las repeticiones cada 2 s. `EnemyIdentifier.Awake` realiza una única tirada por enemigo con `RandomNumberGenerator` (entropía del sistema operativo), por defecto 10%. `SandevistanEnemyDesignation` conserva el resultado durante toda la vida de ese enemigo; activar, desactivar o volver a activar no lo cambia. `Start` solo reintenta la aplicación tras inicializar referencias, nunca la tirada.
- **Todos los designados:** al activar Sandevistan se boostean todos los enemigos designados vivos, sin límite de uno ni filtros de visibilidad o distancia. Los que aparecen durante el efecto se aplican inmediatamente tras su inicialización. Al desactivar se restauran los boosts pero no se borran las designaciones. Durante cyberpsicosis el reloj enemigo es la mitad del ritmo del jugador.
- **Armamento a 1.0 real:** puños, armas, disparos, cargas y recargas tienen un reloj independiente que no hereda `PlayerSpeedRatio = 0.95` ni el multiplicador de cyberpsicosis. Incluye `deltaTime`, `fixedDeltaTime`, `time`, `fixedTime`, `TimeSince`, `WaitForSeconds` e `Invoke`. Las pausas reales siguen deteniendo el reloj.
- **Whiplash / HookArm:** se cubren `Update`, `FixedUpdate`, `SemiBlockCheck` y `UpdateLineRendererPositions`, con scope de velocidad y fuerzas del jugador. El transpiler selectivo preserva las dos lecturas que alimentan `NewMovement.ForceAddAntiHP`; las otras tres lecturas de `FixedUpdate` pasan al reloj de armamento.
- **Invoke sin ambigüedad:** los callbacks usan `Type.EmptyTypes`, por lo que `Invoke("ShootSaw")` selecciona `ShootSaw()` y no falla por la existencia de `ShootSaw(bool)`.
- **Corrección runtime de movimiento:** el diagnóstico mostró `NavMeshAgent.speed/desiredVelocity=1900` pero velocidad real creciendo solo de 0.03 a 0.87. Se añade conversión de `NavMeshAgent.acceleration` con `factor²` y restauración. La prueba siguiente confirma `desired≈1150` y `velocity≈1150–1209`, por lo que el desplazamiento del agente ya alcanza su objetivo en runtime.
- **Salto Filth:** el pico inicial 3358.73 corresponde al impulso correcto `sqrt(25²+25²)×95`, no a doble impulso. La doble conversión posterior estaba en `ZombieMelee.Update`: `Animator.speed` ya acelerado volvía a multiplicarse al escribir `Rigidbody.velocity` (runtime 247968.70). Solo los métodos físicos confirmados de `ZombieMelee`, `Guttertank` y `ZombieProjectiles` leen ahora la velocidad base del animador; los demás usos no cambian. Se añade gravedad nativa faltante `Physics.gravity × (factor²−1)` fuera de suelo y sin `CustomGravity` activo.
- **Proyectiles:** se elimina el segundo parche Harmony con `__state` incompatible y el escalado redundante `speed/turnSpeed`. Un solo scope/transpiler cubre tiempo y velocity sin `factor²`.
- **Cancelación enemiga:** `InvokeEnemy` registra sus esperas y `CancelInvoke`/`CancelInvoke()` las cancelan realmente; `CheckThatJumpStarted` ya no debería reaparecer después de `JumpEnd`.
- **Bases de movimiento:** `ConfigureSpeed` y `ApplySpeedModifiers` recapturan velocidad, aceleración y animador base para respetar dificultad y modificadores.
- **Estelas:** los proyectiles con `TrailRenderer` existente reciben la estela Sandevistan en un objeto hijo propio, evitando el `NullReferenceException` de Unity.
- Build compilada e instalada byte-identical con 0 errores/0 advertencias. La elección persistente y la aceleración del agente tienen evidencia runtime; salto, proyectiles, gancho y cadencia real requieren nueva validación dentro de ULTRAKILL.

## 2.35.0 — reloj enemigo completo, afterimage jerárquico, rendimiento y cyberpsicosis

- **Enemigo con Sandevistan:** el atributo `SandevistanEnemyBoost` ahora tiene reloj absoluto propio y cubre `deltaTime`, `fixedDeltaTime`, `Time.time`, `Time.fixedTime`, `TimeSince`, `Invoke` y `WaitForSeconds` en métodos y corutinas que usan esas APIs. `ZombieMelee` queda cubierto también en `DiveCheck`, `JumpStart`, `TrackTick` y `MouthClose`, fuera del antiguo alcance limitado a Update/FixedUpdate/LateUpdate. El enemigo usa siempre el mismo `PlayerDeltaFactor` que el jugador, también durante cyberpsicosis, y queda detenido durante una pausa real.
- **Selección y restauración:** los proyectiles boosteados ya no bloquean el sorteo de un nuevo enemigo. El boost se aplica después de reducir el mundo, conserva velocidad de agente/animador después de la IA y reconvierte `TimeSince` al salir. El tinte usa materiales instanciados y restaura solo los slots que todavía contienen esos clones, sin reemplazar el `MaterialPropertyBlock` ni materiales nuevos aplicados por heridas o muerte.
- **Afterimage arma/mano:** el asset confirma que arma y brazo comparten huesos bajo transforms con escalas anidadas `2.47 → 0.045 → 100`. Se reemplaza el clon plano por una jerarquía de transforms equivalente a la del modelo original. Las mallas skinned conservan su escala horneada y las estáticas su escala local. El diagnóstico ahora incluye `srcCenter` y `ghostCenter` para verificar alineación real, no solo `srcPos = ghostPos`.
- **Ajustes manuales del trail:** nuevos `AfterimageOffsetX/Y/Z`, `AfterimagePitch/Yaw/Roll` y `AfterimageScale`, neutros por defecto. Se pueden escribir directamente como números en Thorn y en el `.cfg`; se quitaron los `Range` que convertían los valores de Thorn en sliders.
- **Configuración simplificada:** `JumpPowerScale`, `WallJumpPowerScale` y `GravityScale` dejan de exponerse y quedan integrados en 1.0. Se retiran secciones heredadas y claves huérfanas que ya no leía el código (`Player`, `Weapons`, `General`, offsets viejos del trail y ratios duplicados).
- **Cyberpsicosis:** probabilidad de activación subida de 1% a **5%** en defaults y configuración activa.
- **Muerte al terminar:** `GetHurt` pone daño a cero con el cheat Invincibility incluso usando `ignoreInvincibility`, y los assists también pueden anularlo. El evento suspende ambos solo durante esa llamada, los restaura inmediatamente y, si la muerte aún no queda registrada, activa directamente la secuencia y el estado de muerte.
- **Rendimiento:** los parches enemigos se filtran por IL para interceptar solo métodos/corutinas que realmente usan reloj o Rigidbody, evitando wrappers Harmony en métodos irrelevantes. Los operandos `MemberRef` se resuelven antes de compararlos, para no descartar llamadas a Unity. `BakeMesh` solo se ejecuta para renderers visibles; ya no se hornean todas las variantes inactivas del arma en cada afterimage.
- **FOV y timers:** Sandevistan usa `DefaultExecutionOrder(10000)` para aplicar su offset después del controlador de cámara. Los `TimeSince` de armas también se rebasan al cambiar de escena.
- Compilado e instalado byte-identical con 0 errores/0 advertencias. Rendimiento, alineación del arma, reloj enemigo y muerte en runtime pendientes de prueba.

## 2.34.0 — FOV compatible con zoom, Impact Hammer y estela enemiga

- **Railcannon / FOV:** `UpdateCameraFov` imponía un FOV absoluto en cada `LateUpdate`, incluso con `SandevistanFov = 0`. El filtro se actualizaba antes con el FOV reducido del zoom y después el mod devolvía la cámara al valor original: por eso el filtro se achicaba pero la visión no. Ahora el FOV se deja intacto cuando el efecto está en cero y el pulso activo suma/resta únicamente su propio offset, sin imponer un valor absoluto ni pelear con otros mods.
- La configuración real tenía `Camera.SandevistanFov = 0`, así que el efecto estaba desactivado. Se restaura al valor reducido de **2°** en la configuración instalada y en los defaults, dentro del rango 0–4.
- **Impact Hammer (`ShotgunHammer`):** `TimeSince` lee `Time.time` internamente, por lo que `pulledOut`, `tierDownTimer` y otros bloqueos seguían al 1% aunque `deltaTime`, `Invoke` e `ImpactRoutine` ya estuvieran parcheados. Las operaciones `TimeSince.op_Implicit` de las armas y sus corutinas ahora usan el reloj absoluto del jugador. Al desactivar, los campos `TimeSince` de las armas se reconvierten al reloj del mundo para no dejar cooldowns negativos o congelados.
- **Enemigo visible:** el boost anterior no tenía señal visual y podía elegir enemigos fuera de cámara. Ahora prefiere enemigos visibles, aplica un tinte magenta mediante `MaterialPropertyBlock` (con restauración del bloque original) y añade una estela propia con gradiente **magenta → morado → rojo**.
- **Proyectiles/ataques:** la inspección completa del assembly confirmó que `Projectile.sourceWeapon` solo se asigna en la escopeta del jugador; la herencia anterior no funcionaba para disparos enemigos. Los proyectiles no pertenecientes al jugador ahora heredan el boost del enemigo acelerado más cercano al aparecer (hasta 12 m), con la misma estela y reloj. `playerBullet` queda excluido.
- Diagnóstico ampliado: al elegir enemigo se registran factor, presencia de agente/animador, número de rigidbodies y renderers marcados; los proyectiles que heredan también quedan registrados con `DebugLog=true`.
- Alcance pendiente de verificación runtime: el reloj de IA enemiga sigue limitado a la cobertura Harmony ya existente; esta versión no declara parcheadas todas sus corutinas o ataques no-per-frame.
- Compilado e instalado byte-identical con 0 errores/0 advertencias. Verificación visual y de comportamiento en partida pendiente.

## 2.33.0 — compatibilidad con ImprovedCameraMovement y boost de enemigos efectivo

- **ImprovedCameraMovement** (`ukmod_improvedcamera.dll`, presente en `BepInEx/plugins/namjainapananan-ImprovedCameraMovement`): sus springs, shake y view-roll se calculan desde `CameraController.LateUpdate` con el reloj del mundo, así que la recuperación y las animaciones quedaban casi congeladas. Ahora todos sus métodos de instancia usan el reloj del jugador (`deltaTime`, `fixedDeltaTime`, `Invoke` y también `Time.time`/`Time.fixedTime`). Se registra `ImprovedCameraMovement compatibility: N methods moved to the player clock.`
- Nuevo reloj absoluto del jugador `PlayerTime`/`PlayerFixedTime`: arranca en `Time.time` al activar y avanza a `PlayerDeltaFactor`; fuera de Sandevistan devuelve el tiempo normal del juego.
- **Enemigos que nunca tenían Sandevistan:** el boost solo se sorteaba al activar, así que los enemigos spawneados con Sandevistan ya activo nunca lo recibían. Ahora se vuelve a sortear **cada 2 s** mientras está activo si no hay ningún enemigo boosteado vivo, sin borrar el boost existente.
- Diagnóstico del sorteo con `DebugLog=true`: `Enemy Sandevistan roll failed: X >= chance` y `...no living enemies are available`, además del mensaje cuando un enemigo sí lo recibe.
- Compilado con 0 errores/0 advertencias e instalado byte-identical. Verificación en runtime pendiente.

## 2.32.0 — enemigo con Sandevistan y volumen del loop

- **Volumen:** el loop `sandevistan_active` pasa de ×0.35 a **×0.85** del volumen configurado (también en `ApplyAudioSettings`). `cyberpsichosis.wav` queda al 100% del volumen configurado (Unity no admite más de 1.0 en `AudioSource.volume`).
- **Enemigo con Sandevistan (10%):** al activar, si `Enemies.SandevistanEnabled` está activo, hay 10% de probabilidad (`Enemies.SandevistanChance = 0.10`) de que un enemigo vivo al azar reciba su propio Sandevistan hasta que el jugador desactive el suyo o cambie de escena. Se registra en el log: `Sandevistan: an enemy also activates Sandevistan -> <nombre>`.
- Ese enemigo corre en el reloj del jugador: `deltaTime`/`fixedDeltaTime` acelerados, `Animator.speed` y `NavMeshAgent.speed/angularSpeed` escalados, y conversiones de `Rigidbody.velocity`/`AddForce` dentro de su scope (igual que el jugador). Al desactivar se restauran los valores originales.
- **Proyectiles:** un `Projectile` cuyo `sourceWeapon` pertenece al enemigo boosteado hereda el boost al hacer `Start`, y su `speed`/`turnSpeed` se escalan durante `Update`/`FixedUpdate`.
- **Cyberpsychosis:** mientras dura el evento de 262 s, el enemigo boosteado va a **la mitad** de la velocidad del jugador (`PlayerDeltaFactor * 0.5`) en vez de a la misma.
- Cobertura: las clases base `Enemy`/`EnemyScript` se parchean completas; los enemigos concretos en `Update`/`FixedUpdate`/`LateUpdate`. Los `Grenade` y los beams hitscan no reciben boost de proyectil en esta versión.
- Compilado con 0 errores/0 advertencias e instalado byte-identical (sha256 `8b73985a…`). Verificación en runtime pendiente.

## 2.31.0 — flash de pantalla y HUD en el reloj del jugador

- **Causa real del flash que no desaparecía:** no era `FlashImage`. El parry llama `TimeController.ParryFlash()`, que enciende el objeto de flash y lo apaga con `Invoke("HideFlash", delay)`; el hit-stop se restaura desde una corutina con `WaitForSeconds`. Ambos seguían en el reloj del mundo (×0.01), así que el blanco quedaba ~100× más tiempo. `TimeController` ahora está parcheado con el reloj del jugador (incluye su corutina `ContinueTime`).
- **Protección del timeScale:** `TimeController.RestoreTime` y su `Update` escriben `Time.timeScale` directamente. Al acelerar su restauración podían pisar el ratio de Sandevistan, así que esos métodos llevan un postfix que re-aplica el ratio del mod sin capturar esos valores como nueva base.
- **HUD lento (vida, stamina, estilo, cargas):** se añaden a la lista de reloj del jugador `StaminaMeter`, `HealthBar`, `StyleHUD`, `PowerUpMeter`, `RailcannonMeter`, `HeatResistance`, `ScreenBlood`, `FlashingText`, `HudMessage`, `HudMessageReceiver`, `ImageFadeIn`, `ScaleNFade`, `PooledSplash`, `LevelNamePopup`, `Crosshair`, `HudOpenEffect` y `FadeOutBars`, incluidas sus corutinas anidadas. Sus `deltaTime`, `Invoke` y `WaitForSeconds` ya no van al 1%.
- Diagnóstico: con `DebugLog=true` se registra `Player feedback timing: <tipo> methods=N coroutines=M` por clase parcheada.
- Compilado con 0 errores/0 advertencias e instalado byte-identical (sha256 `423ee06a…`). Verificación en runtime pendiente.

## 2.30.0 — cargas de armas, cohete montado, zoom y flashes

- **Impact Hammer / cargas y enfriamientos de armas.** Las clases de armas ya usaban el reloj del jugador para `Time.deltaTime` y `WaitForSeconds`, pero sus `MonoBehaviour.Invoke(metodo, delay)` seguían en el reloj del mundo (×0.01): los callbacks de carga, impacto y recarga tardaban ~100× más. Ahora `Invoke` se reescribe a una espera en el reloj del jugador (`PlayerWaitForSeconds` + invocación por reflexión), ejecutada por el plugin para no fallar si el arma está desactivada. Cubre `ShotgunHammer` (impact hammer), `Shotgun`, `Revolver`, `Nailgun`, `RocketLauncher`, `Railcannon` (añadida), `WeaponCharges`, `GunControl`, `FistControl` y `Punch`.
- **Cohete montado.** `Grenade.FixedUpdate` reescribe `rb.velocity` desde `rocketSpeed` en cada paso, así que mientras `playerRiding` es true se multiplica `rocketSpeed` por `PlayerToWorldSpeedFactor` (≈95 con mundo al 1%) y se restaura al salir del método. Sus lecturas de `Time.deltaTime`/`fixedDeltaTime` usan el reloj del jugador **solo mientras está montado**; cualquier otro cohete o granada sigue en tiempo del mundo. Al bajarse, el cohete vuelve a su velocidad normal.
- **Zoom del railcannon.** `CameraController` interpolaba el FOV con `Time.deltaTime` del mundo; ahora está en la lista de clases con reloj del jugador, así que el zoom entra y sale a velocidad normal.
- **Destellos de pantalla.** `FlashImage` desvanecía con `Time.deltaTime` del mundo, por eso el blanco del parry/daño se quedaba pegado. Ahora desvanece en el reloj del jugador. (`ParryFlash` es un componente vacío/marcador en esta versión del juego.)
- Compilado con 0 errores/0 advertencias e instalado byte-identical (sha256 `cbdf6da1…`). Verificación en runtime pendiente.

## 2.29.0 — evento Cyberpsychosis

- Nuevo audio `cyberpsichosis.wav` (PCM 16-bit estéreo 44.1 kHz, ~262 s) cargado desde la carpeta del plugin; se añadió al `.csproj` y al `build.sh` para que se instale junto a los demás WAV.
- Al activar Sandevistan hay **1% de probabilidad** de cyberpsicosis (`Cyberpsychosis.Chance = 0.01`, configurable).
- Durante el evento el jugador pasa de `PlayerSpeedRatio` 0.95 a **1.15** (`Cyberpsychosis.PlayerSpeedRatio`), usando el mismo reloj del jugador que el resto del mod.
- El audio de activación y el loop activo usan `cyberpsichosis.wav` en lugar de `sandevistan_start/active.wav`, a volumen completo y pitch 1. No se reproduce como one-shot además del loop para evitar que suene duplicado.
- Duración **obligatoria de 262 s** (`Cyberpsychosis.DurationSeconds`): la tecla de toggle no lo cancela y la energía no se recarga durante el evento.
- Al terminar ese tiempo el jugador **muere**: se desactiva Sandevistan y se llama `NewMovement.GetHurt(99999, false, 0f, false, instablack: true, 0f, ignoreInvincibility: true)`, firma verificada en el `Assembly-CSharp` instalado (7 parámetros).
- El cambio de escena y la descarga del plugin restauran el estado y cancelan el evento.
- Compilado con 0 errores/0 advertencias e instalado byte-identical (sha256 `e5cfe13f…`), WAV verificado byte-identical. Comportamiento en runtime pendiente de prueba.

## 2.28.4 — escala de afterimages y paleta Edgerunners

- El log de la 2.28.3 mostró `ghostBounds=(0,0,0)` en todas las partes skinned: `BakeMesh(mesh, true)` dejaba mallas sin bounds válidos. Se vuelve a `BakeMesh(mesh)` (usa `useScale=false`, la malla ya trae la escala del transform) y se añade `RecalculateBounds()`.
- Coherente con ese modo, las partes skinned del afterimage ahora usan `localScale = Vector3.one` (antes se les aplicaba `lossyScale` encima de una malla ya escalada). Las partes no skinned conservan `lossyScale` porque comparten el mesh asset sin escalar.
- Diagnóstico ampliado en la primera captura: `bakedVerts`, `bakedLocalBounds`, `srcBounds`, `ghostBounds`, `srcPos`, `ghostPos` y `lossyScale` por parte, para comparar tamaños y posiciones numéricamente.
- Paleta del trail estilo Cyberpunk Edgerunners: amarillo `#FFF45E` → verde `#3DFF6E` → cian `#17C8FF` → violeta `#B44BFF` (antes cian/verde/azul/verde). El tinte extra por velocidad se suavizó (0.45 → 0.25) para no apagar el arcoíris.
- Filtro de cámara `#3CE87C` (verde) y ambiente `#0B2E1E` (verde oscuro), antes azul `#14AEEB` / `#041A2B`. Valores actualizados también en `BepInEx/config/com.dark.sandevistanreborn.cfg`, porque BepInEx conserva los valores ya guardados.
- Compilado con 0 errores/0 advertencias e instalado byte-identical (sha256 `d13c14cf…`). Verificación visual en runtime pendiente.

## 2.28.3 — afterimages: escala duplicada del arma

- Corregido el arma gigante/desplazada del afterimage. `SkinnedMeshRenderer.BakeMesh(mesh)` usa `useScale=false` por defecto: la malla horneada **ya incluye la escala del transform** (documentación oficial de Unity). El código aplicaba además `lossyScale` al clon, duplicando el factor. El revólver third-person es un caso extremo: `StandardRevolver_NewArm` tiene escala 0.045 y `Revolver_Body` escala 100 (lossyScale ≈ 9.45), así que el arma salía ~9.45× más grande y corrida respecto del cuerpo.
- Ahora se usa `BakeMesh(mesh, true)`, que compensa la escala del transform y devuelve la malla en espacio local sin escalar; el `lossyScale` del clon vuelve a ser el correcto.
- Diagnóstico nuevo: en la primera captura tras activar, `DebugLog=true` registra por parte `Afterimage part <nombre> srcBounds=… ghostBounds=… srcPos=… ghostPos=… lossyScale=…`. `srcBounds` y `ghostBounds` deben tener tamaños parecidos.
- Compilado con 0 errores/0 advertencias e instalado byte-identical (sha256 `f048fe49…`). Verificación visual en runtime pendiente.

## 2.28.2 — afterimages con pose real y arma en la mano

- Corregida la T-pose de las afterimages. El modelo `v1_combined` tiene `Animator.cullingMode = CullUpdateTransforms` y está en la capa 30, que la cámara first-person no renderiza (máscara `0x8fd2dfd7`): el Animator nunca escribía los huesos y `SkinnedMeshRenderer.BakeMesh` capturaba el bind pose. Mientras Sandevistan está activo el Animator del jugador usa `AlwaysAnimate` y los SkinnedMeshRenderer fuente usan `updateWhenOffscreen = true`; ambos se restauran al desactivar, cambiar de escena o descargar.
- Corregida el arma flotando delante de la cámara. La cámara del jugador está taggeada `Player`, no `MainCamera`, así que `Camera.main` es null y el filtro anterior nunca excluía nada: se capturaba el viewmodel de `Player/Main Camera/Guns`. Ahora las afterimages se generan solo desde la raíz del modelo del jugador (`v1_combined`, localizada por su Animator + SkinnedMeshRenderer), por lo que el arma que aparece es el modelo third-person real bajo `forearm.R`, es decir, en la mano del afterimage.
- La cámara para el recorte de afterimages cercanos se resuelve desde la jerarquía del jugador en lugar de `Camera.main`.
- Diagnóstico: con `DebugLog=true` se registra `Afterimage sources: modelRoot=… renderers=… camera=… skinnedOffscreenForced=…` al activar.
- Evidencia de jerarquía extraída de `campaign_scenes_level0-1.bundle` y `models.bundle` (UnityPy): `Player/GroundCheck/v1_combined/v1_mdl` (SkinnedMeshRenderer, 59 huesos), armas third-person `StandardRevolver_NewArm`, `ShotgunNewAnims`, `Nailgun New New`, `Railcannon`, `RocketLauncher`, `AltRevolver_NewArm`, `ImpactHammer`, `Sawblade Launcher` bajo `forearm.R`, activadas por `PlayerAnimations.UpdateWeapon()`.
- Compilado con 0 errores/0 advertencias e instalado byte-identical. Verificación visual en runtime pendiente.

## 2.28.1 — salto, control aéreo y temporizadores del jugador

- Corregido el salto: `NewMovement.Jump()` aplica `Rigidbody.AddForce(Vector3)`, cuya sobrecarga corta usa `ForceMode.Force`. El transpiler solo reescribía las sobrecargas con `ForceMode` explícito, así que el impulso se integraba en el reloj físico lento y el jugador lo leía multiplicado por el factor temporal: el salto efectivo quedaba en `factor²` (≈0.0001× con `EnemyWorldRatio=0.01`). Ahora se reescriben también `AddForce`, `AddForceAtPosition`, `AddRelativeForce`, `AddTorque` y `AddRelativeTorque` en su forma corta.
- Mismo arreglo para el control/fricción aérea de `NewMovement.Move()`, que también usa `AddForce(Vector3)`; antes el jugador "patinaba" casi sin aceleración aérea.
- `jumpCooldown` y `jumping` se liberan en el reloj real del jugador. ULTRAKILL usa `Invoke("JumpReady", 0.2)` / `Invoke("NotJumping", 0.25)`, que Unity ejecuta con `Time.timeScale`; a 1% tardaban ~20-25 s reales y bloqueaban saltos posteriores.
- Diagnóstico: `DebugLog=true` ahora escribe `Jump executed: cooldown=… jumping=… falling=… probe=… game=… heavyFall=… jumpPower=… scale=… | f=… vel=…` y `Restore velocity X -> Y phys=… factor=…` al desactivar.
- El `Speedometer` se mantiene sin normalizar: la lectura física alta (~1800) se conserva como detalle de "Mark 4".
- Compilado con 0 errores/0 advertencias e instalado byte-identical en `ULTRAKILL/BepInEx/plugins/Sandevistan`.

## 2.28.0 — compatibilidad con mods de movimiento

- Se detecta `Source-movement-ultrakill (bhop)` y se suspende su `ModEnabled` únicamente mientras Sandevistan está activo. Se restaura el estado anterior al desactivar el efecto, cambiar de escena o descargar el plugin.
- Motivo: Bhop guarda y restaura `Rigidbody.velocity` en los callbacks de `NewMovement.FixedUpdate`, mientras Sandevistan convierte esa velocidad entre el reloj lógico del jugador y el reloj físico del mundo. Esa mezcla podía volver a introducir la velocidad ya escalada y multiplicarla de nuevo.
- Se elimina `HookArm` de los tipos que reciben parches genéricos de tiempo y Rigidbody, para evitar la excepción observada en `HookArm.FixedUpdate`.
- Se elimina la detección errónea que trataba cualquier transpiler externo de `NewMovement` como si necesitara un proveedor de tiempo de The Timestopper.
- Se conserva la física nativa de Unity y el aislamiento de los Rigidbody enemigos y del escenario.
- No se añaden ajustes de salto, gravedad, aceleración, fuerza, fricción ni colisiones.

## 2.27.0 — física nativa y compensación limitada al jugador

- Se elimina la simulación global manual con `Physics.Simulate`.
- Se elimina el componente que recorría y escalaba los Rigidbody de enemigos y objetos del mundo.
- La escena vuelve al ciclo de física nativo de Unity (`FixedUpdate`). Los enemigos conservan sus fuerzas, saltos, gravedad y colisiones sin conversiones del mod.
- Se incorpora una conversión temporal exclusiva para el Rigidbody enlazado a `NewMovement`.
- Se compensa la gravedad integrada del jugador cuando ejecuta su lógica con un paso temporal distinto al del mundo.
- Se separa la conversión de `Force`/`Acceleration` de `Impulse`/`VelocityChange` al adaptar las llamadas de fuerza del jugador.
- La activación se cancela si no se puede resolver el Rigidbody real del jugador o si otro mod tomó el control de la simulación física.
- Se conservan las integraciones de Configgy y Thorn Core y todos los ajustes visuales y de audio de 2.26.0.
- No se añaden controles de salto, gravedad, aceleración, fuerzas, fricción ni colisiones.

## 2.26.0 — configuración Configgy + Thorn

- Se mantiene BepInEx `ConfigEntry` como fuente única de configuración.
- Configgy genera su menú automáticamente a partir de las entradas BepInEx del plugin; no se añade una dependencia directa a su DLL.
- Se añade un módulo nativo de Thorn Core con grupos de ajustes y sliders.
- Se sincronizan los valores entre Thorn y las entradas BepInEx, incluida la tecla de activación.
- Se amplían opciones de afterimages: intervalo, duración, cantidad, separación, opacidad, brillo, curva de desvanecimiento y cuatro colores; Thorn usa selectores de color y Configgy campos hexadecimales.
- Se exponen ratios temporales, capacidad/recarga, filtro de cámara, tinte ambiental, flash, FOV, HUD, calidad visual y volumen.
- Los cambios de volumen se aplican también al bucle de audio que ya está reproduciéndose.
- Thorn Core 0.5.0 se declara como dependencia obligatoria de esta compilación.

## 2.25.0 — física con simulación controlada

- Se retira el compensador manual de posición y gravedad del jugador.
- La simulación física se administra con `Physics.simulationMode = Script` y un paso fijo ejecutado después de los callbacks de gameplay.
- Se separa el escalado de rigidbodies del mundo del tiempo del jugador.
- Se conserva la compatibilidad de control con The Timestopper.
