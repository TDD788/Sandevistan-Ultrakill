# Instalación

1. Instala BepInEx 5 para ULTRAKILL.
2. Instala **Thorn Core 0.5.0** (`end_4-Thorn_Core`) en el mismo perfil. Es una
   dependencia dura: Sandevistan no carga sin `ThornClient.dll`. No copies
   `ThornClient.dll` dentro de la carpeta de Sandevistan; Thorn Core debe
   permanecer en su propia carpeta.
3. Configgy es opcional. Si está instalado, genera su menú a partir de las
   entradas BepInEx de Sandevistan.
4. Copia a `BepInEx/plugins/Sandevistan/` `Sandevistan.dll` y los cuatro WAV (`sandevistan_start.wav`, `sandevistan_active.wav`, `sandevistan_end.wav`, `cyberpsichosis.wav`). El plugin lee el audio de esa carpeta al iniciar; la DLL no contiene audio.
5. Comprueba que no haya otra versión de `Sandevistan.dll` en otra carpeta de
   plugins.

Durante Sandevistan, el mod suspende temporalmente `Source-movement-ultrakill
(bhop)` si detecta que está activo, porque ambos modifican la velocidad del
Rigidbody del jugador. Al apagar Sandevistan restaura el estado previo.

Configgy y Thorn presentan las mismas opciones. Los cambios en Thorn se reflejan
en las entradas BepInEx y viceversa. No se exponen opciones para modificar salto,
gravedad ni fuerzas físicas del jugador.

La configuración vive en
`BepInEx/config/com.example.ultrakill.sandevistan.cfg`.
