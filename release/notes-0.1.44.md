**Diablo 4 Assist 0.1.44** fixes the map cursor in windowed mode and the dungeon guide next to a Horadric vault, and gives the Horadric altars a sound.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Fixed
- **Map lists in windowed mode (Shift+F1 to Shift+F3):** in a window that isn't 16:9, the cursor landed far from the waypoint, dungeon or event. It now lands on the icon in any window size and on 16:10 or ultrawide screens.
- **Horadric vaults in Nightmare Dungeons:** the vault's portal held the dungeon guide, even in exploration mode. In exploration mode (hold D-pad left, or Ctrl+Alt+Shift+E) the guide now leads on through the dungeon.

### New
- **Horadric altars:** the altars the War Plans reveal in Nightmare Dungeons after 25 elites now play a sound until you use them. They have their own entry, "Horadric altars", under Objects in the settings window.

### Known issue
- The chests from the Gold Reserve and Gem Reserve sigil affixes are still silent. To find out why, we need a log: start the program with `--debug`, open such a chest in a Nightmare Dungeon and send us `d4assist-log.txt`.

---

**En español:** la 0.1.44 arregla el cursor del mapa en modo ventana y el guía de la mazmorra junto a una bóveda horádrica, y da sonido a los altares horádricos.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Arreglado:
- **Listas del mapa en modo ventana (Shift+F1 a Shift+F3):** en una ventana que no era 16:9, el cursor caía lejos del waypoint, la mazmorra o el evento. Ahora cae sobre el icono en cualquier tamaño de ventana y en pantallas 16:10 o ultrapanorámicas.
- **Bóvedas horádricas en las Mazmorras de Pesadilla:** el portal de la bóveda retenía al guía de la mazmorra, incluso en modo exploración. En modo exploración (mantener la cruceta a la izquierda, o Ctrl+Alt+Shift+E) el guía ahora sigue por la mazmorra.

Nuevo:
- **Altares horádricos:** los altares que revelan los Planes de Guerra en las Mazmorras de Pesadilla tras 25 élites ahora suenan hasta que los usas. Tienen su propia entrada, "Altares horádricos", en Objetos en la ventana de ajustes.

Problema conocido:
- Los cofres de los afijos de sigilo Reserva de oro y Reserva de gemas siguen sin sonar. Para saber por qué necesitamos un log: arranca el programa con `--debug`, abre uno de esos cofres en una Mazmorra de Pesadilla y envíanos `d4assist-log.txt`.
