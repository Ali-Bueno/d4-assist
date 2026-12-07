**Diablo 4 Assist 0.1.45** brings the sounds back by themselves when Windows' sound device stops playing.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Fixed
- **Sounds gone until a restart:** when the sound device stopped playing (headphones disconnected, the output switched, the PC waking from sleep), every sound of the program stayed silent until it was restarted. The program now notices within two seconds and reopens the device, and `d4assist-log.txt` notes it.

### Tip
- If the sounds ever go silent again, you don't need to reinstall: open the program's icon in the notification area (Win+B) and choose "Restart assistant". Your settings stay. Before restarting, copy `d4assist-log.txt` from the program's folder and send it to us: the next start replaces it.

---

**En español:** la 0.1.45 recupera los sonidos sola cuando el dispositivo de sonido de Windows deja de reproducir.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Arreglado:
- **Sonidos perdidos hasta reiniciar:** cuando el dispositivo de sonido dejaba de reproducir (auriculares desconectados, cambio de salida, el PC saliendo de suspensión), todos los sonidos del programa quedaban en silencio hasta reiniciarlo. Ahora el programa lo nota en dos segundos y reabre el dispositivo, y `d4assist-log.txt` lo anota.

Consejo:
- Si los sonidos vuelven a quedar en silencio, no hace falta reinstalar: abre el icono del programa en el área de notificación (Win+B) y elige "Reiniciar asistente". Tu configuración se mantiene. Antes de reiniciar, copia `d4assist-log.txt` de la carpeta del programa y envíanoslo: el siguiente arranque lo reemplaza.
