# Instalación

1. Instala BepInEx 5 para ULTRAKILL.
2. Instala **Thorn Core 0.5.0** (`end_4-Thorn_Core`) en el mismo perfil. Es una
   dependencia dura: Sandevistan no carga sin `ThornClient.dll`. No copies
   `ThornClient.dll` dentro de la carpeta de Sandevistan; Thorn Core debe
   permanecer en su propia carpeta.
3. Pulsa Y en el juego: el menú de configuración se genera a partir de las
   entradas BepInEx de Sandevistan.
4. Copia `Sandevistan.dll` y los cuatro WAV (`sandevistan_start.wav`,
   `sandevistan_active.wav`, `sandevistan_end.wav`, `cyberpsichosis.wav`)
   a `BepInEx/plugins/Sandevistan/`. El plugin lee el audio de esa carpeta al
   iniciar; la DLL no contiene audio.
5. Comprueba que no haya otra versión de `Sandevistan.dll` en otra carpeta de
   plugins.

Durante Sandevistan, el mod suspende temporalmente `Source-movement-ultrakill
(bhop)` si detecta que está activo, porque ambos modifican la velocidad del
Rigidbody del jugador. Al apagar Sandevistan restaura el estado previo.

## Configuración y Thorn

El GUID del plugin es `com.sadevgod.sandevistan`. La configuración runtime vive
en `BepInEx/config/com.sadevgod.sandevistan.cfg`.

El menú del mod permite editar las **61 entradas** BepInEx. Thorn expone **45
controles**; las otras 16 opciones siguen disponibles en el archivo BepInEx y
en el menú del mod, pero no tienen controles nativos en Thorn. Entre ellas hay
opciones de controles, enemigos, cyberpsicosis y efectos visuales. Ninguna
superficie expone opciones para modificar salto, gravedad ni fuerzas físicas
del jugador.

Thorn también descubre el widget **Sandevistan Energy**. Puedes activarlo,
moverlo y cambiar su estilo desde el HUD/cliente Thorn; muestra energía,
cuenta atrás y estados activo/recarga/cyberpsicosis. El antiguo panel OnGUI y
sus opciones `HUD.Enabled`/`HUD.AccentColor` fueron eliminados; Thorn es el
único indicador de energía.

## Migración desde el GUID anterior

Al iniciar, si `com.sadevgod.sandevistan.cfg` todavía no contiene valores, el plugin
importa las opciones compatibles de `com.example.ultrakill.sandevistan.cfg`.
Conserva el archivo anterior, adapta los nombres antiguos de algunas claves y
convierte `AfterimageScale` de la escala cuadrática anterior a la escala lineal
actual (`nuevaEscala = escalaAntigua² / 9`). Si el archivo nuevo ya contiene valores, la migración se omite para no
sobrescribir la configuración actual.

**No copies el archivo antiguo encima del nuevo.** Hacerlo evita la detección de
migración y deja sin aplicar las conversiones de claves y escala. Para conservar
una copia, deja el archivo antiguo en su ubicación: el plugin solo lo lee y no
lo elimina ni lo modifica.
