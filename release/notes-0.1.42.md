**Diablo 4 Assist 0.1.42** adds more ways for the program to find its way after a Diablo IV update, for the parts that still had only one.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Changed
- **Your position:** if an update rearranges how the game keeps your position, the program finds it again from your character as the game lists it among the other monsters and objects.
- **Monsters, objects and rooms:** besides looking for them by name, the program can now read where they are from the game's own instructions, and as a last resort recognize them by what they contain.
- **Doors, chests and NPC states:** the program finds the list of their names in more than one way.
- **Better reports:** if something stops working, the log file now says on its own what the program could and could not read. Sending that log is enough for me to fix it.

---

**En español:** la 0.1.42 añade más formas para que el programa se oriente solo tras una actualización de Diablo IV, en las partes que aún tenían una sola.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Cambiado:
- **Tu posición:** si una actualización cambia cómo guarda el juego tu posición, el programa la vuelve a encontrar a partir de tu personaje tal como el juego lo lista entre los demás monstruos y objetos.
- **Monstruos, objetos y salas:** además de buscarlos por su nombre, el programa ahora puede leer dónde están en las propias instrucciones del juego y, como último recurso, reconocerlos por lo que contienen.
- **Puertas, cofres y estados de los NPC:** el programa encuentra la lista de sus nombres de más de una forma.
- **Mejores informes:** si algo deja de funcionar, el archivo de log ya dice solo qué pudo leer el programa y qué no. Con mandarme ese log basta para arreglarlo.
