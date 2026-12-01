**Diablo 4 Assist 0.1.41** makes the program sturdier against Diablo IV updates. It has now also been checked inside a dungeon on the new season's game version.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Changed
- **More of the game's data is found by itself after an update:** the world map's view (used by the map menu), your activated waypoints and your completed quests are now looked for wherever the game keeps them, not only where the last version kept them.
- **If an update changes the game files' layout**, the program downloads the community's updated description of the game files (d4data) and uses it only if it fits your installed game. It keeps it for later starts. This needs "Check for updates" on, which it is by default.
- **If the program read the game too early** (for example during a loading screen) and could not find the monsters and objects, it now looks again on the next area change instead of staying silent until you restart it.
- The program now carries the game-file description of the new season (3.3.0).

### Checked
- In a dungeon on game version 3.3.0: rooms, walls (radar), monsters, objects and the boss room all read correctly; the map menu's zoom and cursor work.

---

**En español:** la 0.1.41 hace el programa más resistente a las actualizaciones de Diablo IV. Ahora también está comprobado dentro de una mazmorra con la versión del juego de la nueva temporada.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Cambiado:
- **Tras una actualización, el programa encuentra solo más datos del juego:** la vista del mapa del mundo (que usa el menú del mapa), tus waypoints activados y tus misiones completadas se buscan donde el juego los tenga, no solo donde los tenía la versión anterior.
- **Si una actualización cambia la estructura de los archivos del juego**, el programa descarga la descripción actualizada de la comunidad (d4data) y solo la usa si encaja con tu juego instalado. La guarda para los siguientes arranques. Necesita "Buscar actualizaciones" activado, que lo está por defecto.
- **Si el programa leyó el juego demasiado pronto** (por ejemplo, en una pantalla de carga) y no encontraba monstruos ni objetos, ahora vuelve a buscar en el siguiente cambio de zona, en vez de quedarse en silencio hasta reiniciarlo.
- El programa ya trae la descripción de los archivos del juego de la nueva temporada (3.3.0).

Comprobado:
- En una mazmorra con la versión 3.3.0 del juego: salas, paredes (radar), monstruos, objetos y la sala del jefe se leen bien; el zoom y el cursor del menú del mapa funcionan.
