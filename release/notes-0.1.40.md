**Diablo 4 Assist 0.1.40** works again with the season update of December 1 (game version 3.3.0), and finds its way in future updates by itself.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Fixed
- **Most sounds and the guide stopped with the season update** (issue #9): the game moved some of its data in memory, so the program could no longer read the monsters, NPCs, portals, quest objects and dungeon rooms. Position (Shift+F2) and the map menu kept working; NPC sounds, dungeon guidance and the guide did not. They work again.
- **The guide said a menu was open** ("difficulty statue") all the time after the update, so it never started. Fixed.
- **F2 (cinders and Baneful Hearts)** read nothing after the update. Fixed.

### Changed
- **Ready for the next game updates:** the program no longer expects the game's data at fixed places. It looks for it by name and by shape every time it starts, so an update that moves things around, as this one did, should not break it again.

### Still to look at
- Checked live in the Mercenary Hideout and in Nahantu's open world (monsters, NPCs, the map, the wallet, the menus); dungeon rooms were checked from memory but not walked through yet. If a dungeon sounds wrong, send me the log.

---

**En español:** la 0.1.40 vuelve a funcionar con la actualización de temporada del 1 de diciembre (versión 3.3.0 del juego) y se adapta sola a las próximas actualizaciones.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Arreglado:
- **Con la actualización de temporada dejaron de sonar casi todos los avisos y la guía** (issue #9): el juego movió algunos de sus datos en memoria y el programa ya no podía leer monstruos, NPC, portales, objetos de misión ni las salas de las mazmorras. La posición (Mayús+F2) y el menú del mapa seguían funcionando; los sonidos de NPC, la guía en mazmorras y la guía no. Vuelven a funcionar.
- **La guía decía que había un menú abierto** ("estatua de dificultad") todo el tiempo tras la actualización, así que nunca arrancaba. Arreglado.
- **F2 (ascuas y corazones funestos)** no leía nada tras la actualización. Arreglado.

Cambiado:
- **Preparado para las próximas actualizaciones del juego:** el programa ya no espera los datos del juego en lugares fijos. Los busca por su nombre y su forma cada vez que arranca, así que una actualización que los mueva, como esta, no debería volver a romperlo.

Pendiente:
- Comprobado en vivo en el Escondrijo de mercenarios y en el mundo abierto de Nahantu (monstruos, NPC, el mapa, las monedas, los menús); las salas de mazmorra se comprobaron en memoria, pero aún no recorriéndolas. Si una mazmorra suena mal, mándame el log.
