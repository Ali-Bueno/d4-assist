**Diablo 4 Assist 0.1.50** improves the map menu's Quests list so it shows quests across the open world, not only those near the player.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Improved
- **Map menu "Quests" list (Shift+F1):** previously this only read the map's loaded markers around the player (about 300 units), so quests farther away never appeared and the list often said "none in this world". In the open world, it now reads your journal's quest pins from memory (`QuestPinReader`), listing campaign, side and class quests with their distances, and falls back to nearby markers and remembered steps where pins cannot be read (such as inside dungeons).
- **Non-blocking read:** because scanning for quest pins takes 4 to 6 seconds, choosing Quests now says "Quests: reading, a few seconds." and runs in the background so audio cues and other updates keep running. Pressing another key or closing the map cancels the wait. Thanks to RealMaulpaul (PR #17).

---

**En español:** la 0.1.50 mejora la lista "Misiones" del menú del mapa para mostrar las misiones en todo el mundo abierto, no solo las cercanas al jugador.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Mejorado:
- **Lista "Misiones" del menú del mapa (Shift+F1):** antes solo leía los marcadores cargados alrededor del jugador (unos 300 metros), así que las misiones más lejanas no aparecían y la lista solía decir que no había ninguna en este mundo. En el mundo abierto ahora lee los pines de las misiones del diario desde memoria (`QuestPinReader`), listando misiones de campaña, secundarias y de clase con su distancia, y recurre a los marcadores cercanos y pasos recordados donde no se leen pines (como dentro de mazmorras).
- **Lectura en segundo plano:** como buscar los pines lleva entre 4 y 6 segundos, al elegir Misiones ahora avisa ("Misiones: leyendo, unos segundos.") y hace la lectura en segundo plano sin bloquear el resto del asistente. Pulsar otra tecla o cerrar el mapa cancela la espera. Gracias a RealMaulpaul (PR #17).
