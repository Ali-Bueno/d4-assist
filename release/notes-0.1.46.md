**Diablo 4 Assist 0.1.46** stops the sounds from going silent for good in the open world because the program thought a conversation was always open.

**Updating:** with 0.1.7 or newer, the program offers this version itself when it starts (or from the tray icon's menu, "Check for updates"). From an older version, close the program and copy the new `D4Assist.exe` over the old one (and the `wine` folder, if you play on Linux); the zip's `d4assist.json` would reset your settings.

### Fixed
- **No sounds at all, "conversation" muting everything:** since the last game update, the program could take an unrelated part of the game's memory for the NPC dialogue menu, save it, and from then on silence every sound as if a conversation were open; the only way to get them back was turning off "In conversations" in the settings. The program now reads the game's new dialogue menu, and only trusts it once it has seen it open and close together with the NPC's window. An address it saved wrongly before is ignored, so there is nothing to delete. Thanks to the tester who sent the log and the address file.
- Sounds still pause while you talk to an NPC, while the dialogue menu is open and while an NPC speaks to you, as before.

---

**En español:** la 0.1.46 evita que los sonidos se queden en silencio para siempre en el mundo abierto porque el programa creía que siempre había una conversación abierta.

**Actualizar:** desde la 0.1.7 o posterior, el programa ofrece esta versión solo al arrancar (o desde el menú del icono de la bandeja, "Buscar actualizaciones"). Desde una versión anterior, cierra el programa y copia el nuevo `D4Assist.exe` encima del viejo (y la carpeta `wine`, si juegas en Linux); el `d4assist.json` del zip te reiniciaría la configuración.

Arreglado:
- **Sin ningún sonido, silenciado por "conversación":** desde la última actualización del juego, el programa podía confundir otra parte de la memoria del juego con el menú de diálogo de los NPC, guardarla y, a partir de entonces, silenciar todos los sonidos como si hubiera una conversación abierta; la única forma de recuperarlos era desactivar "En las conversaciones". Ahora el programa lee el nuevo menú de diálogo del juego y solo se fía de él cuando lo ha visto abrirse y cerrarse junto con la ventana del NPC. Una dirección guardada mal antes se ignora, así que no hay que borrar nada. Gracias al tester que envió el log y el archivo de direcciones.
- Los sonidos siguen pausándose al hablar con un NPC, con el menú de diálogo abierto y mientras un NPC te habla, como antes.
