# Quest journal: where the client holds it (notes in progress, 2026-12-13)

Goal: every quest of the character's journal with its current step, to say how far each is (the map menu's quest list), and
which entry the game's own journal list on the map (D-pad left on the map) stands on. Live session on Steam build 3.3.0.74415,
a Spiritborn in Scosglen at (-1883,37), 10 quests in the journal. Nothing here is in the app yet. Confidence per item.

- **The map's marker list is local (H).** `D4MemScan markers`: 111 markers, kinds 1, 2, 8, 9, 11, none farther than ~300 units
  from the player and no kind 12. The map menu's quest list built from it said "Quests: none in this world".
- **`QuestPhaseHistory` misses most of the journal (H).** Of the journal's quests (447554 Brought Low, 521683 Feral Nature,
  540109 Wayward, 1057014 Braega's Chronicles, 1058157 The Sealed Door, 1248615 Ravenous Predator's Offering, 1256466 Traveler's
  Prayer, 1740267 The Sacred Hunt) none was in `d4assist-quests.json`: a quest is recorded only once its objects load around
  the player.
- **The journal list on the map opens no screen and does not move the map (H).** `screens --watch` with the map view logged:
  only `screen_Map` and `screen_MainInGameMenu` toggled while the player walked the list and tracked two quests; the view's
  center stayed on the player, the zoom moved 220 to 266 only on opening and closing.
- **A table of quests with map positions (M).** A heap array of 0x38-byte entries, header before it {entries pointer, pointer,
  count 10, entry size 0x38, capacity 10}: entry = {next pointer +0, quest SNO +8, the quest's StringList SNO +0x10, two
  pointers to counted strings +0x18/+0x20, a vec3 +0x28}. It held Wayward (-1428.5,471.1,67.7), Feral Nature (-2012.2,-236.7,19.5),
  Brought Low (-932.8,-395.2,53.5) and seven side quests with a zero position. It is not the journal as shown: Braega's
  Chronicles and The Sacred Hunt were missing, four quests done earlier that day were in it. No pointer path to it yet.
- **Quest update records are leftovers (H).** Objects with a module vtable (RVA 0x28AD8D0 in this build), u32 0xEAC76DE3 at +8,
  then {quest SNO +0x18, state +0x20 (1 offered, 2 in progress, 3 done), phase UID +0x28, -1 for none}: 8336 hits in one
  scan, 2984 a few minutes later, with 0xAFAFAFAF fill between them. Freed message buffers: they show the state's encoding,
  not a store to read.
- **The map's pins hold the whole journal (H, read twice with the map closed, 10 of 10 quests).** The player's idea: read the
  quests where whispers are read. The three campaign quests stand in the map table's 808-byte records (map-points.md §4b) even
  with the map closed. The side quests and the class quest stand in an array of 0x90-byte records: a hash +0, x, y +0x04,
  0x00080001 +0x10, 0x10DCC +0x14, an index +0x28, z +0x2C, the quest SNO +0x30, 0x2B65D19D +0x44, x, y again +0x70 for
  some. `QuestPinReader` scans the heap for both (3.7 s a read on this machine); `D4MemScan pins` prints them. Whether
  0x2B65D19D holds across builds and characters is not known. The records say no world.
- **Next (L):** the journal's own store is still to find: walk pointers to the 0x38 table from the player block (the
  completed-quests set hangs off it), or diff memory while a quest is tracked and untracked (`ManuallyTrackedQuestSNO`).

Tool additions used (this branch only): `quest --titles` lists every quest SNO with its English title; `screens --watch`
also logs the map view's moves.
