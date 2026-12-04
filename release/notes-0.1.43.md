**Diablo 4 Assist 0.1.43** fixes the waypoint list after a loading screen and the helltide objects' zoom on the 3.3.0 map.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Fixed
- **Waypoint list (Shift+F1):** on a freshly loaded character it could say the activated waypoints could not be read for the whole session. The program now looks for them again when they read nothing.
- **Helltide objects on the map:** Enter on a helltide chest or object now zooms the map out by itself, as it already did for whispers, instead of asking you to zoom out.
- **Helltide zoom:** the map no longer zooms out so far that the helltide shows only as dots, so the cursor lands on the object's icon.

---

**En español:** la 0.1.43 arregla la lista de waypoints tras una pantalla de carga y el zoom de los objetos de la marea infernal en el mapa de la 3.3.0.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Arreglado:
- **Lista de waypoints (Shift+F1):** con un personaje recién cargado podía decir que no se podían leer los waypoints activados durante toda la sesión. Ahora el programa los vuelve a buscar cuando no lee nada.
- **Objetos de la marea infernal en el mapa:** Enter sobre un cofre u objeto de la marea infernal ahora aleja el mapa solo, como ya hacía con los susurros, en vez de pedirte que alejes el zoom.
- **Zoom de la marea infernal:** el mapa ya no se aleja tanto que la marea infernal se vea solo como puntos, así que el cursor cae sobre el icono del objeto.
