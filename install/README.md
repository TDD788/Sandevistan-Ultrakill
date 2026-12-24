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

Thorn expone **37 de las 43** entradas BepInEx. Las dos opciones de `Enemies`
y las cuatro de `Cyberpsychosis` solo se editan mediante el archivo BepInEx o
el menú del mod (Y); no tienen controles propios en Thorn. Ninguna superficie expone
opciones para modificar salto, gravedad ni fuerzas físicas del jugador.

Thorn también descubre el widget **Sandevistan Energy**. Puedes activarlo,
moverlo y cambiar su estilo desde el HUD/cliente Thorn; muestra energía,
cuenta atrás y estados activo/recarga/cyberpsicosis. El antiguo panel OnGUI y
sus opciones `HUD.Enabled`/`HUD.AccentColor` fueron eliminados; Thorn es el
único indicador de energía.

## Migración manual desde el GUID anterior

Al iniciar, si `com.sadevgod.sandevistan.cfg` no existía, el plugin importa
los valores compatibles de `com.example.ultrakill.sandevistan.cfg`, conserva el
archivo antiguo y convierte el antiguo `AfterimageScale` cuadrático a escala
lineal. Si el destino ya existe, la importación se omite y no se sobrescriben
sus valores.

Para hacer una copia de seguridad o una recuperación manual, copia el archivo
antiguo **solo si el destino nuevo todavía no existe**. Desde el directorio de
ULTRAKILL:

```bash
if [ ! -e "BepInEx/config/com.sadevgod.sandevistan.cfg" ]; then
  cp -- "BepInEx/config/com.example.ultrakill.sandevistan.cfg" \
    "BepInEx/config/com.sadevgod.sandevistan.cfg"
fi
```

Una copia manual evita la conversión automática del plugin. Aplica
`nuevaEscala = escalaAntigua² / 9` (el antiguo `3` pasa a `1`).
Si `com.sadevgod.sandevistan.cfg` ya existe, no ejecutes una copia encima:
compara ambos archivos y fusiona manualmente los valores que quieras conservar.
Mantén el archivo antiguo como respaldo.
