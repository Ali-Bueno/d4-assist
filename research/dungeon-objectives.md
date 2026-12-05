# Diablo IV dungeon objectives — which actors progress a dungeon (offline)

Research spike, 2026-09-28. Game build **3.2.1.73552**, local install read **read-only** through CASC,
parsed with the build's own type registry (`data/definitions.json`, same method as
[dungeon-data](dungeon-data.md) §1). Field offsets are relative to the definition body (after the 16-byte
Meta header). Confidence: **H** verified on game data from several angles, **M** a few samples, **L**
inference.

## 1. From the world name to the dungeon's objective quest (H)

- Each dungeon's objective quest is a Quest SNO (group 31) named `DPO_*` (161 of 3732 quests).
- The link is **not** on the World or LevelArea: it is the Global SNO `zone_progress` (group 21, id
  1004219), array `arWorldToDPOQuestList` of `WorldToDPOQuestList {snoWorld +0, arQuests +8}`.
  147 entries, all `DGN_*` worlds, one quest each (e.g. `DGN_Hawe_HeathensKeep` 843152 →
  `DPO_Hawe_HeathensKeep` 843450). 17 `DGN_` worlds and all `PIT_`/`CSD_`/`QST_` worlds have none.
- Parser caveat: a generic walk from the Global's root type returns 0 entries. Walked manually:
  24-byte elements, the element's array descriptor offset at element+16 is body-relative, quest ids are i32.
- `QuestDefinition.snoDPOWorld` (+336) and `.snoLevelArea` (+80) are empty on DPO quests, and
  `DRLGDungeonQuestEntry` does not exist in this build's registry.

Chain the app can follow: `FenrisDebug.txt` world name → World SNO → `zone_progress` → DPO quest.

## 2. Objective actors inside a DPO quest (H)

`QuestDefinition.arQuestPhases` (+136, `QuestPhase`, 144 B) → `.arCallbackSets` (+40,
`QuestObjectiveSet`, 72 B) → `.arCallbacks` (+24, `QuestCallback`, 296 B) → `tScriptMessageMap` (+16:
`eEventType`, `arEventFilters` +24 of `ScriptMessageMapFilter`, 32 B) → polymorphic `pMessageFilter`
(+8). The actor filter class is `ScriptEventParamActor.snoActor` (+24). Shortcut: every callback also
lists its SNO references in `arSnonameTokens` (+224, `DT_SNO_NAME[]`, group + id).

Across all DPO quests: 658 actor filters, 316 distinct actors. Event types (L/M, inferred from which
actors carry them): **0** = kill (bosses, minibosses), **32** = interact/operate (switches, doors, chests,
cages), **77/78** = carryable placed in a receptacle, **50** = enter a LevelArea.

More types (offline census of the 147 DPO quests, build 3.2.2, M): **19** = collect items (motes, `nNeeded` 18), **42** = N of the
callbacks beside it (the kill callbacks flagged 0x6), **51** = player in range of an actor, **52** = enter a trigger, **72** = kill
inside a level area, **74** = no filters (unknown). `QuestCallback.nNeeded` (+8) is the count; `eIndicatorType` (+88) is 2 for an
objective the game shows and 3 for a hidden one ([client-memory](client-memory.md) §4).

Examples:

| Dungeon quest | Objective actors (SNO, event) |
|---|---|
| `DPO_Step_GuulrahnSlums` | `DGN_Standard_Global_Human_Stake_01_Switch_Dyn` 1120667 (32), `DGN_Standard_Sitting_Skeleton_Switch` 1246560 (32), `ProtoDun_Jail_Door_A_01_Dyn_…` 1091691 (32), `ghost_caster_miniboss` 585342 (0), `cannibal_brute_Unique_…_PosessedCannibal` 1058248 (0) |
| `DPO_Naha_SleeplessHollow` | `DGN_Standard_LoreBook_Corpse_Skeleton` 1216430 (32), `cultist_summoner_dungeon_miniboss` 1617845 (0) |
| `DPO_Frac_KorValarRamparts` | `DGN_Standard_Prisoner_Cage` 1086042 (32), `DGN_Standard_DeadPrisoner_Cage` 1260903 (32), `Generic_Lorebook_Chest_01_Dyn` 1309361 (32), `DGN_Frac_KorValarRamparts_Door_Boss` 711624 (32), `knight_melee_frac_unique_…` 709872 (0) |
| `DPO_Hawe_HeathensKeep` | `vampire_boss` 237232 (0), enter `DGN_Hawe_HeathensKeep_Boss` 854916 (50), `knight_caster_…_HighInquisitor` 854770 (0) |

**Census of the actors DPOs name** (offline, build 3.2.2, 2026-10-05; 147 worlds, one DPO each, 272 distinct actors, H): 184
monsters (all hostile team 19; `druid_miniboss` 1000166 and `golem_bramble_hollow_boss` 2363345 also carry `IsNpc`), 41 doors, 20
chests, 15 switches, 4 carryables, 4 receptacles, 1 portal, and 3 **triggers** (gizmo 44), named only with event 52 "enter a trigger":
`Trigger_Sphere_8m` 42298 (6 DPOs, radius 4), `DRLG_Generic_Boss_Trigger_Sphere_20m` 1102733 (5 DPOs, radius 10),
`Trigger_BossRoom_Entrance` 243360 (1 DPO, radius 4). No effects, props or spawners. Event outliers: the door
`DGN_Step_DarkRavine_DemonStatue` 969149 is named with event 0 (kill), the monolith `MegaDemon_Monolith_01_Dyn_DGN_Step_GrinningLabyrinth`
1059548 with event 51 (player in range). The triggers looped as objectives until 2026-10-05: invisible, never "used", every copy of
the generic SNO in the dungeon, from every phase at once (tester: "objetivos invisibles que se quedaron ahí todo el rato"). They now
get no loop; the followed phase leads into them (map marker or quest place).

**Gaps:** the list is not complete. `DPO_Hawe_HeathensKeep` does not name its boss door
(`DGN_Hawe_HeathensKeep_Lockable_Boss_Door` 854889). Generic dungeon events are separate quests with no
actor references. Examples: `DGN_Standard_NPC_PrisonerAndStake` 991162, `…_PrisonerInCage` 1086039,
`…_Prisoner_Follower` 1892247 and `…_PrisonerInTrance` 2329531. Their actors are spawned by the server.

## 3. Classifying any actor SNO (H for fields, enum names are derived from the gizmo data class)

`ActorDefinition` (group 1, 62,490 actors):

- `eType` (+8): **1** monster/NPC (has `ptMonsterData`/`ptNPCData`; prisoners and bosses), **2** gizmo,
  3/5 client effects and static props (M).
- `eActorGizmoType` (+392, −1 for non-gizmos). The data class at `ptGizmoData` (+400) names each value.
  `definitions.json` itself has no enum strings.

| Gizmo type | Data class | Seen on |
|---|---|---|
| 0 | `DoorGizmoData` | `DRLG_Blocker_*`, boss doors, monoliths, `DGN_Standard_Prisoner_Cage` |
| 1 | `ChestGizmoData` | lore-book chests/corpses |
| 2 | `PortalGizmoData` | portals |
| 11 | `ShrineGizmoData` | shrines |
| 23 | `BreakableContainerGizmoData` | breakables |
| 28 | `SpawnerGizmoData` | spawners |
| 44 | `TriggerGizmoData` | triggers |
| 48 | `DestroyableObjectGizmoData` | destroyables |
| 57 | `SwitchGizmoData` | levers, `DGN_Standard_MoteJar_01`, `Human_Stake_Switch`, `ChainReleaseWinch`, `SacrificePillar`, `DGN_Switch_Standard_NPC_Prisoner{Entangled,InRubble,InCaveBug}_01` |
| 94 / 95 | `CarryableGizmoData` / `CarryableReceptacleGizmoData` | `Carryable_*` / `Receptacle_*` (StoneCarving, Bloodstone, AncientsStatue, Mechanical) |
| 98 | `SignGizmoData` | signs |
| 100 | `QuestSwitchGizmoData` | campaign bound prisoners (`QST_Kehj_Tide_Stake_BoundPrisoner`) |
| 105 | `QuestChestGizmoData` | quest chests |

`dwFlags` (+12) / `dwFlagsEx` (+16) do not separate quest or interactable actors.

**Carryables in hand** (live 2026-09-30, `Carryable_HolyRelic_QST_Frac_Glacier_Cursed_01`/`_02`, M): picking one up
removes the ground actor and creates a new RActor of the same SNO that follows the player (0.1–1.2 units away). That
copy has **no ACD** (RActor +0x0C = −1), like the weapons the player wields; the app gives it no loop. Not yet checked
by a dump: that the ground copy has an ACD (inferred: picking it up goes through the server, and the altar, a
receptacle, read quest flags).

**Receptacles** (same quest, H for the data, M live): `CarryableReceptacleGizmoData.arCarryables` (+208 in the gizmo
data, a DT_SNO array) lists the carryables a receptacle takes (`Receptacle_HolyRelic_QST_Frac_Glacier_Cursed_01`
1240714 ← `Carryable_…_Cursed_01` 1240645, `_02` 1240716 ← 1240647); `nMaxCount` +224. The empty altar was
`Gizmo_Is_Quest_Restricted` without `MinimapActive`, so the quest-step rule left it silent while the player carried its
idol. Filled, it holds `Carryable_Receptacle_Count` = 1 and `Gizmo_Has_Been_Operated` = 1.

Each new idol spawns on `Receptacle_HolyRelic_QST_Frac_Glacier_Cursed_Dummy` 1249716, a bare switch (57) at the altar
that stays quest-restricted **and** `MinimapActive` after the pickup, yet the player can't use it. Its SwitchGizmoData
holds no non-operable mark: no power, zero radius and use time, the same as ~110 other switches, some of them usable
(offline diff, 2026-09-30). Only 4 switches are named `*Dummy*`. The app: while the player holds a carryable,
delivering it is the step. A receptacle that takes it is the quest step even when quest-locked, and falls silent once
operated. Every other quest step waits. Unseen: whether the Dummy stays on the minimap once the idol is delivered.

**Prisoners:** 94 actor names contain "Prisoner". 62 are free-able NPCs
`DGN_NPC_<Region>_Prisoner_{F,M}_0N[_Invulnerable]` (eType 1, NPC data). No quest references them, so they
are recognised by name + eType 1. The switch-gizmo variants listed in the table above are recognised by
gizmo type 57.

## 4. Consequence for the assist

- Offline, per dungeon: an allow-list of objective actor SNOs taken from the DPO quest.
- Offline, for any actor: a category taken from `eType` / `eActorGizmoType`, with a name rule only for the
  prisoner NPCs.
- Live: actor SNO and position come from the RActor pool at `[G+0xB78]` ([client-memory](client-memory.md)
  §4), which was derived offline and is not yet validated live. The "still usable" signal (prisoner freed,
  lever pulled) is unknown: `D4MemScan actors --watch` diffs the actor's slot while the player uses it.
- Untested: whether tile MarkerSets place any of these actors statically.

## 5. Undercity floor exits (offline + live, 2026-09-28)

- **Exit actor:** `X1_Undercity_WarpPad` (Actor 2108010, gizmo 57 Switch). Confirmed live on all three floors
  of `X1_Undercity_BugCave`: the player walked onto it and the world changed. Its companions are
  `X1_Undercity_PortalSwitch` 2088206 and the minimap icon `X1_Undercity_AreaExit_MapIcon` 1981923 (eType 4).
- **Static placement (H):** the pad is a prefab marker (markerset 2054412; 2088442 `_Boss` on final floors)
  in the tile layers `<tile> (X1_Undercity_AreaExits)` / `(X1_Undercity_BossExits)`. It appears only on the
  dead-end tiles `*_E_01` and `*_S_01`. Examples of scene-local positions: `Cave_Bug_E_01` 397246 (17.0, 23.0);
  `Sewers_Kurast_E_01` 1659744 (16.0, 25.5). Live floor 1 placed the pad at exactly that point of its
  `Sewers_Kurast_E_01` tile.
- **Not usable alone:** a floor has several E_01/S_01 tiles (floor 2 of one run loaded 6), and the active
  layer is not in the scene's own `arLayers`. Only the live actor tells which one is the exit.
- **Visibility (live):** the pad RActor appeared only when the player was within 22–34 units, while other
  props were visible up to ~70. Quest `X1_Undercity_WarpPad` (31/2053962) has a player-in-range trigger
  (`ScriptEventParamFloatRangeInside`), so the pad is probably activated on approach. Sighted players
  therefore also find it by exploring.
- **Ziggurat_02 (live 2026-09-29):** all 14 tiles explored, no frontier, and the pad never appeared although the player passed 1.5-3.4 units from the pad spot in all three
  pad-capable dead ends; unknown whether it spawns later or the floor continued unseen. The guide now re-checks the exit-candidate tiles (20 scenes / 26 layers in this build) and `--debug` logs `ACTOR seen:` lines.
- **Pit:** no static portal marker. Its portals and guardian are spawned by the server (L).
- **Attunement "enticements" (offline census 2026-10-01, M):** what the user calls the spirit braziers. All are eType 2,
  gizmo 57 (Switch): `X1_Undercity_Enticement_SpiritHearth_Switch` 2036342 (summons elites; single-use,
  `fSwitchCanOperateMultipleTimes` 0), `S11_Undercity_Enticement_AndarielSpiritHearth_Switch` 2440216 (same, season 11),
  `X1_Undercity_Enticements_SpiritBeaconSwitch` 1995876 (holdout, own quest 1995815, multi-operate 1). They sit in
  `X1_Undercity_SMPEnticement_*` marker sets with a `X1_Undercity_Enticement_MapIcon` (eType 4, `_Inactive` after use) and
  elite spawners; no tile layer, quest or world references those sets, so the server places them (count per floor: live).
  No DPO names them. The app loops them by name token `Enticement` on a switch (`ObjectiveReason.Enticement`). The
  attunement chests `X1_Undercity_Chest_Attunement0..4` are chests (gizmo 1). `X1_Undercity_Brazier_MarkerLocation_Lit`
  2093221 is entrance/town decor.

## 6. Doors, chests and readables (offline census, build 3.2.1.73552, 2026-09-29)

Census of all 62,490 `ActorDefinition` records. 1,087 are TACT-encrypted (unreleased content); `SnoStore` treats
them as missing. Gizmos (`eType` 2): 22,725.

| Gizmo type | Count | What it holds | Assist loop |
|---|---|---|---|
| 0 `DoorGizmoData` | 383 | 112 `DRLG_Blocker_*`, small doors, gates, portcullises, boss doors, cages. Also 13 `*StartOpen*` arena doors | door (wood / metal / stone by name), except `StartOpen` |
| 1 `ChestGizmoData` | 954 | chests, weapon/armor racks, lootable corpses, clicky rocks, loose stones, harvest nodes, `Generic_Lorebook_Chest_01_Dyn` | chest; `*Lorebook*` → readable |
| 19 (class unread) | 11 | `LE_`/`ZE_Chest_Reward*` event chests | chest |
| 106 (class unread) | 88 | `*_Chest_Rare_Locked_*` key chests, `usz_rewardGizmo_*` | chest |
| 98 `SignGizmoData` | 1,399 | lore books, notes, notices, `QST_*_Lore_*`, `X_Collectibles_*` | readable (scroll) |
| 29 (class unread) | 1 | `POI_Look_At`, a "look" (mirar) spot, usable again and again (live 2026-09-30, Darkened Way; ACD `Gizmo_Has_Been_Operated` set after a look) | point of interest (scroll, never silenced by use) |
| 105 `QuestChestGizmoData` | 125 | quest chests, jugs, corpses, pages | objective (quest item), §3 |
| 23 `BreakableContainerGizmoData` | 603 | baskets, jars, `*AnyLoot*` arrangements | none: broken, not opened |
| 48 `DestroyableObjectGizmoData` | 14,616 | crates, barrels, urns, cabinet doors | none |
| 110 (class unread) | 17 | boss chests mixed with summon altars | none yet |

- **Bodies:** 170 chest and 94 readable gizmos are bodies, named `*Corpse*`, `*Remains*` or `*Body*`
  (e.g. `corpse_knight_melee_frac`, `TWN_Frac_Margrave_Sign_MauledCorpse`). They loop the corpse sound.
  `Dead` is not used as a token because it also names quests (`QST_Skov_DeadWeight_*`).
- **Door material:** `DoorGizmoData` has no material field. The assist picks the sound from the name:
  Gate/Portcullis/Cage/Bars/Grate/Iron → metal, Stone/Crypt/Tomb/Statue/Blocker → stone, else wood. D2R derives
  it from the game's own open sound; the D4 equivalent (animation/sound data) is not traced.
- **Other door fields** (`DoorGizmoData`, 280 B): `fGizmoStartsDisabled` +24, `flOperationRadius` +40,
  `tLockData` +208, `fGizmoPlayerOperable` +244, `fPlayerCanCloseDoor` +252, `fMonsterCanOpenDoor` +256,
  `flOpenDuration` +264. None gives the live open/closed state.
- **Doorways are baked walkable.** For 202 door markers found in scene MarkerSets, the 1-unit walk map is walkable
  at the door (140 cases). The 19 blocked cases are props offset in Z, and 43 fall outside the tile footprint.
  The same holds under `DRLG_Blocker_*`. Example: `Mage_Halls_NSEW_01 (DGN_Frac_LostArchives_MainRoom)` has one
  blocker per exit, 3.5 units in from each tile edge. So an **open door is already an exit** for the radar and
  the room announcements, and a **closed door is invisible** to them. D2R instead reads the game's DOOR collision
  bit. Matching it here needs the live open/closed state plus the door's footprint.
- **Door footprint:** `ActorDefinition.aabbBounds` @220 (centre @220, half-extents @232, actor-local). The thin
  axis is local X (the passage direction), the width is local Y. Examples:
  - `ProtoDun_Door`: half-extents (0.25, 1.2, 1.4)
  - `Prison_Prop_Portcullis_01_Dyn`: (0.5, 2.1, 3.75)
  - `DRLG_Blocker_Mage_Halls_01`: (0.675, 2.0, 2.9)

  Rotate by the placement quaternion (RActor +0x750, [client-memory](client-memory.md) §4).
  `ActorCollisionData` holds the same default cylinder for every door, so it is useless here.
- **Live "used" state:** RActor `+0x148 != 0` for clickies (snow piles, backpacks) and doors
  ([client-memory](client-memory.md) §4). **Real chests don't show it** (live 2026-09-30, `ProtoDunKeep_Chest_01`
  356000, `D4MemScan actors --watch` while opening): `+0x140`/`+0x148` stayed `0x4046D66`/0. Instead, a closed chest
  carries a glow effect actor 0.015 units from its centre (`vfx_genericChestGlow_hardpointLight_square` 1357946 and
  `fxKit_chest_genericWedgeRectangular_glow` 1839569), and the game removes it on opening. The game data has 8 such
  actors (`*chest*glow*`, eType 3), referenced only by particles, marker sets and appearances, never by a chest's
  ActorDefinition: the server spawns them, so the kinds that glow are learned live and saved (`d4assist-chests.json`).
- **Re-creation:** chests left the actor list at 16–18 units and came back at ~15 under a new id (same slot, new
  generation), with their state words reset. The app therefore remembers a used gizmo by SNO + spot for the world
  visit (`Game/GizmoUsedSignal`).
- Levers, switch prisoners and blockers: still unchecked (blockers vanish about 10 s after opening).

## 7. Portals, level transitions and the Worldstone (offline, build 3.2.1.73552, 2026-09-30)

- **Portal class (H):** `eActorGizmoType` 2 = `PortalGizmoData`: 227 actors, 209 named `*Portal*`. Switch-type
  pads (gizmo 57) do the same job: `X1_Undercity_WarpPad`, `First_Khazra_WarpPad_*`, `TWR_ExitPortalSwitch`,
  `S14_DRLG_Chamber_PortalSwitch_Exit`. The app's rule (`Game/PortalClassifier`): gizmo 2, or gizmo 57 named
  `*Portal*`/`*WarpPad*`, never `*TownPortal*` (`Portal_Quest_TownPortal` 470136 is gizmo 2).
- **No destination to tell "on" from "back" (H):** `CommonPortalGizmoData` (PortalGizmoData +208) holds
  `eWorldToChoose` +16, `snoSpecifiedWorld` +20, `snoPortalDestLevelArea` +24, `dwEntranceNameToFind` +28.
  117 portals use 7 (generic, e.g. `Portal_Dungeon_Generic` 152702, `Prefab_Portal_Dungeon_Generic` 1839980) and
  the dynamic ones use 0 with world −1: the server resolves both. Markers carry no destination either. The app
  therefore calls a portal "used" when the player appeared or vanished within 15 units of it (`Game/PortalMemory`).
- **Where generic portals sit:** `Prefab_Portal_Dungeon_Generic` in the tile layers of 180 `*_Entrance_01`
  tiles, `Portal_Dungeon_Generic` in 39 more, and about 30 POI, boss-room and arena tiles.
- **`S15_Triad_B_Worldstone` (2638399, H):** one DRLG world with five DRLG level areas (`S15_Triad_B_Worldstone`
  2638402 and `_01`–`_04`) plus `_01_Boss`, `_03_Boss`, `_04_Boss`. The floor warps stay inside the world
  ([runtime-signals](runtime-signals.md) §2) and no floor-to-floor portal actor is placed in client data (M: most
  likely a generic portal placed by the server). Preset tiles `Triad_B_ThroneRoom_*` and
  `Triad_B_WorldStoneChamber_*` hold only start and checkpoint markers. `S15_WorldStoneChamber_Entrance` 2609366
  (gizmo 2) is placed by marker set `S15_TriadB_WaveEvent` 2608075 (quest 2608081, level area `_04`): the throne →
  chamber portal most likely appears with the wave event (M). After Baal, `S15_Triad_B_Boss_QST` 2671537 places
  `S15_Portal_ToLibrary` 2669439 (gizmo 57).
- **Objectives without DPO (H):** the world has no `zone_progress` entry. Its quest is named after it
  (`S15_Triad_B_Worldstone`, 31/2638473): `S15_Arreat_Summit_Altar_A_Gizmo` 2647200 (the Ancients' altar, floor 01),
  the Ancients Korlic 2679638, Madawc 2679640 and Talic 2679642, Baal `S15_Triad_B_Boss_QST` 2671540,
  `S15_TriadB_QST_Soulshard` 2671217 and Tal Rasha 2671529. `DungeonObjectiveReader` falls back to that quest, so the
  altar and the soulshard get objective loops (monsters never do). Eight other seasonal worlds name it after the world
  plus `_DPO` (`S15_Rift_HallsOfTheBlind_DPO` 2629465 and the other S15 rifts, `S15_Lair_Nakrul`, `S15_Playhouse`, the
  S14 chambers; offline 2026-10-21); the reader tries both names.
- **Still to confirm live:** the real floor-exit actor names (`--debug` logs `PORTAL seen` and `ACTOR seen`), and the
  distance at which the player appears from the portal they came through (the 15-unit "used" radius).

## 8. Story switches and quest corpses (offline, build 3.2.1.73552, 2026-09-30)

- **Blood petals (H):** 26 actors are named `*BloodPetal*`. The interactable ones are switches (gizmo 57):
  `Frac_Prologue_BloodPetals_NoSymbol` 1096320 (Nevesk), `Ancients_Prop_Lilith_BloodPetal` 761338,
  `..._BloodPetal_Multifire` 991227 and `IGC_Prop_Lilith_BloodPetal_Persist` 1279804. `QST_Frac_LilithBlood_BloodPetals`
  1457636 is a QuestChest (105), and the `QST_X2_Skov_*_Trigger_Sphere*` ones are triggers (44).
- **No data field tells a story switch from a lever (H):** 1096320 matches `GizmoBlockout_Lever_A` field for field:
  - dwFlags 14680072.
  - No on-click effect and no operate power.
  - `fSwitchCanOperateMultipleTimes` 1.
  - It is placed by the prologue base MarkerSet, not by a quest `_Subzone_` set.

  Candidate rules over the 847 gizmo-57 actors:

  | Rule | Matches | Problem |
  |---|---|---|
  | dwFlags 0x800 | 22 (lootable villager corpses) | misses the petals |
  | on-click effect | 111 | also hits generic props |
  | `SoundGroup_QUE_*` on-click | 13 | too narrow |
  | name `QST_`/`Prologue`/`Quest` | 226 | too broad |

  The app therefore goes by name: `ObjectiveClassifier` makes a gizmo 57 an objective when its name holds `QST_`,
  `Quest`, `Prologue` or `BloodPetal` (e.g. `Frac_Prologue_RitualBonfire` 669960, the prologue brazier). A switch is
  always interactable, so the 226 name matches are quest switches rather than false positives.
- **Quest notes (H for the census, 2026-09-30):** the same name rule makes a sign gizmo (98) an objective: 808 of the
  1,399 are named `QST_` (e.g. `QST_Frac_Glacier_Zak_Triptych_01`–`_03`, the Glacier idol quest's messages, which
  looped the scroll sound before), plus `Quest_Frac_Prologue_Lorath_Clickies_*`, `Prologue_SignClicky_LorathClue_*`
  and other prologue story props. Live, the Triptych carried no quest flag and no `MinimapActive`; reading it sets
  `Gizmo_Has_Been_Operated`, which silences the loop. Town notes (`TWN_*_Sign_*`) stay readables.
- **Quest corpses (H):** 166 of the 954 chest gizmos (1) are bodies (`Corpse`/`Remains`/`Body`). Their marks:
  - dwFlags 0x800 marks 126 (124 bodies).
  - A `SoundGroup_QUE_*` on-click marks 131 (127 bodies); `Prologue_RitualCorpse_Decapitated` 652894 plays
    `SoundGroup_QUE_FracPrologue_RitualCorpse_Interact`.
  - No glow actor exists for them: the 8 `*chest*glow*` actors are chest VFX only.
  - Nothing in the definition says "used", so the signal has to come from memory (client-memory.md §4).

## 9. Friendly NPCs (offline, build 3.2.1.73552, 2026-09-30)

- **Signal (H):** `ActorMonsterData.fIsNPC` (the block behind `ActorDefinition.ptMonsterData`) is 1 on 3498 of the 7510
  eType-1 actors. It covers the prologue monk, Vani, Oswen, Lorath, Neyrelle, Donan, the `TWN_*` vendors, blacksmiths,
  healers, followers, escorts and prisoners. Presence of `ptNPCData`/`ptVOData` and `dwFlags` separate nothing.
- **Hostile stand-ins (H):** 188 fIsNPC actors are on `eDefaultTeam` 19, the hostile monsters' team, e.g.
  `Monster_Frac_Prologue_Vani`. Friendly NPCs are on team 0 (neutral), 2 (friendly) or 1 (critters, prisoners).
  `fIsNPC && team != 19` leaves 3310.
- **Walk beside the player:** hired mercenaries (`snoMonsterFamily` `NPC_Mercenary`) and cinematic stand-ins (`IGC_*`).
  The app leaves those out (`Game/NpcClassifier`), but keeps quest followers and escorts: some must be followed
  (user, 2026-09-30).
- **Not covered:** player summons, pets, mounts and ambient animals (fIsNPC 0).
- **Live check:** `NPC_Frac_Prologue_Monk` was picked at 1.9 units in Nevesk (2026-09-30).
- **Only NPCs the player can use (live 2026-09-30, IllusionWoods, M):** the ACD tells them apart. The Bloodied Wolf to talk
  to (`NPC_Wolphisto_Beast`) held `NPC_Has_Interact_Options` = 1, `Conversation_Icon` = 2 and `Conversation_Icon_Quest` =
  577793. The quest's hell spirits (`QST_Frac_GV2_Wolphisto_HellSpirit_*`), which offer nothing, held `Conversation_Icon` =
  0 and no interact options; all four had `NPC_Is_Operatable` = 1, so that one doesn't separate them. The tap keeps NPCs
  with any of the three set. Unchecked: vendors, townsfolk gossip, escorts (the Vessel of Hatred light carrier).
- **A door with no use mark (live 2026-09-30, M):** `Hell_Fort_Door_A_01_Dyn` 1247789, which the player couldn't use,
  held only `Gizmo_State` = 0. Its DoorGizmoData matches usable doors field for field (`fGizmoPlayerOperable` 1, not
  starting disabled, no condition). Level scripting keeps it shut, so it still loops.

## 10. Boss-fight safe zones (offline, 2026-10-01)

An ally raises a bubble and the player must stand in it to survive the boss's big attack. The app loops a sound at it
from afar and falls silent inside (`Game/SafeZoneClassifier`).

- **Trigger size is readable (H):** `ActorDefinition.ptGizmoData` → `TriggerGizmoData.tTriggerData` (+208) →
  `TriggerData.tTriggerProxData.ptProxData`, a polymorphic array of `SphereProximityData.flRadius`,
  `CapsuleProximityData` (radius, height) or `BoxProximityData.wvOBB`. Checked on named triggers: `Trigger_Sphere_8m`
  r 4, `_16m` 8, `_32m` 16, `_5m` 2.5, so the name gives the **diameter**. Entered/pulse/exited powers at
  `TriggerData` +72/+76/+84. Read as `ActorDefinitionInfo.TriggerRadius` (a box: its narrower horizontal half-extent).

| SNO | Actor | Kind | Fight | Size |
|---|---|---|---|---|
| 1327442 | `QST_Hell_Battlefield_Donan_SuppressingBubble` | trigger (gizmo 44), team 2 | Hell battlefield, quest `QST_Hell_Main_01B_Battlefield` 1120730, boss `QST_Hell_Battlefield_MegaDemon` 1221013 | sphere r 5.25 (H) |
| 2440181 | `QST_X2_Lilith_Bubble_Caster` | monster, team 2, anim `QST_X2_Lilith_BubbleCast` | Skovos mindscape, quest `QST_X2_Skov_Skartara_Mindscape_01` 2418726, boss `…_CouncilBoss_TerrorDemon` 2519459 (wipe power 2558201) | none readable (power `QST_X2_Lilith_CastBubble` 2440191 has no formulas) |
| 972175 | `BCD_Trigger_EliasPalace_SafeZone` | trigger, team 1 | act 3 sandstorm ([campaign-routes](campaign-routes.md) §2) | box (5, 5, 5), half-extents (M) |
| 1277801 | `knight_brute_barrier_border` | effect (eType 3), team 0 | Vigo's dome against Lilith's Lament: act 1, quest `QST_Frac_Underworld2_02` 549310, world `CSD_Frac_Underworld_AncientMausoleum`, boss `grandfather_vampire_boss` 1244924 (its flood attack); also `QST_Caldeum_Knight_Brute_VGN` | ring ≈ 6.4 across from particle scale (L-M); no logic actor |
| 1095630, 1095786 | `CAP_Tier4_Scos_ArchivesofIssalia_SuppressingShrineTrigger` (+`_Entrance`) | trigger, team 1, player-only | Archives of Issalia: entry power nullifies the dungeon's health drain | sphere r 4 / 8 (H) |
| 1950387 | `X1_Raid_Switch_BetaMiniBoss_SafeZone` | switch (gizmo 57), team 0, 4 placed spots | Vessel of Hatred raid, beta-wing miniboss | none readable |
| 1905698 | `QST_Naha_Lingering_Light` | NPC, team 2, placed | "Lingering Hatred" 3 (Travincal): conditions `…_EruLightFollowCheck`, `…_Globe_of_Light`; darkness power `…_Travincal_Darkness` | none readable |
| 1706514, 2469089 | `CMP_Naha_GatesOfTheNecropolis_MovingLight`, `QST_Skov_RathmasArchive_MovingLight` | monster, team 2, spawned | light-buff escorts (`…_MovingLightBuff`) | none readable |

- None of the boss bubbles is placed by a marker: the server spawns them during the fight (H). Which fight each one
  belongs to comes from the quest data; that they shelter from the named attack is read from the names (M).
- **Vigo's dome (2026-10-01):** "Lilith's Lament" is the boss, not an attack. Vigo's power `knight_brute_barrier` 816018
  has no trigger; its effect group `knight_brute_barrier_v2` holds the boss's `lilithsLament_flood_*` effects, so it shelters
  from the flood (H for the link, M that the flood is the "wail"). Only the border effect can show where it is.
  `NPC_Follower_Vigo_Barrier_Trigger` 1045678 is another Vigo (the follower, `GaleValley`/`KorValar`/`Underworld_01`): a
  thin box (0.17 × 1.5 × 1.75, `DetectProjectiles` like the firewall), a cover that stops projectiles, not an area; left out.
- **Akarat's lights** are pickups, not shelters: §11. The Travincal braziers `Kurast_BrazierTravincal_Hatred_01` 1759569
  (switches; weather `…_BrazierSafeZone`) are left out until their lit state is known.
- **Rule:** not on the hostile team (19); a trigger named `SafeZone`/`Bubble`/`Suppressing` with its shape's radius; any other
  gizmo named `SafeZone`; an actor named `Bubble_Caster`, `Barrier_Border`, `Lingering_Light` or `MovingLight`; the last
  three with a fallback radius of 5 (shelter zones in the data measure 5–5.25: Donan 5.25, an Undercity
  safe-zone effect 5.25, `Hell_HoradrimBubble` bounds 5, Elias ±5). Inside = within the radius minus 1 unit.
- **Rejected:** the sandstorm visuals `environmentVFX_sandstorm_safeZone_*` (their trigger already loops), the Undercity snake
  boss pillars `S06_Undercity_SnakePillar_*` (line-of-sight cover), the conversation bubble `QST_Conv_Kehj2_03_Horadrim_Bubble` (eType 4), `npc_mephisto_bloodbubble` (captive Mephisto), enemy
  shields on team 19 (`NPC_QST_X2_Lucion_Bubble`, `…BubbleWrap_*`), `npc_Eru_spiritShield_bubble` (eType 3, one target).
  `Hell_HoradrimBubble` 1090010 (placed next to Donan, Lorath and Neyrelle) is on team 19 with the destructible barriers:
  role unknown, left out.
- **Live checks:** whether the client's actor list shows the spawned trigger and the caster; whether the actor position is
  the bubble's centre and the radius scales with the RActor scale (+0x76C); a box's half or full extent; the Lilith
  bubble's real size; whether the entered power shows on the player as a buff (an exact "inside" signal).

## 11. Boss-fight objects to reach (offline + web, 2026-10-01)

Things the player must go to during a fight, looped until gone or locked (`ObjectiveClassifier`, own settings cue each).
`--debug` logs `ACTOR seen` for `Akarat`/`Orb`/`Barrier`/`SafeZone` actors to confirm them live.

- **Mephisto's stolen skills (Lord of Hatred, campaign and "Echo of Mephisto"):** phase 2 opens by taking every skill and
  scattering them as orbs, walked over to take back; again in the "Eaten" phase (web: Icy Veins, Skycoach guides). Orb actor
  `Mephisto_Boss_P2_OrbActor` 2435143 (monster, team 19, one SNO for every slot); its pickup prop
  `enc_utility_playerPowerSeal_orb` 2665317 (eType 4, half-extent 1.6) and visuals `mephisto_boss_Orb*` (eType 3). Powers
  `Mephisto_Boss_P2_PlayerPowerSeal` 2396108 / `_v2` 2665956, `Mephisto_Boss_P2_OverrideSkill` 2396140 + `_1`..`_5` (one per
  slot); the action bar has `Storyboard_ActionBar_MephistoSkillSteal_*`. Bosses `Mephisto_Boss_P1/P2` 2139279/2220133,
  `UberMephisto_Boss_P1/P2` 2575338/2575340 (world `Boss_Skov_UberMephisto`). The app loops each orb until it leaves the
  actor list and speaks the theft at the first orb and the recovery 2 s after the last (`StolenSkillsAnnouncer`).
  Player-state signal (unconfirmed): the exe's attribute table has `Skill_Override_Active(_Any)`, `Power_Disabled`
  (exe `.rdata` strings are readable offline).
- **Akarat's lights (Vessel of Hatred, Harbinger of Hatred; user: "las luces de Akarat"):** no pool actor or trigger exists
  for `Harbinger_Akarat_HolyPool` 1791011 / `EGB_…` 2148005. The visible lights are `Akarat_Orb` 2004489 (+ `Akarat_Orb_Pillar`
  2005586 on the same spot), spawned by `Harbinger_Akarat_Holy_OrbPickup` 1703471: picking one up gives the player
  `Harbinger_Player_SuperSaiyan` 1572027 / `EGB_…` 2148055, which unleashes a holy barrage at the boss (`harbinger_hatredImmune`).
  Read as empowerment (M-L). Four `Harbinger_ShieldLoc` markers sit 5 units around `Harbinger_Center` (possible spawn spots, L).
  The app loops `Akarat_Orb` (an effect: no "used" signal; whether effects of this kind reach the actor list is unchecked).
- **Horadric Guardian, Keeper of the Cube (Lord of Hatred, quest `QST_Skov_Skartara_06_VaultBoss` 2420639, world
  `CSD_Skov_HoradricVault_Boss` 2556182):** the boss `QST_Horadric_Guardian_boss` 2301098 raises a barrier showing one Horadric
  sigil; the player uses the vessel with that sigil, then stands inside the barrier to break it (web: Fextralife). Vessels
  `QST_Skov_Skartara_WardBreakerShrine_Kulle` 2480807 (−10.7, −10.7), `_Rasha` 2481232, `_Fahd` 2481234, `_Cain` 2481230:
  switches, team 1, set `QST_Horadric_Guardian_Boss` 2329502, `fSwitchCanOperateMultipleTimes` 1, not starting disabled.
  Symbol → vessel: Zoltun → Kulle, Tal → Rasha, Iben → Fahd, Jared → Cain. The barrier and its symbols are effect groups
  (`Horadric_Guardian_harmless_Barrier_<Mage>`), not actors. **Live 2026-10-23 (H):** the guardian's ACD carries the symbol: `Buff_Visual_Effect[2377345 Barrier_Zoltun]` = 1 while a Zoltun barrier stands (with `Invulnerable` = 1), `[2377401 Barrier_Jared]` for the next one (Tal 2377406, Iben 2377346); the guardian's `TeamID` is 19 in the fight though its definition says 1. The vessels' flags don't single one out (all `MinimapActive`, none restricted); a used vessel's `Gizmo_State` turns 1 (Kulle stayed 1, Rasha flipped back within 1.5 s). The quest names only the first barrier's vessel (phase 242 → 271 on `QST_Horadric_Guardian_Boss_Ward_Activate_v2`, 271 names Kulle; 271/277 → 241 on `event_WardDestoryed`); later barriers stay in phase 241. The app reads the guardian's effects (`HoradricWard`): only the named vessel sounds, the guide leads to it, then onto the guardian (barrier reach 4, a guess); in the fight with no barrier up all vessels are silent.

## 12. Structures to break: hatred tumors (offline + live, 2026-10-01)

- **Live** (`CSD_Frac_Underworld_AncientMausoleum`, user: "son esenciales para avanzar"): a hatred tumor is
  `Frac_Cursed_Tumor_01_Corner_2x2_01_Multistage` (actor 1185647), eType 1 (monster), no gizmo, team 19 (hostile), monster
  family `Default`; its ACD has monster hit points (1.5) and no quest or minimap flag. Around it stand its breakable pieces
  `Frac_Cursed_Tumor_{Core,Base,Skirt,Tube,Zit,Small,Pus}_*_Dyn` (gizmo 48, destroyable, no ACD). **Destroyed**, the tumor
  stays in the actor list (it moved to a new RActor id) with **no ACD**; only client remains are left.
- **Offline** (build 3.2.2): 184 actors are named `*_Multistage`; the hostile ones are structures broken by attacking them
  (walls, barricades, doors, totems, blood boils, rubble, props such as Mage Halls mummies). Only **10** are named by a quest's
  callbacks (`arSnonameTokens`, all 3,733 quests read in ~0.1 s): the tumor (`QST_Frac_Underworld2_02`,
  `CSD_VGN_AncientMausoleum_CentralChamberLogic`, `QST_X2_Skov_Philios_Mindscape_01`), the Wardstone altar, Bishibosh's altar,
  the Temple of the Death Speaker's pillar bridge, Elias's door, the Sodden Pact remains, the Prologue Hollow Growth, the
  S07 gnarled cocoon, the Skartara sphinx cracked wall and the S11 Azmodan demon gate. No quest was tracked when the tumor
  was met, so the tracked quest can't be the test.
- **App rule** (`ObjectiveClassifier`, reason `destructible`): a hostile non-gizmo `*_Multistage` actor some quest names gets
  the quest loop; it falls silent once it has no ACD (destroyed). Live: two tumors looped (`reason=destructible`) and
  stopped as `gone` within seconds of being broken. Not yet heard: the other nine.
- **Reachability (offline, 2026-10-28; tester: "the guide will lead you close to them but it won't get you all the way"):** all five
  of the dungeon's tumors stand in `Ancients_Blood_FLEX_POI_CentralChamber_01` (756893, 96×64, placed at (0,0)): (18.5,5.9,8),
  (15.7,55.7,8), (46.0,43.7,0), (82.5,20.9,0), (87.1,34.4,12). Only the third is on the main floor; two stand on platforms
  reached by a ladder (`Traversal_Gizmo_FreeClimb_Up/_Down`) and one in a pocket behind a duck-under, islands of the walk map
  joined only by those traversals, which the guide's links left out (jumps only): `TraceToPoint` found no path and the guide
  pointed straight through the wall. Now every traversal kind but the one-way slide links (`JumpLinkCollector`); offline the
  three get routes over the ladder or duck-under point. The map's third tumor point (15.7,23.7,8) is no marker of these scenes.
- **Arrival short of the tumor (offline, 2026-10-31; tester on 0.1.26: "spots where you can see them but not attack them", the
  Demon-room one only once most of the clutter was smashed):** every route from the main floor ends on the tumor's own floor (the
  ladders and the duck-under are used), but 2.9–3.6 units from its centre: reach was half 0.6 + `InteractUnits` 3, and the search
  stops at the first cell inside it. The tumor spawns with its pieces (Skirt half 1.83, Base 1.51×1.40, Core 1.04×0.94, gizmo 48),
  and all 105 breakables the tile places are flesh webbing and slime; the east platform's (15.7,55.7,8) arrival had the
  `…ExitRight_01` web between it and the tumor, its ladder (17–20,50) wrapped in `…ExitRight_02`/`…ExitRight_01B`. Likely the
  "Demonic Memorial" (level area 488896) is the east wing and the "Angelic Memorial" (561398) the west one (~65 %, from where their
  triggers and `*Entrance*` webs lie). **App rule (unit-tested, not live):** a structure to break is reached within
  `ObjectiveMemory.MeleeUnits` (1.5) of its edge, so the ping leads on through the skirt or web and the arrival chime waits.
- **Tester log 0.1.27 `--debug` (2026-11-01, chamber placed at (−64,−32): world = offline + (−64,−32)):** "almost always leading
  me nowhere for the tumors off the angelic and demonic memorial rooms". The two platform tumors took 15 and 20 minutes. Three
  causes:
  - **Tumors unlisted away from them.** The west platform's tumor (−45.5,−26.1,8) entered the actor list at 5.7–8.3 units and left
    it at 8.5–12, each time under a new RActor id (new slot and generation), for 4 minutes; the north-west one (−48.3,23.7,8) the
    same at ~29 units from the junction at (−19.5,27.9). Missing for 6 polls within 15 units read done, the guide switched to an
    unvisited tile, and back on the next sighting ("done" / "looping again" every few seconds). **App rule (unit-tested, not
    live):** a structure to break reads done only when its remains (a copy without a game record) stand on its spot, or when it
    goes missing with the player within its reach; a ranged kill from afar is done by its remains.
  - **Ladders wrapped in webs that open only when their tumor dies.** `Ancients_FleshWebbing_ExitLeft_01/_02`,
    `_ExitRight_01/_01B/_02`, `_DemonicEntrance_01/_02`, `_OverLookStart_01/_02` vanished ("its game record gone") in the same
    poll as their tumor (19:34:37, 19:35:31, 19:50:08, 19:55:13); no web broke otherwise, while `_Slime_*` blobs broke under
    attacks (60 times). `ExitLeft_02` (138 cells) is centred 1.1 units from the west ladder's foot (−42,−19.7) and `ExitRight_02`
    (216 cells) on the north-west ladder: the guide routed up both ladders through the web (the props' soft cost, no other way
    inside the room), and the player stood against it at (−41.5,−15.2) for 4 minutes. They reached the west tumor on foot from
    the south tile (−2,−2) at (−45.3,−42.5), the north-west one from the north (−52,59.8). **No game-data flag marks these webs:**
    their `DestroyableObjectGizmoData` (`eWreckableStrength` 1, `snoRequiredPower` −1, `eMinimumMonsterRarity` 0, every other
    field) equals the barrels', slime blobs' and barricades'; over all 14,616 gizmo-48 actors `eWreckableStrength` is 1 but for
    13. Their appearance boxes also overreach (`DemonicEntrance_01` covers its tumor, which the player hit standing inside it), so
    they can't be walls. **App rule (unit-tested, not live):** a traversal whose end has no free floor within 2.5 units under the
    standing props is buried; its tile splits into floor regions, joined by its traversals at a soft cost (`PropPenalty` per unit of
    prop to free floor), so the guide goes round through the next tiles and over the ladder only where nothing else reaches the
    platform (src/D4Assist.Navigation/README.md "Traversals in the graph"). The gallery's jump (landing inside `OverLookStart_01`)
    and the duck-under keep free floor within reach and stay open, as they were in play.
  - **Props taking turns (0.1.27 only):** `ExitLeft_02` and `Slime_01` rounded to one spot (−43,−19) and replaced each other every
    poll (326,907 `PROP standing` lines, 30 MB); fixed in 0.1.28 (9f78bc5, keyed by spot and kind).
- **Tester log 0.1.34 `--debug` (2026-11-14, chamber placed at (−64,0): world = offline + (−64,0)):** four tumors "just fine", the
  north-west platform's (−48.3,55.7,8) after 8 minutes: "places where I could technically see the tumor but I was below it".
  - The guide said `via jump at (-44.0,50.0)`, that platform's ladder foot, four times (00:50:33, 00:53:59, 00:55:27, 00:56:12),
    and three times the player stood 1.3–2.8 units from it at (−44.4,52.0), (−44.1,48.7), (−42.7,52.5) for 6–10 s, then walked
    16–19 units off. `ExitRight_02` (216 cells, centred 0.7 from the foot) and `ExitRight_01B` stood from 00:50:11 on; the top's
    `ExitRight_01` and slime entered the list only at 00:56:44, the second the player climbed at (−8,56) (likely
    `BreakableProps.SameFloorUnits`: props count on the player's floor only).
  - The way round lay in tiles loaded from 00:50:30 on: the climb at (−8,56)–(−5,56), the ledge out east at about (−19.5,64),
    `Ancients_Blood_EW_01` at (−32,64) and (−64,64), and back in at (−48.5,64) onto the platform. The player found it at 00:58:41
    coming back from the quest place at (−23.4,120.2): (−49.6,87.9), (−48.9,62.9), (−46.0,55.9). So the prop cost of the ladder
    (`PropPenalty` × units of prop past reach) was under the ~90 units the way round adds, or the ladder did not read buried.
  - Twice the tumor's target gave way to a quest place (`quest-place:700166`, route 122.7 and 60.9): the moment its actor was
    listed (00:50:42), and 5 s after the top's props were (00:56:49). Cause not known; no player height in the log.
  - **App rule (unit-tested, not live):** a traversal a standing prop reaches (a cell within `JumpReachUnits` of an end) that the
    guide pointed at, once the player has stood within reach of that end and walked `TraversalLeaveUnits` (10) from it without
    landing at the other end, is closed: no hop, no room route over it, its tile split into floor regions. It opens when no prop
    reaches it or the guide is switched on again. `--debug`: `GUIDE gives up the traversal (a)-(b)`. `PROP standing` now ends in
    `, invulnerable` when the prop's ACD says so: unknown for these webs.
- **Open (2.5D):** the overlook gallery (Z 12.5) and the floor below touch in the flat walk map at (80,56)–(86,52): from the main
  floor the route to the gallery tumor (87.1,34.4,12) climbs that wall instead of the ladder, and from the overlook entrance routes
  to the others take the ladder backwards and drop off at (80,58). The tile has `m_cellBytes` surfaces (6,688 voxels,
  `SceneReader.SurfaceVoxels`) that `SurfacePathfinder` could search, as the Snake Den's ladders need ([dungeon-data](dungeon-data.md) §4.1c).

## 13. Barrier walls and the targets that open them (offline + live, 2026-10-01)

Live case: `DGN_Frac_Maulwood` (SNO 486082), objective "kill the sentinel to release the barrier". The guide kept leading
the player to unexplored ground behind a bone wall near the entrance, because the floor under it is baked walkable.

- **DPO** `DPO_Frac_Maulwood` 598972 names two kill targets (event 0, H): `bandit_ambusher_female_fire_unique_DGN_Frac_Maulwood`
  1393337 (phase 76, the sentinel the player fought; a unique elite named after the dungeon) and the structure monster
  `DRLG_Structure_Skeleton_SkeletalConstruct_Snow_Thick` 1045720 (phases 63 and 91; eType 1, team 19, family
  `Global_Structure`). No objective text is readable offline (the StringLists are empty in this install).
- **Census (H):** 147 DPO quests, 185 distinct kill targets (event 0): 115 named `*unique*`, 33 `*miniboss*`; 41 dungeons have a
  `DRLG_Structure_*` target. Only `DRLG_Structure_ProtoDunCrypt_SentinelStatues` (LubansRest) is named *Sentinel*.
- **No live mark (live, H):** the sentinel's ACD attributes differ from ordinary monsters' only by fight state
  (`Summoner_ID`, `Last_Time_Inflicted_Damage`, power effect sizes); nothing says "objective". What tells it apart is the DPO.
  A `Symbol_Quest_Proxy` actor stood 14 units away; its role is unknown.
- **The barrier:** three live actors at (48.6,-101): `DRLGKit_fxKit_harmless_barrierWall_bone_01` 726308 (eType 4, ptCollData
  present, collision shape box, nav behaviour 1, aabbBounds centre (0,0,2.5) half-extents (0.5,3,3.5): a wall 1 thick, 6
  wide, 7 tall) plus two pure effects without collision, `fxKit_harmless_persistentBarrier_B` 571328 and
  `fxKit_bone_barrierWall_bonewall_frags` 684342. No quest names any of them and no Maulwood marker set places them: the
  server spawns the wall and nothing in client data links it to its target (L for any other link).
- **Opening (live, H):** after the sentinel died, the player stood 6 units from the spot with the start locations listed 9
  units away: all three barrier actors were gone. So "listed" means standing.
- **Other barriers (offline, H):** 52 `*barrierWall*` actors (demonic 27 marker sets, fog 13, spirits 9, blood 6, bone 5, Khazra
  raid 18) share the same box (0.5,3,3.5) or (0.5,3,3); `OWV_Skeleton_BoneWallSpawner` (111 sets) are ambush walls.
- **App rules:** `ObjectiveClassifier` makes a monster the world's DPO names an objective (reason `KillTarget`, quest loop,
  a guide target once heard); other monsters stay silent. `BarrierObstacles` lays every non-gizmo `*barrierWall*` with a box
  on the 1-unit grid (the door footprint, rotated by yaw), remembers it while the client drops it far away, and drops it once
  the player is within 20 units of its spot without it; `BarrierBridge` hands the cells to the guide's routes
  (`NavigationBridge.SetBlockedCells`) and to the radar (wall cells).

## 14. Carry-and-place dungeons and the doors their receptacles open (offline, build 3.2.2, 2026-10-03)

- **Census (H):** 32 DPO quests ask the player to carry items to receptacles. Every `Receptacle_*` has `nMaxCount` 1, so "place 2"
  means two receptacles side by side: the placing callback (event 77/78) carries `nNeeded` = how many, the pickup callback event
  32 with flags 0x3.
  - Statues ×2 (`Receptacle_AncientsStatue` 466091 ← `Carryable_AncientsStatue` 466092): Hawe_AncientReservoir, Kehj_CollapsedVault,
    Kehj_HakansRefuge, Step_AncientsLament, Step_CarrionFields, Step_ShiftingCity.
  - Bloodstone ×2: AkkhansGrasp, FetidMausoleum, LeviathansMaw, BetrayersRow; ×3: PathoftheBlind, Frac_Zenith.
  - Stone carving ×2: HauntedRefuge, SunkenRuins; ×3: ChampionsDemise. Mechanical ×2: LostArchives, MercysReach, SanguineChapel.
- **Where:** Carrion Fields' pedestals are in `Step_Grassland_FLEX_POI_SilentMonolith_01 (DGN_Step_CarrionFields_SilentMonolith)`,
  25 units apart; Ancient Reservoir's in `Ancients_Flooded_FLEX_POI_BossRoom (DGN_Hawe_AncientReservoir)`.
- **Receptacles beside a door (H):** `DOV_Kehj_HakansRefuge_PedestalsAndDoor` 1199321 (`DRLG_Blocker_Protodun_South_01`),
  `DGN_Step_AncientsLaments_DoorandReceptacles` 1303486 and `DGN_Step_ShiftingCity_SaintsGate` 1093330
  (`DRLG_Blocker_Ancients_Sand_01`), `DGN_Frac_AnicasClaim_BossDoor` 1202279 (one receptacle), `DGN_Scos_Underroot_BlockerAndReceptacle`
  1988089, the S03 Infernal Device vault doors (four receptacles). Door to receptacle: 2.2–6.0 units. No DPO names these doors and
  their data says player-operable, not starting disabled: the script opens them once the receptacles are filled.
- **Live report (2026-10-03, tester):** in a two-statue dungeon the guide led to the pedestal instead of the second statue, and the
  door beside the pedestals looped the quest sound. The app (`Game/CarryGoals`): a receptacle leads the guide only while the player
  holds an item it takes (then in the quest tier), and a closed door within 8 units of a receptacle still empty, not named by the
  DPO, waits silent (quest-locked). Filled receptacles carry `Gizmo_Has_Been_Operated` (§3).

## 15. Boss summoners: monoliths (offline, build 3.2.2, 2026-10-03)

- **Placement (H):** each sits on the very spot of a boss spawner, in a `DOV_*` marker set no other set nests (server-placed):
  `SilentMonolith_DYN` 540576 (door gizmo 0) with `DRLG_Spawner_Skeleton_Boss_Monolith` (`DOV_Step_CarrionFields_SilentMonolith`
  466280, `DOV_Hawe_AncientReservoir_Boss` 691662; Halls of the Damned has its own spawner), `FrozenMonolith_DYN` 1039288 with the
  vampire boss spawner (`DOV_Frac_Zenith_FrozenMonolith`), `MegaDemon_Monolith_01_Dyn_DGN_Step_GrinningLabyrinth` 1059548 (starts
  disabled) and, as a switch, `DGN_Frac_LostArchives_Coffin` with the ghost boss spawner.
- **DPO naming varies (H):** Carrion Fields names none; Ancient Reservoir and Zenith: event 32, shown; Halls of the Damned: event 32,
  hidden; Grinning Labyrinth: event 51 (player in range).
- **Live report (2026-10-03, tester):** a monolith was silent until used, then "looped": most likely the boss (`skeleton_boss`, a DPO
  kill target) standing on the same spot. The app makes every door gizmo named `*Monolith*` an objective (reason `monolith`). A
  door-type objective counts as used only by the ACD marks (`Gizmo_Has_Been_Operated`, `Gizmo_State`), not by the RActor state word,
  which is validated on chests and clickables only. `--debug` logs `LOOP silent … cause=used|unusable` once for an objective silent
  at first sight.

## 16. Bosses a quest phase names, and monster rarity (offline, build 3.2.2, 2026-10-03)

- **Rarity (H):** `ActorMonsterData.eOverriddenMonsterRarity` (+532) holds only -1 (5,991 ordinary monsters), 2 (969 uniques,
  `DRLG_Structure_*`) and 4 (552 bosses and minibosses, e.g. `skeleton_boss`, `Frac_Prologue_demon_mega_miniboss`).
- **Quests naming monsters (H):** 1,459 callback tokens name a hostile monster, 716 distinct; a few are ordinary ones by the dozen
  (`zombie_brute_phys` in `QST_Naha_Ormus1_02`, event 5, need 2; `Flayer` in `SMP_Ambush_Swarm`). So the app loops a monster the
  followed quest's current phase names only when it is a hostile unique or boss (reason `killtarget`, quest tier); its remains
  (no ACD, as the tumor's, §12) are silent.
- **The first campaign dungeon (M):** `CSD_Frac_Prologue_AbandonedTower` 450383 (DRLG, no DPO, no quest named after it). Its quest is
  `QST_Frac_Prologue_Taiga_01` 449539: phase uid 0 opens `Frac_Prologue_Tower_Gate`, uid 8 kills `Frac_Prologue_demon_mega_miniboss`
  1227632 (shown, level area `CSD_Frac_Prologue_AbandonedTower_03`), uid 34 a corpse in `ProtoDun_Keep_FLEX_POI_BossRoom`. The boss
  comes from `Prologue_ManualBossFight` 652902, which no set nests: no offline position.
- **Elites and champions (open, 2026-10-19):** rolled at spawn, so no offline field tells them from ordinary monsters. The
  client binary (build of 2026-10-14) holds names to check live (`D4MemScan acd --names`, an elite next to an ordinary
  monster of the same SNO): attributes `Monster_Affixes`, `Elite_Engaged`, `Unique_Invulnerable`; nameplate templates
  `NameplateTemplate_Champion|SuperElite|Unique`, `Nameplate_Boss`; map markers `Marker_Hostile_SuperElite`, `Marker_Boss`
  (the marker list's kind 10 is a boss, §19). The app's enemy cue covers rarity 4 and 2 only until one is confirmed.
- **DPO phases:** the statue and monolith DPOs name actors by SNO only (no markers). Since 2026-10-04 the world's objective quests
  are `ActiveQuests` candidates (§18), followed whenever the module data holds their phase pair; otherwise DPO kill targets stay
  phase-blind (§13).

## 17. Fire-bowl puzzles: switches lit again and again (offline, build 3.2.2, 2026-10-03)

- `QST_Naha_TombOfAkarat_EruTrial_LightsOut` 1807947: 4× `QST_Naha_TombOfAkarat_EruTrial_Brazier` 1957286 (switch 57,
  `fSwitchCanOperateMultipleTimes` 1, team 1) with `BrazierVFX` markers 1808569. Base game: `SMP_LightsOut` 1257632 with
  9× `SMP_Brazier` 1257617 (same kind).
- 200 of the 847 switches are multi-use (`SwitchGizmoData.fSwitchCanOperateMultipleTimes` +248).
- **Lit signal unknown.** `--debug` logs every multi-use switch once seen and on each change:
  `SWITCH <name> sno=<sno> at (x,y): seen PreviousState=… Gizmo_State=… Gizmo_Has_Been_Operated=… Gizmo_Disabled_By_Script=…
  Operatable=… Disabled=…`, then `SWITCH … : <signal>=<old>→<new>` (`Game/SwitchStateLog`). Light and unlight one to find it.

## 18. Hub dungeons: side-dungeon portals and quests that hand over (live, build 3.2.2, 2026-10-04)

- **`S15_Triad_C_Travincal` 2638641 (H):** one DRLG world. A 7-tile hub (`S15_ZigOut_Naha_Trav_POI_*`) places four portals in
  its tiles' "Game" layers: `S15_TriadC_Portal_KurastSewers` 2647367 and `_FlayerDungeon` 2647355 (tile `__NW_01`),
  `_SpiderCavern` 2647347 (`NE_01`) and `_DuranceOfHate` 2647374 (`SEW_01`). Each one's `CommonPortalGizmoData` has
  `eWorldToChoose` 1, `snoSpecifiedWorld` = this world and its own `snoPortalDestLevelArea` (Sewer01 2638650, Flayer01 2638654,
  Spider01 2638652, Durance01 2638656). The side dungeons are level areas of the same world: warping in and out logs
  `World: back in … (same instance)`.
- **Tile portals (H):** tile origin + marker local position matched the live actor within 0.1 units for three portals (all the
  tiles were unrotated). Portals stream in about 25 units away, so a hub tile counted as visited long before its far portal was
  seen, and the guide then led back to the entrance. `ScenePortalReader` and `PortalMemory` now place portals at tile load.
  Durance's portal appeared only after the three side dungeons (M), so a placed portal still missing when the player stands
  within 12 units is dropped until it shows.
- **Objective portals:** the world has no DPO entry. The quest named after it, `S15_Triad_C_Travincal` 2605635, names all four
  portals, so they lead as dungeon objectives until used (`PortalMemory.ObjectiveDestinations`).
- **Hand-over (H):** the tracked `S15_QST_Main_03_TriadC_01` 2651255 phase 81 has one callback, whose event filter is
  `ScriptEventParamQuest.snoQuest` = 2605635, and names no object. Once the hub quest started, the module-data pair the app reads
  (`QuestPhaseLocator`, RVA 0x30643C8 in this build) switched from {2651255, 81} to {2605635, 8}. The game shows the sub-quest's
  phase in the parent's place, and the parent's phase is no longer found. Two kinds of quest are now "in progress here"
  candidates: any quest a phase of a tracked quest waits on (`QuestPhaseObjects.SubQuests`, recursively), and the world's
  objective quests (`DungeonObjectiveReader.QuestSnos`). Live, the app followed 2605635 through phases 8 → 9 → 16 → 19 → 30 → 27
  → 37 to its end, then the next main quest, 2651257.
- 2605635's phases:

  | Phase | What it names |
  |---|---|
  | 0 | the three side-dungeon portals (use), Khalim's parts, Vilehand |
  | 8 | `S15_Prop_Compelling_Orb_Altar_01_Dyn` 2597583 |
  | 9 | the Durance portal; entering Durance01 |
  | 16 | entering Durance03 |
  | 19 | `Triad_C_Boss_QST` 2670877 |
  | 27, 30 | `S15_Sankekur_NPC` 2643907 |
  | 37 | the soulshard 2671193 |

- **The Compelling Orb** (switch 57, `Hitpoints_Max` 0.001):
  - While it was the step, it held `Gizmo_Is_Quest_Restricted` = 1 without `MinimapActive` (`D4MemScan acd --match Compelling`).
  - It looped silent (`cause=unusable`) until the hub quest was followed. Named by phase 8, it is the quest step.
  - It replaced `S15_Prop_Compelling_Orb_Dummy` 2679384 at the same spot when phase 8 began.
- `D4MemScan quest --sno <quest>` lists each phase's `waits on quest …` and `--find` its live pair.

## 19. Quest objective markers (live, build 3.2.2, 2026-10-04)

- **The list (H):** the client keeps one doubly-linked list of map markers, 0xA0-byte nodes from a pool, for actors the map
  shows whether streamed or not: quest gizmos (levers, doors, portals), invisible quest triggers (`Trigger_Box_2m`,
  `Trigger_Sphere_8m`), quest NPCs, followers and their pets, the player, the mercenary, the boss, DRLG blockers, dungeon doors.
  In `S15_Triad_A_Labyrinth` 2624849: 21 nodes at 08:54, 11 after a rebuild at 09:10. `S15_TriadA_Door1` 2640816 was there at
  (−1115, −219) while the player was 800 units away and the door was no actor. No waypoint in this world, so whether overworld
  waypoints and dungeon entrances are listed is unknown; the dungeon portal `S15_Portal_ToLibrary` 2669439 is.
- **Node** (offsets from the node; next/prev first):

  | Off | Meaning | Conf. |
  |---|---|---|
  | +0x00 / +0x08 | next / prev (the last node's next and the first's prev are the head) | H |
  | +0x10, +0x18 | same u32 in every node, 19 → 21 when the list was rebuilt (generation?) | M |
  | +0x14 | marker id; not the ACD or RActor id; reissued when an actor re-registers (`gen << 19 \| index` is a guess) | M |
  | +0x1C | actor SNO | H |
  | +0x20 | position x, y, z (moving units update live) | H |
  | +0x2C | 0xA2252272 in every node (world instance id?) | L |
  | +0x38 | level area SNO (group 22) of the position | H |
  | +0x4C | TeamID (boss 19, player/followers 2, gizmos 1, a quest NPC 0; matches the ACD attribute) | M |
  | +0x50 | kind: 1 player, 2 follower/pet/mercenary, 8 NPC, 10 boss, 11 gizmo/trigger | M |
  | +0x54 | flags; 0x80 below | M |
  | +0x58 | game tick of the last update | M |
  | +0x68 | SNO of group 51 on the quest NPC (`S15_QST_OgdensSign_SnotspillVis`), else −1 | L |
  | +0x6C, +0x70 | portals: destination world and level area (`Portal_Hell_Boss`: 2624849, `S15_Triad_A_Hell_04` 2611573) | M |
  | +0x74, +0x78 | icon override: Texture SNO (group 44, `2DUIMinimapIcons*`) and frame, else −1 | M |
  | +0x88 | float seconds of the last move for moving units, else −1.0 | L |

- **Head (H):** a 0x68-byte allocation {+0 pool descriptor, +8 first, +0x10 last, +0x18 count}. The head H (what the nodes point
  back to) is that allocation + 8. The pool descriptor right before it (0x38 bytes) holds the chunk array, chunk count, node
  size 0xA0 at +0x20, and `0x600DF00D` at +0x34.
- **No pointer route (H):** process-wide pointer scans (heap and image regions, write-copy pages included) find nothing outside
  the cluster pointing at the head, its pool or the 0x18-byte block {pool, list, arena} before them. The only references are the
  first and last nodes, those sibling allocations and stale stack slots. 32-bit offsets: none. A 240,000-object BFS from G (depth
  4) reaches only the next allocation (a `make_shared` control block at H + 0x68, via G+0xB10 → +0x2E0), never the list, so that
  is adjacency, not ownership. The on-disk `.text` is encrypted, so the owner cannot be found statically.
- **Route = structure scan (H):** the head is in the startup arena of G's own heap reservation, next to job-system allocations:
  the AllocationBase of G is one 883 MB `MEM_PRIVATE` region, and H = base + 0x41DF70 = G + 0x24D230, so it is allocated once
  per process. Scan only that region for H with: [H−8] = pool P with u32 [P+0x20] = 0xA0; [H], [H+8] = first, last; [H+0x10] =
  count 1..20000; [first+8] = H; [last] = H; walking next from first returns to H after count nodes, all with the same +0x10.
- **The head never moves (H):** a tester's log of 2026-11-02 (0.1.30) shows 6 searches in 8 minutes of open world, on half the cores:
  4 found it at 0x1670040F458 each time, 2 found nothing (one took 24 s). Reads failed with no world change, before that search and
  again as it ended; why (a walk torn by the list changing, nodes of two generations) is not known. So the app searches
  once per process, reads a found head without the generation check, and searches again only once the pool stops holding 0xA0-byte
  nodes. `MARKERS list not read 10 times in a row` and `MARKERS list read again after N failed reads` time those stretches.
  In a scratch tool that took 1.0 s to scan plus 0.9 s to check ≈ 4,500 doubly-linked candidates, with exactly one hit. A
  full-process scan (18.9 GB, 11.5 s) found the same single head. Resolved from scratch three times (about 09:08, 09:09, 09:13):
  always 0x1BD8041DF70. Base + 0x41DF70 can be tried first and validated (untested across restarts).
- **Liveness (H):** H stayed fixed from 08:54 to 09:13 while the nodes changed. Pool slots are reused and ids reissued
  (`Portal_ToLibrary` 0x805C4 → 0xC00A03 → 0xA80162 → 0xF80A0A). The boss node came and went with new ids (respawns), and the
  09:10 rebuild dropped the door, the levers, the triggers and `Portal_Hell_Boss`.
- **Which marker is the objective:** no node holds a quest SNO or an objective field; the quest phase names the actor SNO and
  the list gives its position. Hub quest 2625608: phase 91 names Door1 (and `S15_Warrior_NPC_Combat`), phase 134
  `S15_TriadA_Portal_Hell_Boss` 2641510, phase 0 `Triad_A_Boss_QST` 2669049 (the module pair read phase 0 from about 09:01).
  Flag 0x80 (M): Door1 had it (0xB4) while phase 91 named it, and had lost it (0x34) by 09:00. Both portals had it all along:
  `Portal_Hell_Boss` 0xB0 from when it appeared until the rebuild, though phase 0 had already begun, and `Portal_ToLibrary`
  0x80BC, never an objective. The boss objective never had it (0x430 / 0x8430). So 0x80 means "pinned on the map" (portals,
  and a gizmo while it is the objective), not "objective". Match the phase's actor SNOs instead.

## 20. Server-placed objectives and boss clone gates (live, build 3.2.2, 2026-10-04)

- **Levers (H):** `S15_TriadA_Lever1` 2640808 (hub quest 2625608 phase 49, by SNO only) is in no tile layer: the marker sets
  `S15_TriadA_Hell_Ambush1` 2641387 (two levers, 4.2 apart), `_Ambush2` 2641422 and `_Ambush3` 2641423 (one each) place them,
  and the server picks where those ambushes go. They are known only once heard, about 28 units away; a restart of the app used
  to forget them, so heard objectives not done are now saved with the exploration (`ObjectiveMemory.Export/Restore`).
- **The lair door** `S15_TriadA_Door1` 2640816 (phase 91) is in no marker set at all; its position was only in the map-marker
  list (§19).
- **Tile-placed quest gizmos:** a gizmo a phase names by SNO and a loaded tile places (Game/Shared layers) is an objective before
  it is heard (`QuestPlace.Ahead`); dropped unheard when the phase moves on. None in the Labyrinth; the earlier case is
  QST_Frac_GaleValley2_HoradricBook. Since 2026-10-05: near the player it is done only when its actor there is a silent objective
  (used) or, for a tile's copy the map doesn't mark, when no actor of its SNO stands there (never spawned). Until then a copy that
  loops as something else (a door) or not at all waits for the phase: the old "silent within 20 units" rule dropped those 20 units
  short of them. Triggers are not taken from tiles (a generic SNO is everywhere), only from the map list (§19).
- **The Echo of Diablo** (`Triad_A_Boss_QST` 2669049): while `MorluGate_Triad_A_Boss_terrorCloneSource` 2628237 gates stand
  (hostile monsters, 18 HP, not invulnerable, up to ~47 units away), the boss and its `Triad_A_Boss_terrorClone` 2628190 copies
  read ACD `Invulnerable` = 1. Breaking the gates ends it (user). `*CloneSource*` hostile monsters (2628237 and its `_jakarta`
  variant 2650056) loop as `clonegate` with the beacon's 60-unit reach; kill-target loops fall silent while `Invulnerable`,
  now read on bosses and uniques too.
- **Quest companions:** `S15_Warrior_NPC_Combat` 2628769 (`Follower_Quest` 2625608, `Is_NPC`, `Invulnerable`) is named by the
  phase and was looping as a kill target; a quest follower never loops now.

## 21. Key doors and sealed doors: Derelict Lodge (offline, build 3.2.2, 2026-10-16)

- **Report (tester, 2026-10-16, no log):** in `DGN_Frac_DerelictLodge` the guide kept leading to the locked door while the key
  lay on a villager corpse, turned back to the first area's corners once the door was open, did the same at the second area's
  sealed door (open once two monsters died), and never led on to the boss room.
- **World (H):** `DGN_Frac_DerelictLodge` 486112 (DRLG, no placed scenes), level areas 486114, `_02` 603366, `_Boss` 607913
  (named only by the quest), DPO `DPO_Frac_DerelictLodge` 604299.
- **Phases (H for the callbacks, M for the order, read from the pairing of callbacks):** #4 pick up `DGN_Frac_DerelictLodge_Key`
  1172070 (ev 18) by searching `Corpse_Frac_Villager_M_01` 528403 / `_F_01` 528405 (ev 32, need 5; gizmo 1, corpse sound);
  #5 use `DRLG_Blocker_Protodun_Keep_DGN_Frac_DerelictLodge` 1172068 (ev 32; door gizmo, half-extents (0.5, 2.2, 2.2));
  #6 enter `_02`; #0 kill `fallen_brute_cold_unique_DGN_Frac_derelictlodge_01` 742179 and `_02` 742180 (ev 42, need 2);
  #1 hidden lore corpse 1216430; #2 kill `fallen_shaman_miniboss_cold` 732608; #3 enter `_Boss` 607913.
- **The sealed door (L):** no quest actor names it. Either a door gizmo the game unlocks when the brutes die, or a server
  spawned wall as in §13. Unconfirmed until a log of this dungeon.
- **The boss room (H):** nothing offline places it (the DRLG graph is server-only, [dungeon-data](dungeon-data.md)); only the
  map-marker list (§19, +0x38 level area) or the phase's enter trigger could locate it live.
- **Cause in the app (M, from code):** a doorway is baked walkable and a closed door was a wall for the radar only, so the guide
  routed through the locked door to the unexplored ground behind it. Once a door opened, nearest-first exploring preferred the
  first area's leftovers. **App rules since 2026-10-16:** `LockedDoors` lays closed doors the game won't let the player use
  (`QuestLocked` = quest-restricted and not the current step, or `ScriptDisabled`) and doors tried and left closed on the guide's
  routes; an objective at such a door never leads; when any barrier falls the guide explores what it held back first. Not
  live-tested: whether the blocker reads quest-locked during phase #4 is unknown (if it reads usable and loops as the quest step,
  the "tried" rule covers it after one visit). `DOOR …` lines in the log tell which.

## 22. Healing wells and the boss room (offline, build of 2026-10-14, 2026-10-19)

- **Report (tester, 2026-10-16, no guide log):** the guide still never leads into a dungeon's boss room; missing the healing
  well, the player is led back to the dungeon portal. Asked for a healing-well sound.
- **Wells (H):** `Healing_Well_Basic` 141546 (the dungeon well), `_Outdoor` 227733, `_Reusable` 2097390, `_Milk` 2549074 (seasonal):
  eType 2, gizmo type 11, which shrines and pylons share, so the name tells a well. `Healing_Well_Empty` 520224 and
  `Healing_Well_Cursed_MapIcon` 1438267 are eType 4 markers, no gizmo; Empty may be the used look (unconfirmed).
  `Experience_Well_Basic` 2025174 is an XP well. Not wells: `SMP_WishingWell`, `*Inkwell*`, `S02_Bloodwell*`, `S06_Undercity_Prop_Well_*`.
- **Where (H):** only 6 of 4,042 scenes place a well, none in the Game/Shared layers the app reads: `ProtoDun_Keep_FLEX_POI_BossRoom`,
  `Hell_Fort_S_Arena_01`, `ProtoDun_Root_W_Arena_01` (boss rooms or arenas), `Mage_Halls_NE_01`,
  `TT_Hell_Fort_to_Cave_Lava_NS_02`, `Cellar_Skov_W_Entrance_01`. ~70 other boss and arena tiles place none: the server spawns
  most wells, so only the live actor list (or the map marker list, unchecked) finds them.
- **Boss tiles (H):** every `*POI_BossRoom*` tile checked places `Trigger_BossRoom_Entrance` and two `TrackedCheckpoint_8m`; no
  boss spawner is in the marker sets.
- **Likely cause in the app (M, from code):** `LockedDoors` and `BarrierObstacles` learn that a door or barrier is gone only
  within 15-20 units of it. A boss room's door that opens by script when the objective is done, while the player is elsewhere,
  stayed a wall, so the guide ran out of ground and led to the portal. **Since 2026-10-19:** a followed quest moving on from a
  known phase re-arms every locked or tried door and drops every barrier not listed now. Switching the guide off and on already
  re-armed tried doors. Not live-tested; `DOOR re-armed (quest moved on)` and `MAP marker kind 10` lines tell.

## 23. Prisoners that follow the player (offline census + tester report, 2026-10-20)

- **Report (tester, 2026-10-19, nightmare Hallowed Stones, 0.1.13, no `--debug`):** after a portal to another level, an
  objective "right by my character" played the prisoner (corpse) cue, kept following the player, and the guide held there,
  pointing behind them. The log only shows the same-instance warp (`World: back in DGN_Naha_HallowedStones`).
- **Census (`D4MemScan gizmos --match Prisoner`, build 3.2.2, H):** free-able prisoners `DGN_NPC_<Region>_Prisoner_*` are
  NPCs on team 1 (Nahantu has only `…_Naha_{Teg,Umba}_Prisoner_{F,M}_0N_Invulnerable`); `*_Prisoner_Follower_*` actors exist
  (CAMP_Step_Cannibal, CMP_Hawe_Crusader) on team 2, the player's. The dungeon event `DGN_Standard_NPC_Prisoner_Follower`
  1892247 (§2) names no actor. Which actor followed is not known (no `--debug` log).
- **Likely cause (M, from code):** a prisoner NPC has no "used" signal and loops until it leaves the actor list; the guide's
  objective takes the actor's position every poll and is set aside only once the player is 20 units from it, which a follower
  never allows.
- **Since 2026-10-20 (`FollowerWatch`):** a prisoner NPC that walks 8 units while never more than 10 from the player follows
  for good in that world (a prisoner still to free never moves), and a copy of a follower's SNO first seen within 10 units
  (re-created after a warp) follows at once: silent (`LOOP stopped … cause=follows`), so the guide counts it done. Both
  distances unmeasured. Prisoner switches (gizmos) are not watched. Unknown: whether `DGN_Standard_NPC_PrisonerInTrance`
  2329531's prisoner walks while still to free, which would silence it if the player walks beside it.

## 24. Overworld quests that hand over: Wrack & Ruin's eye sockets (offline + tester log, 2026-10-21)

- **Report (tester, 0.1.14, no `--debug`, Hawezar):** at "Following Whispers" (the codex group header
  `CampaignCodexGroup174_Header`, not a quest), objective "Slay the serpents. Return the Serpent's Right Eye", no quest loop
  told where the eye sockets are. The log: `Quest tracked: none` the whole time; `594326` came and went as "in progress here"
  at phase 24 for ~9 minutes near the villager; serpents only as map markers kind 10 (`snake_serpent_poison` 691069,
  `snake_caster_poison` 691072, level area `Hawe_Marsh_Altar`, about (−932, 726)).
- **Quests (H, offline):** `QST_Hawe_Marsh_03` 594326 "Wrack & Ruin": phase 24 ("Find the eyes for the engraved stone at
  Yngovani") names `QST_Hawe_Marsh_YngovaniVillager` (−775, 839) and waits on two hidden quests, both also named "Wrack & Ruin":
  `QST_VGN_Hawe_Marsh_03_BanditScene` 1080159 (survivor, "Slay the serpents", Left Eye) and
  `QST_VGN_Hawe_Marsh_03_DestroyedAltar` 1222498 (Right Eye, "Search the cultist corpses": `corpse_serpentcultist_melee`
  (−840, 946), phase 32). Phase 21 of each, "Return the eye", names its socket. No phase names the serpents. The player
  sees both hidden quests' objectives at once.
- **Actors (H):** `Hawe_Marsh_Snake_Temple_Blocker_Door_Socket_Right_gizmo` 1302768 ("Right Eye Socket") and `…_Left_gizmo`
  1302770, gizmo 57 (switch), team 0, both at about (−777, 825) in `Hawe_Marsh (Hawe_Marsh_Campaign_TempleClosed)`, at the
  `…_Blocker_Door_gizmo` 1261703 ("Engraved Stone Door"). The eyes are inventory items (`Item_QST_Hawe_Marsh_Temple{Left,Right}Eye`
  943276/943277), not carryables. Whether the sockets are `Gizmo_Is_Quest_Restricted` or `MinimapActive`: unknown (ACD flags).
- **Cause (H, code):** the hand-over to hidden quests (§18) was followed from tracked quests only, so an untracked 594326 never
  made 1080159/1222498 candidates; and an overworld quest is found only while one of its objects is loaded around the player,
  so it dropped in and out at the edge of that range.
- **Since 2026-10-21 (`ActiveQuests`):** the hand-over is followed from every followed quest (tracked or found here), and a
  quest found in progress stays followed while its {quest, phase} pair still reads (until it ends or the world changes).
  Not live-tested. Still open: the sockets loop only within the ~25 units the game streams; nothing leads to them from afar in
  the overworld.

## 25. Rathma's soul split: the body left behind (offline, build 3.2.3, 2026-10-20)

In the Rathma fight of "The Weight of a Blade" (QST_X2_Skov_Lycander_05, CSD_Skov_Lycander_RathmasArchive_02, boss
`npcM_Rathma_boss` 2261914) the boss tears the player's spirit out, and it must get back to the body quickly; the body makes no
sound (user, 2026-10-20). The actor data names the mechanic `SoulSplit`: `Rathma_Boss_SoulSplit_Location_Marker` 2502285 (eType 1,
team 19), `Rathma_SoulSplit_resurection_invisibleActor` 2560454 (eType 3), `Rathma_SoulSplit_Trail` 2560422 (eType 3) and
`vfx_Rathma_SoulSplit_*` effects.

Live, the same day (`--debug`, one split, the player died in it): the Location_Markers are five fixed spots round the arena
middle ((-65,-3) to (-71,2)), listed from the fight's start, so they are not the body. The resurrection actor (client-only) was
listed only during the split: first 0.2 units from the player as it began (18:08:07, three seconds after Rathma's line
`QST_X2_Skov_Lycander_05_331`), then it followed the player position read, which is the spirit's (gone at the death menu 7 units
on, still 0.0 from the player). The body itself has no actor in the list. So the app loops the resurrection actor with the quest
sound at the spot it was first seen (`SoulSplitBody`, `ObjectiveReason.SoulBody`).

Second live run (18:16): the loop sounded far right and seemed not to move; the player read was over 20 units from the pinned
spot 6 s into the split and 8.1 at the death menu, with no radar or tile line in between. Players' guides say every button speeds
the spirit up during the split; a forum post calls the soul a disk that rejoins once under the player's feet. Under `--debug`,
`SOULSPLIT` lines now log the player read and every soul-split actor twice a second while one other than the Location_Markers is
listed, and once each actor near the player.

Third live run (18:29-18:48, five splits, all ending in death): the player read stayed at the body. The resurrection actor
appeared 6 s after the split began, 0.0-0.3 from the player, and at the death menu the player read was 0.7-0.9 from it in four
of five splits. So the loop sat on the body, but the app hears from the body as well: the player, steering the spirit, heard it
at their own spot whatever they did. The spirit's position is still unknown (the SOULSPLIT poll lines threw on the first poll and
logged nothing; fixed). A candidate is `vfx_Rathma_SpiritSplit_burstAttractor_playerSpirit_parent` 2554784.

Fourth live run (18:55, SOULSPLIT lines): that reading was wrong. The split goes: the player read jumps 14 units into
`vfx_Rathmos_harmless_persistentCylindrical_SoulSplit_rune_lightbeams_02` at (-70.9,1.8) and stays 4 s (the body); then it jumps
to (-68.0,-2.1) and on to (-63.1,-7.2): the spirit, thrown out, and the player read follows it from then on. The resurrection actor
and `vfx_Rathma_SpiritSplit_sphereCoaster` copies appear with the spirit and move with it; two `Rathma_SoulSplit_Trail` actors
hover about 1 unit beside it. The beam stands on the body the whole split. So the earlier pinned loop sat where the spirit
landed, 5.6 units from the body, and the player walked back to exactly that spot (ended at (-67.5,-1.7)). The loop now sounds at
the beam (`SoulSplitBody`; with no beam listed, where the resurrection actor was first seen). Fifth live run: the loop led the
player back to the body and the fight was won.

## 26. "Speak with Raheir in the Den": a quest NPC the phase doesn't name (offline + tester log, 2026-10-23)

Tester log (0.1.17, not `--debug`): quest `1478570` (Nahantu, "The Hand Remembers the Blade") at phase uid 140 in the Den
(`Mercenary_Hideout`, 1472231), "0 object(s) named", no quest loop and no NPC tap at Raheir.

- **Phase 140 names nobody (H, `D4MemScan quest --sno 1478570 --callbacks`):** two shown callbacks with no `arSnonameTokens`:
  event 32 with `ScriptEventParamActorGroup` gbid 0xF1A1D7BE (snoWorld `QST_Merc_Hideout`; the gbid sits only in an unreferenced
  record of marker set `ZigIn_Kurast_FLEX_POI_BossRoom (QST_Merc_X1_Hideout_BossRoom)`), and event 49 = enter world
  `Mercenary_Hideout`. The talk phases of this quest (43, 94, 125) are event 11 with `ScriptEventParamConversation` plus a
  marker handle, which `QuestScriptMarkerReader` already resolves.
- **The Den's Raheir (H):** `NPC_QST_Raheir_MissingArm_NonCombat` 1677533, placed in `MERC_Hideout (QST_Naha_Campaign_Unlock)`
  and named by `QST_Naha_MercHideout` 1901393 (phases 3, 13, 14), not by 1478570. fIsNPC, team 0, family `NPC_Mercenary`.
  Every hired or reinforcement mercenary of that family (`Mercenary_*`, `ACD_*Mercenary*`, `*_Reinforcement`) is on team 2;
  Raheir MissingArm is the only one on team 0. The other Den NPCs (bounty hunter, Fayira, vendors, Aldkin, Subo) are family `NPC`.
- **Fix (not live-tested):** the NPC tap leaves a mercenary out only on the player's team (`Conventions.FriendlyTeam`), and an
  NPC whose `Conversation_Icon_Quest` value is a followed quest is the quest step whatever its phase names (577793 on the
  Bloodied Wolf is a quest SNO). The log now says `Quest conversation: actor <sno> offers quest <sno> (followed)` once per pair.
  **Open:** which quest the Den's Raheir offers; if it is 1901393 and the app doesn't find that quest in progress, the quest loop
  stays off (the tap still sounds).
- **Census (M):** 6533 of 8266 shown callbacks name no actor. 1466 carry a conversation filter, ~1286 of them with a marker handle;
  speaker → actor by name is weak (speakers are `NPC_QST_Raheir`, actors `NPC_QST_Raheir_*`). 165 shown callbacks are
  `ev32 ActorGroup+Player`; 84 of their 182 gbids resolve through `MarkerReader.ActorGroupMarkers`.

## 27. Act 1 campaign dungeons: triggers behind the player, and the guide's mode (tester logs + offline, 2026-10-27/28)

Tester logs (0.1.18, not `--debug`, act 1 from the Old Mines to the Necropolis): in campaign dungeons the guide "gets you to an
objective, but then you often have to move past where the mod thinks you should be", kept leading back through a gate just
opened, and "fixated on one area ... did not move on when I arrived there". Endgame and seasonal dungeons were fine.

- **The Cradle (`CSD_Frac_Underworld_AncientCity`, quest 486212; H):** the dungeon places `Ancients_Ruins_NS_POI_HoldoutTunnel_01`
  **twice**: the petals door (5,16) of phase 362 matched barrier `demonic_01` at world (−26.7,16.0) and the holdout door (5,16) of
  phase 366 matched `demonic_02` at (−154.8,48.0). Phase 326 (`Trigger_Sphere_8m` (16,16) in that scene + Neyrelle) started as
  the first gate opened and moved on 10 min later, 9 s after the player reached the **second** copy (13:16:02 → 13:16:11): its
  trigger is the next copy's centre. With one copy placed, `InWorld` put it at the first copy's centre, which the player had
  walked through on the way to the gate (the guide pointed back away from the open gate); once the second copy loaded the
  marker was dropped ("placed more than once says nothing") and the guide explored again ("works fine for a bit").
- **Holdout triggers by SNO (H):** phase 140 names `DSH_Generic_Holdout_Trigger` (730852, trigger radius 7) "(any)": every holdout
  tile places one, so the two holdouts already fought led back until the third tile loaded ("you have to travel for quite a ways
  ... before the guide starts taking you forward again").
- **Triggers have no "used" state (H):** every quest place of these dungeons is a trigger gizmo (type 44): `Trigger_Sphere_8m`
  4 units, `_16m` 8, `BCD_Trigger_Sphere_8m` 4, `DRLG_Generic_Boss_Trigger_Sphere_20m` 10, `Quest_FracPeaks_GV_OldMines_Exit` /
  `_Scene` 4. Held on until the phase moved on (the 2026-10-01 rule, phase 154, client-memory §4 "shown vs hidden callbacks":
  that trigger was a hidden callback, the shown step a region farther on), the last one pulled the player back from every
  room; set aside, it came back each time another objective was done (each Necropolis tumor) and at every guide toggle (46
  presses in the logs).
- **App rule (not live-tested):** `ObjectiveMemory` keeps the player's trail (1-unit cells, this world). A trigger named as a
  place, or placed by a tile, is set aside once the player walks out of 1.5× its radius, last one or not; one named on ground
  the trail already covers never leads; neither comes back when another objective is done or the guide is switched on, only
  once nothing is left to explore. Places that need using (an NPC, a petal, a door) keep the earlier rule.
- **The guide's mode (tester request, binding by the user 2026-10-28):** D-pad left held 1 s (or Ctrl+Alt+Shift+E) switches the
  dungeon guide between the objectives and exploring past them; every new world starts on the objectives.
- **Not explained (no `--debug` log):** the Old Mines' pull back after Neyrelle's door (phase 133 names the mine's exit
  trigger in `Cave_Mine_E_Entrance_POI_OldMines_01`, a tile with no start location, and three `Quest_FracPeaks_GV_OldMines_Scene`
  triggers in generic tiles), and the Horadric Vault's slowness to move on to the next point. Vhenard's boss cue in the Mourning
  Shore stopped right after it started: she is a kill target silent while invulnerable (`SteadyInvulnerability`), likely
  between the waves; to confirm with `LOOP stopped … invulnerable` in a `--debug` log.

## 28. Act 2: a step that needs an item from elsewhere, and markers of renamed scenes (tester report + offline, 2026-10-28)

Tester report, then its logs (0.1.18, no `--debug`): in the Weeping Cairns the guide "stayed locked" on the sealed door while a ward
stone had to be fetched from elsewhere; in the Eldhaime Barracks, past the dead knight, it "took me back to the dungeon
entrance, then said the quest objective was below me", and only led to the climb down once the player headed back in.

- **The Weeping Cairns (`CSD_Scos_Hills_WeepingCairns` 522978, DRLG; quest `QST_Scos_Hills_02` 523697; H):** phase 184 names
  `NPC_QST_Scos_Yorin` (5,16) in `Cave_Root_POI_CSD_Scos_Hills_WeepingCairns_DruidTombGate`, the altar
  `ScosglenHU_Druid_Overgrown_Wardstone_Altar_Corner_2x2_01_Multistage` 1046746 (eType 1, team 19: a destructible, hidden
  callback event 0) and `Carryable_RunicStandingStone` 1008173 (gizmo 94, shown callback event 18), both "(any)": no Cave_Root
  tile places either; the gate tile holds the sealed door `ScosglenHU_Druid_Stone_Door_WeepingCairns_Dyn` (3.7,16) and two
  `Receptacle_RunicStandingStone` beside Yorin, and the step ends on a conversation (`QST_Scos_Hills_LockOpen`) at Yorin's
  marker. Yorin was the step's only quest place, held until the phase moved on (§27: places that need using keep that rule),
  so the guide led back to the gate from wherever the player looked for the stone.
- **App rule (not live-tested):** a quest place stood at gives way once walked 1.5× its reach away also while the phase names
  a carryable or a receptacle no objective here stands for yet (not heard, not placed). The stone heard leads; taken (done),
  it re-arms the place, and with the stone found the place holds again. Census of every phase: 100 of 3000 with a non-trigger
  place also name a non-NPC, non-trigger actor no marker places (mostly monsters a spawner raises); limited to carryables and
  receptacles, which `CarryGoals` already models.
- **The Eldhaime Barracks (`CSD_Scos_Eldhaime_Barracks` 806405, DRLG, level areas `_Barracks`, `_Cave`, `_Tomb`; quest
  `QST_Scos_EldhaimeRuin_02` 809146; H):** phases 118, 121 and 162 name markers 18, 32 and 34 of
  `TT_PDKeep_CaveRoot_NS_01 (CSD_Scos_EldhaimeRuins_SecretDoor)` 992192. No scene has that name: the scene is
  `TT_Protodun_Keep_to_CaveRoot_NS_01` 992194, whose own layers are `TT_PDKeep_CaveRoot_NS_01 (Merged)` and `(Game)`; set
  992192 is in no scene's `arLayers` (the server adds it). `QuestScriptMarkerReader` resolved the frame as a scene by name
  only, so these markers read as world space at their scene-local spots ((35.2,10.7), (19.1,18.3), (30.4,16.9)), the spot
  phase 162 led to standing nowhere near the transition tile. The tile is 32x32 with exits N and S and a
  `Traversal_Gizmo_RungClimb_Down` (20.8,15.7,−2) / `_Up` (20.8,17.0,−10) pair, linked by the DRLG traversal links (§27).
- **Frames census (M):** of the marker-set frames in the build, 4019 name a scene, 104 a subzone, 6 a world and 364 nothing;
  of those 364, 164 are carried by one scene's own layers (a renamed scene), 158 by several (a tileset's shared base sets:
  `Cave_Base_N_02` by five `Cave_*_N_02`) and 41 by none (scenes gone from the build). None of the 364 is a world or subzone.
- **App rule (offline-tested, not live):** a frame that names a scene lands there; one naming a world or subzone is world
  space; else the scenes whose own layers carry that frame place it (each copy where its scene is placed once); a frame no
  scene carries is dropped. Real-data test: phase 162's marker lands in `TT_Protodun_Keep_to_CaveRoot_NS_01`. The one-pass
  scene scan adds about 30 ms to the quest index.
- **Tester log (0.1.18, no `--debug`, 2026-10-28; H):** the Weeping Cairns' phase 184 began at 14:20:14 and at 14:20:16 the map
  listed the altar as `MAP marker kind 10: ScosglenHU_Druid_Overgrown_Wardstone_Altar_Corner_2x2_01_Multistage (1046746) at
  (−48.4,−40.8,−8.0)`; the phase moved on at 14:24:46. Kind 10 lists monsters (werewolves and goatmen in the same log), and a
  structure to break is one that never moves, so its marker is its spot. **App rule (not live-tested):** a kind-10 marker of a
  structure (`ObjectiveClassifier.IsStructure`: hostile, no gizmo, `_Multistage`) the phase names leads like a marked gizmo
  (`OBJECTIVE seen ahead (map)`); walking monsters' markers stay out. With it the guide leads from the gate straight to the altar.
- **Tester log, the Barracks (H):** phases ran 118 → 162 (16:25:16) → 121 (16:25:41) → 145 (16:29:40) → 124 → 98, not in array
  order. Phase 121, the one past the climb down, hides marker 32 at (19.1,18.3,−9.9): read as world space it sat ten units
  under the floor near the world's origin, which matches "took me back to the dungeon entrance, then said the quest objective
  was below me"; it is the climb's foot in `TT_Protodun_Keep_to_CaveRoot_NS_01`. The guide was switched off and on at 16:28:06.
- **Not explained:** "at the tomb … it did try and back track me again for a second": phases 228 and 265 name nothing (the
  guide explores). `QST_Scos_EldhaimeRuin_01` 532967 phase 169 is shown in the Barracks but names `Scos_Lowlands
  (Eldhaime_Keep_Ruins_Donan_POI)` markers in overworld coordinates (−1438,−527); a DRLG world places no subzone set, so
  such a marker would lead off into nothing there. Not filtered (no log shows it leading).


## 29. Act 3: sets a prefab places, a sub-quest with no readable phase, jail props (tester report + log + offline, 2026-10-29)

Tester report (act 3 finished) and log (0.1.21, no `--debug`, 2026-10-28): in the Orbei Monastery the guide "couldn't see through
the opening" to the dying monk and "just led near it"; in Guulrahn's jail it led "to where every NPC is hiding before it will
guide you into the actual jail area", and after freeing Oyun it "kept trying to backtrack me" until the exit came near; in
Elias's palace it would not lead "through openings to new areas until I actually passed through them" (not explained, below).

- **Orbei (`CSD_Step_Orbei_OrbeiMonastery` 439752, quest 447920; H):** phase 297 (23:21:04 → 23:40:25) waits on quest 563651
  `DOV_Step_OrbeiMonastery_SermonHallWaves` and names nothing itself; the log reads `447920 at 297, 0 object(s) named` and no
  pair of 563651 ever. That quest's phase 13 names the priest `NPC_Step_OrbeiMonastery_MadPriest_M_Praying` 463199 (marker 26 of
  `DOV_Orbei_SermonHallWaves` 788581, at the set's origin); phase 21 hides a `Trigger_Sphere_32m` on him. The set names no frame
  and no scene's layers carry it: marker 1 of `Zak_Mona_EW_POI_HoldoutTunnel_01 (CSD_Step_Orbei_OrbeiMonastery_SermonHall)`
  places it as a prefab at (16.0,14.6). Read as world space, the priest stood at the world's origin.
- **Census (M):** of 324 frameless, non-blueprint sets the quests name, 210 are placed by prefab markers: 48 by a scene's set
  (Orbei's ghost monks and dying monk, Guulrahn's vignette, Veneration of Destruction, the Temple of the Triune's worship),
  192 by a world's or subzone's (limited-time events, the Pit's obelisks), 135 by another frameless set (bounty templates).
- **App rule (offline-tested, not live):** a frameless set lands where the prefab markers placing it put it, through frameless
  hosts up to `MaxPrefabDepth`: in the host scene, or in world space for a world's or subzone's host; one no chain places stays
  world space. 563651 phase 13 now lands in the tunnel at (16,15); 447920 phase 414's `QST_Step_Orbei_AbbotOrders` in
  `Zak_Mona_NS_02` (2,14), was world (1,−2). An actor group in such a set lands there too, not on every arena footprint (the overlay rule
  for sets nothing places, `QuestScriptMarkerReader.GroupLandings`): `DOV_Step_Guulrahn_SanguineAlley_Vignette_05` phase 40's cannibals were 372 copies, the jail's holdout tunnels
  among them, now 4 in `Step_City_POI_FLEX_Marketplace_01`.
- **App rule (unit-tested, not live):** a quest the followed quests' current phase waits on is followed even when its pair is
  nowhere in the module data, like a tracked quest whose phase is unknown (every phase's actors and scene markers, no world-space
  marker), until the phase moves on; its NPCs' quest icons then read as followed. Log: `waited on: <sno>`.
- **Guulrahn's jail (`CSD_Step_Guulrahn_SanguineAlley` 480664, quest 449298; H):** the cells hold `QST_Step_Guulrahn_Prisoner_M_01`
  1058625 and `_F_03` 1058644 (set `ProtoDun_Jail_NSW_01 (CSD_Step_Guulrahn_SanguineAlley_Jail_Vignette_01)`) and `_M_02` 1058704
  (`ProtoDun_Jail_S_01`), team 0; no quest names them. The prisoner rule (name `Prisoner`, monster or switch) took them for
  free-able ones, and dungeon objectives lead while the quest's place is on a tile not loaded yet (phase 24's jail entrance
  trigger, 00:14:49 → 00:28:00). Census of the rule's 87 actors: the 61 `DGN_NPC_*` (team 1) are the event prisoners; none of
  the 7 `QST_*` is named by a quest. **App rule (unit-tested):** a `QST_` prisoner no quest names is no objective.
- **After Oyun (H):** phases ran 163 (open the cell gate, shown) → 66 (talk to Oyun; the gate `QST_Step_GuulrahnPrison_TEMP_LockedGate`
  named "(any)" by a hidden event 32, the event of operating it) → 146 → 149 (break `Guulrahn_CrackedWall_Multistage`) → 155
  (00:40:53 → 00:44:00). Phase 155 shows only the exit portal (any): its one copy is in `ProtoDun_Jail_S_POI_TunnelExit_01`'s Game
  set (23.7,16.1), beyond the Dregs; it hides `QST_Oyuun_FinalTrigger_Box` (set `…OyuunEscapeD` marker 1, (31.4,16.8) in the same
  tile), the cell gate again (any) and the zombies. A phase starting to name an objective's SNO re-arms it as the quest step, so
  the gate opened earlier led back to the cell until the tunnel's exit loaded. **App rule (unit-tested, not live):** the objective
  the player stands at when a followed quest moves on is done (using it was the step) and a later phase naming its kind doesn't
  call it back from afar; looping again it leads again (`OBJECTIVE done (quest moved on at it)`).
- **Hidden callbacks are no filter (M):** 1388 of 3153 (phase, actor) pairs are named only by hidden callbacks: 675 NPCs, 180
  wells and shrines, 90 switches, 17 carryables, 12 receptacles, 16 doors (`SilentMonolith_DYN` among them).
- **Not explained (need `--debug`):** Elias's palace (`CSD_Kehj_Magnus_EliasPalace`, quest 574680): no phase held long; the
  openings report needs the `GUIDE target` lines. The Throat of Avarice (`CSD_Step_Guulrahn_ThroatOfAvarice`, quest 485695) phase
  284 (00:53:16 → 01:05:30, the guide's mode pressed 8 times) shows one `Trigger_Box` (57,16) in
  `ProtoDun_South_SW_ThroatOfAvarice_MiniBoss`, behind two barrier walls that fell at phases 202/208.

## 30. Acts 4 and 5: an NPC that runs off, stray phase-0 pairs, desks (tester reports + logs + offline, 2026-10-29/30)

Tester logs 0.1.23 (act 4) and 0.1.24 (second half of act 5), no `--debug`.

- **Follow Tysa** (`CSD_Hawe_Wetland_ZakFortCrypts`, quest 567862): phase 85 (22:37:31 → 22:40:40) shows one place, marker 21 of
  `Protodun_Crypt_FLEX_POI_CSD_Hawe_Wetland_BlackTomb` = `NPC_QST_Taissa_Witch_Combat` (25,9), callback event 84, indicator 2; it
  hides the player entering `Trigger_Box_Elias_ZakFortCrypts` (any) and `elias_boss_hawz`/`Elias_Hawe_Spawner`. The marker is where
  she stands with Donan and Lorath; she runs to Elias, and the guide held at the spot until she was heard again near the boss.
  **App rule (unit-tested, not live):** a quest place an NPC marks gives way once that NPC is heard more than 2 units from it (it
  leads itself, then from its last seen spot), or once the player stands there and no copy of it is listed for 6 polls
  (`OBJECTIVE done (its NPC is elsewhere|gone)`). The client's map-marker list showed no quest-NPC markers (kind 10 only).
- **Stray phase-0 pairs** (the serpent trail, open world): 767300 (uid 2 = burn the incense at `Hawe_Bog_Snake_Altar_Bowl_UnLit_01_Dyn`
  (−1097,757)) and 769422 (uid 0 = Lorath (−1098,758), uid 94 = the trail's first `Trigger_Sphere_8m` (−1232,722)) were found only at
  pairs holding 0 (`0x…7B34`, `0x…4484`) while 598875 held the usual slot `0x…D38C`; a pair that reads never searched again, so both
  read phase 0 all along (21:17 → 22:10) and D-pad left, keeping the map's places to the step, offered none. **App rule (unit-tested,
  not live):** a phase reading 0 is searched again every `PhaseSearchInterval` and a pair holding another phase wins; D-pad left
  takes phase 0 as unknown (every marked place of the quest).
- **Act 4 Horadric Vault desks** (`CSD_Frac_Conv_HoradricVault`, quest 577819, "lead Donan to his desks"): the guide routed through
  desks in the Gallery. No phase names a desk (only triggers and `NPC_QST_Donan_Combat`); `QST_Conv_Gale_Donan_Desk` is a spot with
  no collision. Likely the runtime-spawned furniture (`MageHalls_Prop_Furniture_*_Arrangement`, shelves at X 11/16/21, Y≈28.6 in
  `Mage_Halls_E_01`: eType 2, gizmo 48 destroyable, team 1), absent from the voxel walk map. Not confirmed (needs `PROP standing`
  under `--debug`).
- **Breakable props as soft walls** (user decision 2026-10-30: "que la guía los rodee", and stop once the player broke one): gizmo
  type 48 covers 14616 actors (barrels, books, furniture, `Ancients_FleshWebbing_*`, `MageHalls_ControlPoint_*`). Ground box: the
  furniture arrangements (team 1) carry a real collision box in `ptCollData.aabbCollision` (`Table_Medium_Corner_1x2_01_Arrangement`
  half (0.7,1.2,0.8)); single `_Dyn` props only a default 0.4-radius collision cylinder and a 0.4 `aabbBounds` placeholder, but a
  real `aabbAppearanceBoundingBox` (`Table_Medium_01_Dyn` half (0.6,1.1,0.4); barrels 0.2-0.5), centred within ~0.2 of the actor
  (`ActorDefinitionInfo.PropCenter/PropHalfExtents`). **App rule (unit-tested, not live):** a standing prop's cells cost
  `RoomPathfinder.PropPenalty` (50 per unit) in the guide's room routes, so they walk around it wherever the room offers a way and
  through where none does; the bearing doesn't cut across one. Broken: its game record gone after it had one (some props may be
  client-only from the start), `Gizmo_Has_Been_Operated`, or missing from its spot for 6 polls within 20 units; a broken spot stays
  broken in that world (`BreakableProps`, `PROP standing|broken (cause)` under `--debug`, config `BreakablePropsAvoided`). Unknown:
  which signal a broken prop really shows live. The radar reads a standing prop's cells as walls too (`DungeonRadarWorld.SetProps`,
  2026-10-30; the tester asked whether the other cues matched where no walk goes). Room descriptions don't count props.
- **Sub-quest 810088** (`CSD_Hawe_Verge_CorrosiveSwamp_MaggotNest`): its phase 2 names 188 generic `DRLG_Spawner_Maggot_adult` places
  across every tileset, none in `Hawe_Swamp_*`: no lead. The swamp's false "unexplored" exits: [dungeon-data](dungeon-data.md) §4.1d.

## 31. Vessel of Hatred: a tunnel blocked by a story prop, a door opened from the far side, lights-out braziers (tester report, offline, 2026-10-31)

Tester report (0.1.26, VoH campaign; the log of the second half was overwritten, the first half's has no `--debug`).

- **Durance of Hate, second visit** (`CSD_Naha_Teganze_DuranceOfHate_02` 1583521, quest `QST_Naha_LingeringHatred2_01` 1590964; tester:
  after Eru says the old way is blocked, "the guide tried leading me right through something I couldn't walk through"). The world
  reuses the first visit's tunnel tile `CSD_Naha_Lingering_DuranceOfHate_01_NS_POI_BossTunnel`, whose second marker layer
  (`CSD_Naha_Teganze_DuranceOfHate`) places `Hatred_Prop_Blocker_Tubes_Akarat_01_Multistage` 2053482 at about (17.3,21.4) with the
  `QST_Naha_Teganze_Durance_OldNeyrelleRoomTrigger` 1631055 (17.0,20.9) and the shadow barrier `DRLGKit_fxKit_harmless_barrierWall_shadow_01`
  (16.6,20.5); `Hatred_Prop_Blocker_Tubes_01_Multistage` 1783763 stands at (36.3,24.3). The blockers are no gizmos (the sibling is
  eType 1, team 19), so neither `BarrierObstacles` (`*barrierWall*`) nor `BreakableProps` (gizmo 48) takes them, and the walk map
  reads the tunnel as floor. Phases: 5 Eru + the old-room trigger, 26 Eru at the Mephisto boss room (46,38), 29 three
  `QST_Naha_LingeringHatred2_demon_*_unique` + the barrier, 53 Akarat's spirit (43,31), 56/23/102 triggers, 105 Eru, 116 Neyrelle.
  Phase 5's trigger stands at the first blocker (the "way is blocked" talk); the second blocker, 19 units east, lies on the way on.
  Both tubes are eType 1, team 19, ground box half (1.875, 3.75): 3.75 × 7.5 units across the tunnel. **App rule (unit-tested, not
  live):** a structure no quest names (hostile non-gizmo `*_Multistage`, `ObjectiveClassifier.IsStructure`) is a breakable prop
  (`BreakableProps`, ground box from `ActorDefinitionInfo.PropHalfExtents`): the guide walks round it where the room offers a way, the
  radar reads it as a wall, until its game record goes. A quest-named one stays an objective to break (tumors, §12).
- **Dedicant's Cache** (`CSD_Naha_Teganze_AkaratsApostles` 1897953, quest `QST_Naha_TeganzePlateau_01` 1478607): phase 188 names the
  door `DRLG_Blocker_TombOfAkarat_With_Lock_Dyn` 1964501 (gizmo door) at (7,15) in `Cave_Teg_NS_POI_HoldoutTunnel_01`, a `Trigger_Box`
  at (14,16) in `Cave_Teg_S_Arena_AkaratsApostles` beyond it, and Neyrelle. The shown callback (event 52) is Neyrelle entering that
  trigger; the phase ends on the door's use (event 32). 191 names nothing, 196 signs and the same box, 207 Neyrelle (16,16). The
  guide likely led to the locked door as the box's gate (`GuideGate`) and stayed on it after the door opened by script; which
  (the door's open signal, the box, the signs) needs a `--debug` log (`DOOR`, `OBJECTIVE`, `GUIDE target` lines).
- **Tomb of Akarat braziers** (`CSD_Naha_FiveHills_TombOfAkarat01` 1579814, quest `QST_Naha_FiveHills_04` 1478621, phase 71): the phase
  names `QST_Naha_TombOfAkarat_EruTrial_Brazier` 1957286 (switch, multi-use, §17) 372 times (93 arena tiles × 4, one actor group
  3879775415 per puzzle at (6,2), (0,8), (−6,2), (0,−4)) and waits for the sub-quest `…_EruTrial_LightsOut` 1807947 (event 41), whose
  rules are script events: the data has no lit/unlit state. The phase doesn't change when one is lit, yet each brazier fell silent
  once used: the quest step's loop stops on use. **App rule (unit-tested, not live):** a multi-use switch the step names keeps its
  loop once used (`LoopTargetSelector`, reusable: silent only while the game doesn't let the player use it). The lit signal is still
  unknown: a `--debug` run there logs the `SWITCH` lines.
- **Dungeons with no step of their own:** the quests read name nothing in `CSD_Naha_Teganze_AkaratsApostles_02`, `_Library`,
  `_Holdout`, `CSD_Naha_FiveHills_TombOfAkarat01_02`, `_03`, `_MephistoArena`; the guide explores and then leads to the boss room
  (tester: "works pretty well").

## 32. Steps that only await a level area (PR #3 live, 2026-11-01; review fixes the same day)

- **The case:** `S15_Triad_A_Labyrinth` phase 28 names no object; it waits for the player to enter `S15_Triad_A_Cave_04_Boss_QST`,
  a dead-end tile `Cave_Lava_S_Arena_01` (no `BossRoom` in its name) that counted as seen from its doorway, so the guide said all
  explored with the player never inside. The map marked the Summoner there (kind 8), listed only near it (seen 57 units off, gone
  86 off), so what was marked stays known in this world. Phase 160 in Diablo's arena stays read after the area is entered, until
  the hidden quest `S15_TriadA_Boss_Intro`'s four trigger boxes and sphere (marked on a line from the arrival portal) signal
  `S15_TriadA_Intro_Complete`; the straight route to the character missed them and the fight never began.
- **App rule** (`QuestPhaseObjects.EnteredLevelAreas`, `AwaitedAreaDestination`): the map's quest characters (kind 8) and the
  area's triggers lead, else the monsters listed now; portals and the player's own marker never. A place the player reached leads
  no more. Live-confirmed: the Summoner, and Diablo's fight began over the intro triggers.
- **Review fixes (not live-tested):** the monsters lead once every character and trigger is reached (a captive reached by the
  door left the boss unled); a character is one destination by an id of its own, followed within 20 units between marker reads,
  not one per 8-unit spot (an escort walking through left a trail). Kind 8 is any NPC on the map, ambient ones included: an awaited
  area with townsfolk would lead to each.

## 33. Steps that count waves (tester log, 2026-11-02; offline census 2026-11-04)

- **The Condemned Mines** (`CSD_Frac_GaleValley_OldMines` 479002, quest `QST_Frac_GaleValley_Main_05` 480289): phase 164 names the door
  `ProtoDun_DoorLocked` Neyrelle opens; used, phase 149 counts 30 kills of an actor group no marker places (`eEventType` 0,
  `QuestCallback.nNeeded`, `ScriptEventParamActorGroup`) and names nothing, so the guide went exploring in the fight (121 units off),
  and after the player's death nothing led back from the checkpoint (-113.5,29.5). Phase 133 names the way out once the waves end.
- **App rule (unit-tested, not live):** a phase that counts more than one kill and names no object, place, sub-quest or area
  (`QuestPhaseObjects.CountsWaves`) keeps the last quest place the player stood at (`ObjectiveMemory.LastQuestSpot`) as a quest-tier
  goal (`WaveStepDestination`). It holds within 12 units and leads back from anywhere. Monsters the map marks (kind 10) within 30 units
  of it keep it; 20 s there with none lets the guide go on, for a count whose kills lie elsewhere; a marked monster there calls it back.
- **Census (build 3.2.4, 19731 phases):** 1557 count kills, 591 of them name nothing; 10 of those show a dungeon or story world
  (the Condemned Mines, `QST_Skov_Celestia_03` 279 and 283, `QST_X2_Skov_Lycander_Mindscape_01` 58, `QST_Skov_Prologue_03` 235), 556 name no
  world, 71 of those after a place (`DPO_Frac_AnicasClaim` 43 counts 30, `DPO_CAP_Tier3_Step_FallenTemple` 32 counts 10). One kill is a
  monster to find, so it is left out. `D4MemScan quest` prints `counts N kills`.

## 34. Acts 2 to 4 on 0.1.35: an NPC still named, piles of bodies, gates named again (tester logs, 2026-11-14/15)

Tester logs (`--debug`, 0.1.35): act 2 (Weeping Cairns) and acts 3-4 (Orbei Monastery, Guulrahn's jail, Elias's palace).

- **Weeping Cairns** (`CSD_Scos_Hills_WeepingCairns` 522978, quest 523697; H): the first stone placed, phase 184 unlocks
  `ScosglenHU_Druid_WeepingCairns_Door_01_Dyn` (-79.9,4.0) and still names Yorin (525351) with the next ward stone to find. Yorin
  kept looping (questStep), so "done (quest moved on at it)" read "looping again" a poll later and the guide held at him for 25 s,
  then led back to him until the player walked 20 units off. **App rule (unit-tested, not live):** an NPC, place or objective, the
  followed quest moved on at (`MovedOnAt`) leads not while the step names an item to carry not found or not taken from the ground yet
  (`ObjectiveMemory.CarryLeft`); taken, he leads again (§28).
- **Orbei Monastery** (`CSD_Step_Orbei_OrbeiMonastery` 439752; H for the log, M for the cause): piles of three
  `QST_Step_Corpse_Monk_Orbei_M_01` 756449 / `_F_01` 548481 (2.8-3.3 units apart, quest-restricted gizmos the minimap marks:
  `questStep` though no phase names them; the same SNOs elsewhere loop as plain chests). In each pile one went silent when searched;
  the other two kept looping where the player stood: the guide held at one for 70 s, and each objective done later led back to the
  pile. **App rule (unit-tested, not live):** a body done sets aside the bodies within `PileUnits` the player stands at, for good
  until the guide is switched on (`ObjectiveMemory.SetAsidePiles`). Not known: whether those two can be searched at all.
- **Guulrahn's jail, after Oyun** (quest 449298, §29): phase 66 marked five more `QST_Step_GuulrahnPrison_TEMP_LockedGate` 544359 on
  the map (`seen ahead (map)`); phase 155 names the kind again by a hidden event 32 (indicator 3; the shown callback is the exit
  portal) and re-armed all five, so the guide led back to locked cells instead of on through the second
  `Guulrahn_CrackedWall_Multistage` (-303.9,-282.3). **App rule (unit-tested, not live):** a copy known only from the map or a tile,
  of a kind one copy of which was the step (`UsedByStep`), is not called back by a later phase naming the kind. The wall itself is a
  breakable prop, a path penalty only (`ExplorationGuide.SetPropCells`), so the route to the exit trigger goes through it.
- **Elias's palace, the last fight** (`CSD_Kehj_Magnus_EliasPalace` 551995, quest 574680; H, offline + log): phase 44 hides
  `Trigger_Box_EliasTrigger` (marker 23 of set 578414 `EliasPalace_OverlookFight`, set-local (0.97,-3.27)); phase 45 is the fight
  (`elias_boss`, awaits level area 577903 `…_OverlookFight`). No data names who places the set: only the quest's marker handles
  reference it (every group scanned). The server puts it down at a `Dungeon_Boss` spawn location (`MarkerSpawnLocData.gbidSpawnLocType`
  1258990150, GameBalance `SpawnLocTypes`, id = lowercased ×33 hash): the boss tile `ProtoDun_South_S_POI_EliasPalace` (scene 948403,
  Game set 948397 marker 28, local (24.39,15.0), +90° about Z). Placed so, the set's `elias_boss` and Lorath land on the map's live
  markers to 0.1 unit ((-277.0,-111.5), (-278.8,-111.5)) and the trigger at (-260.3,-112.0), mid boss room; read as world space it stood
  at the entrance, so the guide led back from the boss room's door (tester: "tries to backtrack you to unexplored space"). The
  MageHoldout's set 577907 lands the same way in `ProtoDun_South_EW/NS_POI_HoldoutTunnel_01` (their `Dungeon_Boss` at (16,16); the
  rotation matters: without it the boss lands 17 units off). Both tunnel tiles also have a `Dungeon_Boss` spawn location; what tells
  the tiles apart is the level area each set is named after: the tunnels have sets "`<scene> (CSD_Kehj_Magnus_EliasPalace_MageHoldout)`",
  the boss tile none. **App rule (real-data test, not live):** a frameless set no prefab places, named after a level area's tail, lands
  at the `Dungeon_Boss` spawn locations of the tiles with a set of that level area, else of the tiles with no level area's set
  (`QuestScriptMarkerReader.BossSpawnLanding`; `MarkerReader.SpawnLocations`). Census: 128 of the 324 quest-named frameless sets have
  no prefab host (124 are tile overlays within 100 units of the origin, many `*_Cellar_Contents` / `*_DGN_Boss`); only 3 are named
  after a level area (the two Elias sets, `S15_Lair_Rakanishu_Boss`). The rest may hang off other spawn types (`PlayerQuestPrefab`,
  `Dungeon_Quest_Objective`, `Dungeon_Boss_Alt*`, `Dungeon_Boss_Vignette*`), not checked; 358 `Dungeon_Boss` markers exist.

## 35. A sub-quest step only the game's map marker leads to (tester log, 2026-11-18)

Tester log (`--debug`, 0.1.36), act 4, the Corrosive Swamp (`CSD_Hawe_Verge_CorrosiveSwamp` 600744, quest 589546; H):
"it took me through all of the unexplored areas, and then … sent me back to the earlier quest objective" at the Maggot Queen.

- Phase 158 waits on sub-quest 810088 (`D4MemScan quest --sno 810088`): uid 0 enter 8 units of a linked marker in a group, 5 and
  12 kill actor groups (`DRLG_Spawner_Maggot_adult` scene markers of other tilesets' arenas), 9 kill
  `maggot_melee_unique_QST_CSD_CorrosiveSwamp_01` 810097, 20 pick up `QST_Hawe_Verge5_Maggot_Ichor`. Its phase is not in the module
  data, so its places are walked as steps (`ActiveQuests.UnreadSteps`); none lands in this world, and actors are not steps.
- When phase 158 began the game put `Symbol_Quest_Proxy` 56602 (map kind 12) at the queen's hole (111.3,-13.6), where
  `Maggot_Prop_Hole_Edge_3x3_01_Arrangement_SP` was marked kind 12 from the start. The guide used neither. It explored every tile
  (tile (3,-1) counted visited at its doorway, 15 units from the hole, outside the 8-unit trigger) and then said all explored and led
  back to the campfire, 119 units off. The player found the queen alone 5 minutes later.
- **App rule (unit-tested, not live):** in a dungeon, each kind-12 `Symbol_Quest_Proxy` / `MarkerLocation` on this world's map that
  no quest place already stands at (within `ActiveQuests.MarkerReach`) is a quest place the map marks (`GameQuestMarkers.WithMarkers`,
  `GameSession`). It leads like a marked place beyond loaded ground, and is done once the map drops it. The open world's D-pad left
  already offers these markers. Not known: whether the proxy leaves the map when the step ends (markers are logged only when first
  seen; the place's `done (phase moved on)` line will show it).

## 36. A hidden step's actor group led back past a shown step (tester log, 2026-11-21)

- **Seen (0.1.37, act 5, `CSD_Hawe_Wetland_ZakFortCrypts`, the Foul Undercrypts, `--debug`):** at Elias's death quest 567862 went to
  phase 0 and quest 588362 came in at phase 11, naming `BCD_Trigger_Sphere_8m` (-234.6,-15.1) and `NPC_QST_Donan_NonCombat_Horadrim`
  (16.9,14.4). The guide led to Donan, 188 units back at the entrance; he was not there ("its NPC is gone" a minute later), and only
  then did it explore on to the trigger, Tysa and the second exit. Tester: "the guide leads you all the way back to the dungeon
  entrance and then it leads you to follow Tysa".
- **Data (`D4MemScan quest --sno 588362 --callbacks`):** phase uid 11 has a shown callback (event 52, indicator 2) on marker 3 of
  `Hawe_Swamp_SE_01`'s layer 589364 (the trigger) and hidden ones (indicator 3): enter the world (49), a 0.5 s timer (13), and the
  player within range of actor group 743184395 (51), which is where Donan stands at the entrance tile. `QuestScriptMarkerReader` marked
  a marker handle hidden but never an actor group, so Donan's place counted as shown.
- **App rule (unit- and real-data-tested, not live):** an actor group only hidden callbacks of a phase name is hidden like a marker
  handle (`QuestPhaseObjects.HiddenMarkers`, so the open world's D-pad left offers it after the shown places too); in dungeons a quest
  place named only by hidden steps (`QuestPlace.Hidden`, `QuestNames.Hidden`) leads only while no shown quest place of the phase is
  still pending (`ObjectiveMemory.Leads`).

## 37. Nightmare Dungeons on 3.3.0: side vault portals, Horadric altars, reserve chests (forum tester, 2026-12-05)

- **Vault portal held the guide (code, not live):** an unused portal in sight mutes the guide in a non-endgame dungeon while no
  objective waits (`ExplorationGuideBridge.Update`, `PortalMemory.FreshInSight`): meant for the exit portal, it also held at a side
  vault's portal, and explore mode gave no way past (it empties the objectives, the mute's own condition). Explore mode now never
  mutes for a beacon outside the endgame. Which portal it was is unconfirmed: offline candidates `S03_Portal_Dungeon_Vault_*`
  (1725552-1725561), `Portal_Dungeon_Internal_Mage_Halls_HoradricVault` (1439396); a `--debug` log's `PORTAL seen:` names it.
- **Horadric altars (offline):** War Plans talent `Power_Warplans_NMD_2` ("Horadric Hunter") reveals `Warplans_NMD_2_WitchAltar_Switch`
  (2407150, "Horadric Altar") after 25 elites; branch 2A swaps in `Warplans_NMD_2_GoblinAltar_Switch` (2407157), 2B reveals two.
  Both gizmo 57 (switch), named by no quest, so silent before. `InteractableClassifier` now gives `Warplans_*Altar*` switches their
  own cue (`SoundCue.Altar`, the enticement sound, user choice). Not live: whether the game marks the altar operated after use.
- **Reserve chests (offline, cause open):** the sigil affixes are `DungeonAffixDefinition`s with no actor (`Positive_Chests_Gold`
  2281774 "Gold Reserve", `Positive_Chests_Gems` 2336860 "Gem Reserve", `Positive_S09_Horadric_Secret` 2332269 "Horadric Strongroom");
  the chests they spawn are not named by the affix. Every chest type (1, 19, 106) classifies as a chest; no classifier change since
  2026-11-13, so a runtime gate (`GizmoUsedSignal`'s glow rule, `QuestLocked`) or an actor the selector never sees. Needs a `--debug`
  log's `LOOP` lines.
