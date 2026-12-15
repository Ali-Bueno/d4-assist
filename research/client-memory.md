# Diablo IV — client memory structures (read-only)

Recovered 2026-09-28 by **offline** analysis of two read-only captures (`D4MemScan scenes --focus ^Step_`)
taken in `DGN_Step_GuulrahnSlums` (World SNO 708553), build 3.2.1.73552: one at the entrance, one after
the player explored. Game code is encrypted on disk and game RTTI is stripped, so every structure here is
located by **value signature** checked against offline scene data ([dungeon-data](dungeon-data.md)).

## 1. Live scene instance ("CScene", confidence: high)

Offsets relative to the u32 `snoScene` at address `a`. Records live in a pool (stride `0xA00` observed).

| Offset | Type | Meaning | Check against offline data |
|---|---|---|---|
| a−52 | u32 | batch id (generation order) | |
| a−48 | u32 | tile hash `(wp.X/32) << 16 \| (wp.Y/32)` (32×32 tiles; larger tiles unconfirmed) | == a+416 |
| a−44 | u32 | eTileType = exit mask N=1 S=2 E=4 W=8 | == offline mask, == a+420 |
| a−40 / a−36 | u32 | DRLG node id / group id (a multi-tile room shares them) | |
| a−20 | u32 | has-DRLG-info flag = 1 | |
| a−16 | u64 | vtable pointer into the main module (constant across records) | |
| a−8 | u64 | pointer to the scene-definition cache entry (first u32 = SNO) | |
| a+80 | PRTransform | quaternion (x,y,z,w) + world position `wp` | unit quaternion |
| a+136 | 6×f32 | local AABB (center, half-extent) | == offline scene AABB exactly |
| a+160 | 6×f32 | world AABB (center = local center + wp) | |
| a+280 / a+292 | vec3 / f32×2 | `wp` copy / tile size X,Y | |
| a+416 / a+420 | u32 / u32 | tile hash / exit mask: a copy on ordinary tiles, **another cell's** on a large FLEX POI piece (`Ancients_Blood_FLEX_POI_Underworld_01` 96×128: 0xFFFAFFFC / 14 vs 0xFFFCFFFE / 6, 2026-10-01), so not checked | |

**Static route to the pool** (read offline from game code disassembled out of the stale image view,
which is ~41% decrypted; confidence high on code semantics, **not yet validated live**). RVAs are from the
live view base:
1. `G = u64[base+0x368D188]` (game object), then `P = u64[G+0xC18]` (scene container, 0x2B8 bytes).
   Container fields: `+0x100` capacity, `+0x108` maxIndex (inclusive), `+0x2B0` shift, `+0x2B4` mask, and
   16 chunk tables of 0x18 bytes at `+0x120`.
2. Choose the table: `seed = u32[base+0x37CC63C]`, then `k = ((P/0x2B8) + seed) & 0xF`,
   `stride = (0x92F + 16k) & ~0xF` and `chunks = u64[P+0x120+0x18k]`. The seeded choice explains why the
   pool stride differed between sessions (0xA00 in one, 0x950 in the other).
3. Slots: `X = u64[chunks + 8(idx>>shift)] + (idx & mask)·stride` for `idx = 0..maxIndex`. The slot is free
   when `u32[X+8] == 0xFFFFFFFF`. Within a slot, `X+8` = scene id, `X+0x158` = the CScene vtable
   (base+0x2819030), and `X+0x168` = `snoScene` (the scanner's `a`). The game's iterator is at RVA 0xDA7C00.
4. By id: `idx = id & 0x7FFFF`, and the slot is valid only if `u32[X+8] == id`.

The player's scene id is at `RActor+0x7A8`, and the RActor container is at `[G+0xB78]` (§4; an earlier
note called it the ACD container). The static player record's `p−16` holds that scene's SNO.

**Only scenes near the player are loaded** (about two tiles around them); records are unloaded and their
slots reused as the player moves.

**Preset rooms and stale slots** (live pool dump, `D4MemScan scene-route --diagnose --slots`, 2026-09-28, `S15_Triad_B_Worldstone`):

- Large preset rooms are placed as 96×96 pieces (`Triad_B_ThroneRoom_N02_E03_DGN`, `…_N03_E03_DGN`) sharing one node/group id. Their live exit mask is a **subset** of the offline one (offline 15, live 7 and 6), so matching must accept subsets. The tile hash keeps the 32-unit formula.
- A flexible POI room's live mask can also **leave out** a real passage (2026-10-01, `CSD_Frac_Underworld_AncientMausoleum`):
  `Ancients_Blood_FLEX_POI_CentralChamber_01` is live 14, offline 15, yet its floor runs north into `Ancients_Blood_NS_TR8_01`
  (rows 0 walkable at y 29–50 against the tile's y 46–49), where Lilith's trigger is. Without the N exit the guide never
  reached that tile and said everything was explored. Tiles now carry the offline mask too (`AuthoredExitMask`); a side only
  it has is an exit where a walkable run reaches it, never an edge-midpoint guess (`OpeningFinder`).
- A flexible POI room can carry a **superset** instead (2026-10-01, `CSD_Frac_GaleValley_HoradricVault`): `Mage_Halls_FLEX_POI_HoradricVault_01` (64×64 at (0,0), the entrance with the portal) is live 15, offline 9 (N+W), with filler tiles beyond E. Requiring a subset dropped the player's own tile, so the radar and announcements stayed silent there. The matcher now keeps `live & offline`.
- Filler tiles (`*_FILLER_01`) and UI scenes (`PaperDoll_*`, `Portrait_*`) share the pool with `a−20 == 0`; the matcher rejects them.
- Free slots (`id == 0xFFFFFFFF`) keep the old record intact, so a heap scan also finds tiles from earlier floors. Only the route's free-slot check tells live from stale.

## 2. Other records

- **RevealSceneMessage copy** (transient, slots `0x10080` apart): exact d4data wire layout
  (`snoScene` at base+344, transform at base+356, DRLG creation info before it). Disappears soon after load.
- **Revealed-scene list** (96-byte entries): `{u32 idSScene (0x8000n), u32 0xA, u32 sno, u32 1, u32 K}`,
  K constant per dungeon instance. Lists **every** scene of the dungeon from entry on (60 ids in the test
  run) but carries **no position**.
- **Spawn block**: `{id, 0xA, sno, K, vec3 spawn}`; spawn = entrance tile's offline `Start_Location_0` + tile `wp`.

## 3. Local player position

Recovered by position narrowing (`pose-snapshot`/`pose-filter`), then offline analysis of two
`pose-context` captures taken before and after a known move. The player was a Barbarian (`barbarianM`, 176832).

- **Static location record** in the main module's writable `.data` (confidence high; the preferred source).
  Offsets are relative to the position `p`:
  - `p−16` = current Scene SNO. It is the tile containing the player.
  - `p−12` = World SNO.
  - `p−8` = player actor SNO.
  - `p−4` = 0.
  - `p` = vec3 position.
  - `p+12` = the player's number in the game: 1 alone or as party host, 2 after joining a party (live
    2026-09-29, 3-player party: the joiner read 2, then 1 once alone in the Mercenary den). The stale copy
    below holds 0, so "live" means nonzero (`PlayerRecordMatcher.IsLive`). Requiring 1 broke every joiner.
  - `p−8` holds the class actor (`<class>M` / `<class>F`), the same for every character of that class and
    sex. The app derives the 16 player actors from `ActorDefinition.eType == 7` at startup (warlock included).

  This record has one copy in the whole process. It sits at a fixed offset inside the module, so it
  lies at a stable RVA per build. Finding it needs only a scan of the module's writable pages (~8.6 MB),
  and after that each frame reads 32 bytes.
- **Actor record** (heap pool, stride `0x680`; confidence medium-high; it is an **ACD** slot, see §4), with base = `p − 0x7C`:
  - `+0x50` = actor SNO.
  - `+0x6C` = quaternion `(0,0,sin(yaw/2),cos(yaw/2))`, i.e. **heading**: yaw measured from +X towards +Y.
  - `+0x7C` = position.
  - `+0x88` = scale (1,1,1).
  - `+0x580` = LevelArea SNO.

  Monsters probably share this layout, which is unconfirmed.
- The ~270 other "moving" copies are render data (e.g. the six faces of the light's cube-shadow views at
  z+2.5 / z±15) and tick-history rings. The player's **pet** and **mercenary** move with the player too,
  so "moves together" alone does not identify the player. Filter by the player actor SNO instead.

**Live confirmation (2026-09-28, second session and second dungeon `DGN_Naha_SleeplessHollow`):**
- The static record sits at the same RVA `0x3445004` after a game restart.
- It updates live: sampled at 4 Hz, it tracks walking at ~10 units/s.
- The game maps its main image **twice**, both as `MEM_MAPPED` rather than `MEM_IMAGE`:
  - The live view is at `0x7FF798D80000` (same base across restarts). The record there has `p+12 == 1`.
  - A stale view holds the same record with position (0,0,0) and `p+12 == 0`.
- To find the module, match the in-memory PE header (TimeDateStamp + SizeOfImage) against the exe on disk.
- `Client entered world` is logged before the player is placed in the new world (`Warped into destination`
  0.3 s later, `Portal completed` 1.3 s later on the user's PC), so the record can still hold the previous
  world when the log line is read. The app retries the search every second until it matches.

**Screen ↔ world** (fixed camera, measured from four live stick moves):

| Stick | Engine direction | Tile exit it matches |
|---|---|---|
| up | −X −Y | between N and W |
| right | −X +Y | between N and E |
| down | +X +Y | between S and E |
| left | +X −Y | between S and W |

A tile's exit therefore appears diagonal on screen: N = up-right, E = down-right, S = down-left, W = up-left.

## 4. Actors: RActor and ACD pools (both validated live)

Derived 2026-09-28 from game code in the stale image view (same dump and method as §1). Confidence refers
to the code semantics. None of this has been read live yet.

**Both pools use the scene container's 0x2B8-byte template** (H): the same header offsets, 16 seeded chunk
tables, stride `(base + 16k) & ~0xF`, free slot `u32[X+8] == 0xFFFFFFFF`, and lookup `idx = id & 0x7FFFF`.
The evidence is the magic multiply for `P/0x2B8` and the same header reads.

| Pool | Route | Seed RVA | Stride base | Evidence |
|---|---|---|---|---|
| Scene | `[G+0xC18]` | 0x37CC63C | 0x92F | §1 |
| **RActor** (client actor) | `[G+0xB78]`, static | 0x37CC5A0 | 0xC27 | lookup 0x67CF70 ("RActor with ID %d was not found!"), iterator 0xD94C50 |
| **ACD** | `[[G+0xAB0]]`, static (live 2026-09-30, below); the code reaches it per thread via TLS: `[[[[[TEB+0x58]]+0x1A0]]]+0x148`, then `[ ]` | 0x37CC59C | 0x627 | lookup 0x67D0B0, TLS wrapper 0x67D140 ("Missing Player ACD"), iterator 0x15DDAB0 |

**RActor slot** (X = slot start):

| Offset | Meaning | Conf. |
|---|---|---|
| +0x08 | RActor id | H |
| +0x0C | ACD id | H |
| +0x54 | owner/source ACD id (−1 = none) | M |
| +0x5B8 | actor SNO (group 1) | H |
| +0x750 / +0x760 / +0x76C | quaternion / position / scale | H |
| +0x7A4 | world id (SNO or instance id: unknown) | H |
| +0x7A8 | scene id (scene pool) | H |
| +0x7AC | placement: 0 = in the world, −1 = not placed (UI copies) | H |
| +0x140 / +0x148 | gizmo state id / the previous one: 0 at +0x148 until the gizmo is used once (live, below) | M |

**ACD slot** (offline, then live 2026-09-30 on ~35 slots; H): +0x08 ACD id, +0x14 RActor id, +0x48 actor definition
pointer (the same for the same SNO), +0x50 actor SNO, +0x6C/+0x7C/+0x88 quaternion/position/scale (position == the
RActor's), +0xC0 world id (== RActor +0x7A4), +0xC4 scene id, +0xC8 placement (0 in the world, 1 not placed, e.g.
inventory items), +0x2A0 attribute container pointer (getter 0x15F27B0). The block at ACD +0x6C..+0xC8 mirrors
RActor +0x750..+0x7AC.

**ACD pool, live** (2026-09-30, prologue overworld, `D4MemScan acd`):
- Found by a value scan for slots with +0x08 = ACD id, +0x14 = RActor id and +0x50 = SNO of 7 known actors (18.5 GB of
  RW memory in 34 s, 6 hits). Their indices gave stride 0x6A0, the seed formula with k = 8.
- Pointers back: chunk array ← container +0x1E0 (0x120 + 0x18·8) ← a pointer held at `G+0xAB0`. The container
  starts with the ASCII name `ActorCommonData`; its header matches the scene pool (capacity 0x200, shift 9, mask
  0x1FF), and the seed at RVA 0x37CC59C gives k = 8.
- Only networked actors have an ACD (RActor +0x0C != −1): players, monsters, items, server gizmos; decor has none.
  Neither do the `*_Dyn` breakables, the weapons the player wields, nor a carryable in the player's hands (live
  2026-09-30, [dungeon-objectives](dungeon-objectives.md) §3). About 35 slots are occupied. An ACD is freed when its actor leaves the client's range and re-created with a new id
  when it comes back.
- The pool header's max index grows as actors load (live 2026-09-30): a reader that keeps the header from its open
  never finds later slots. The app kept one from start-up, so a dungeon door (`QST_Frac_Glacier_02_Inarius_Base_Door_Main_A_01`,
  ACD 0x1C8007F, index 127) never got its `Gizmo_Disabled_By_Script` = 1 and looped on. It now re-reads the header on
  every actor read, as the RActor pool always did.
- `acd` listing: 10 of 10 gizmos' ACD slots held the same RActor id and SNO.

**Attribute container** (`[ACD+0x2A0]`, 0x230-byte pooled object; live, H):
- +0x00 u32 group id. Four hash maps share one header, {u64 bucket count, u64 bucket array, u64 entry count, f32 max
  load 1.0, …}, at +0x08, +0x38, +0xD8 and +0x108.
- The map at +0x08 holds most attributes: a gizmo has 64 buckets and ~10 entries, the player 512 buckets and 337
  entries. The other maps' roles are unknown; +0x38 repeats a few, e.g. `TeamID` and `Last_In_Combat_Time`.
- A bucket holds a pointer to a node's next-link word L, and a chain ends at 0. Around L: L−8 u32 attribute id,
  L−4 i32 parameter (−1 = none), L+8 u32 value kind (0 float, 1 integer), L+0xC u32 value. Every walk matched the
  map's entry count.
- The values read plain (Level 1, TeamID, HP floats, seeds); the offline xor/ror note concerns another path.
- **Names:** a descriptor array in the module's `.data` at RVA 0x36EFC10, stride 0x58: +0x00 u32 id (== index),
  +0x40 pointer to the ASCII name in `.rdata`; 1366 names for ids 0..0x571. Found by a pointer scan for the
  `Gizmo_Has_Been_Operated` string. The ids are build-specific: resolve them by name.

**Local player:** `GetLocalPlayer` (0x6E4020) scans `[G+0xC98]` with an obfuscated key and returns player
data holding the ACD id (+0x28) and the RActor id (+0x2C). The static record (§3) is simpler.

**Live validation (2026-09-28, `D4MemScan actors`, `X1_Undercity_BugCave_03` boss room):** the RActor route
works. Exactly one placed RActor has the player SNO at the record's position. The list is real: 88 placed
actors, including equipped items, pet, mercenary, the boss corpse, `X1_Undercity_Chest_Attunement2` and the
stash. The farthest was 65 units away, so the client only holds actors near the player. `+0x7A4` is an
instance id (0xFA66BCBF), not the World SNO. `+0x7A8` did **not** resolve in the scene pool with the
`id & 0x7FFFF` rule, so its id space is still unknown.

**Gizmo "used" signal (live 2026-09-29, prologue, `D4MemScan actors --watch`):** when the player used a
chest-type gizmo, `+0x140` (and its copy `+0x144`) stepped from `0x61` to `0x62`, then `0x63` for a backpack. `+0x148` took the
previous value (0 before any use). Across 8 nearby chest gizmos (hollow tree, backpack, snow piles), the 4 the player
had used had `+0x148 != 0` and the 4 untouched ones had 0, and it stayed that way minutes later. The app treats
`+0x148 != 0` as "used" for gizmos only (`ActorState.StateChanged`).
- **Doors:** a village door (`FracturedPeaksHU_Town_Door_02_dyn`) starts with state `0x4046D66` and `+0x148` 0. Once
  opened, it holds `+0x140 = 0x3EC7F2` and `+0x148 = 0x4046D66`; an identical closed door kept 0. The app's door loop
  stopped with `cause=used` at 1.3 units. The player cannot close that door again.
- **Blood petals** (`Frac_Prologue_BloodPetals_NoSymbol`, a story switch, live 2026-09-30, one sample):
  - `+0x140`/`+0x148` never moved.
  - At the interaction, `+0x4D4` and `+0x4DC` went 0 → 0x211 and `+0x1F4` went 1.0 → 0.
  - Of the 35 gizmos nearby, only the used petals had `+0x4D4 != 0`.
  - `+0x1F4 = 0` is also on decor books and on a used door, so it is not a signal.
  - It came 9 s after the use, as the cinematic started. **`+0x4D4` is not a used mark** (second sample, 2026-09-30,
    `Ancients_Prop_Lilith_BloodPetal` in the Darkened Way): 0x1CA on the untouched petal, unchanged through the use, and
    the app, which treated `+0x4D4 != 0` as used, silenced that petal on sight. The rule is gone. After that use the ACD
    held `Gizmo_Has_Been_Operated` = 1 and `Gizmo_State` = 1 (below), and `+0x148` was `0x4046D66`.
- **Villager corpse** (`Corpse_Frac_Villager_F_01_Snow`, chest gizmo, live 2026-09-30):
  - `+0x140`/`+0x148`/`+0x4D4` never moved.
  - At the use, `+0x78` went 0 → −1, `+0xA0` lost bit 0x4, `+0x230` went 1.0 → 10.0 and `+0x130` settled from `…83` to `…87`.
  - None of these means "used". An untouched chest and herb nearby read the same `+0x78`/`+0xA0`/`+0x230`, and the
    reusable ritual brazier flips `+0x130` bit 0x4 too. `+0x78 = 0` with `+0xA0` bit 0x4 marks the gizmo the player
    currently targets.
  - A corpse's used state is not in its RActor slot; it is in its ACD (below).
- Levers and switch prisoners are not checked yet.
Noise when diffing a slot:
- `+0x17C`/`+0x180` tick every frame, and `+0x234` is a timer.
- While the player targets the gizmo, `+0x78` is 0 (else −1) and `+0xA0` bit 0x4 is set; `+0x230` (1.0/10.0) is
  not a used flag (above).
- `+0x720` looks like a distance.

**Gizmo "used" signal in the ACD** (live 2026-09-30, `acd` + a 2 Hz watch of every ACD while the user played; H on
presence): attribute `Gizmo_Has_Been_Operated` (id 0x229 in this build) = 1, mostly with `Gizmo_State` (0x21E) = 1.
- **Controlled test:** a miner corpse (`Corpse_Frac_Miner_M_01`) gained both at the poll of the interaction
  (`acd --match Corpse --watch`). The app reads it as `ActorState.Operated` (`D4Memory/Actors/GizmoOperatedReader`,
  gizmo actors only); after a restart the used miner was judged used at once (`USED by the game's operated mark`).
- Untouched chests, corpses, clickies, herbs and signs don't carry it; items on the ground hold it at 0.
- A Biteberry herb gained both at the poll where the app's RActor signal fired (`cause=used`). At the same time the
  player's ACD gained `Gizmo_Player_State[0x9921918B]` = 1.
- A villager corpse (`Corpse_Frac_Villager_F_01`, ACD 0x3D80059) gained both between two reads a minute apart. Another
  one was re-created 4 times as the player moved; each new ACD already carried both, while the app restarted its
  loop each time. Unlike RActor +0x148, the ACD mark survives re-creation.
- A town sign (`TWN_Frac_Yelesna_Sign_VampireHanged`) gained `Gizmo_Has_Been_Operated` = 1 when read, without
  `Gizmo_State`.
- A story door (`GizmoBlockout_GaleValley_NeyrelleDoor`) read `Gizmo_State` = 0 closed; once opened it held
  `Gizmo_State` = 1, `Gizmo_Has_Been_Operated` = 1 and a `Door_Timer`. A village door already open
  (`Pale_Frac_DoorC_Dyn`, 2026-09-30) held `Gizmo_State` = 1 alone: no operated mark, RActor `+0x148` = 0, not
  usable. The app reads `Gizmo_State` set on a door as open: no door loop, no radar knock.
- Real chests (`Chest_Open`, id 0x220, never seen set), levers and prisoners are not checked.
- **Level and experience** (live 2026-11-13, 3.2.4.74043, `D4MemScan acd --match <class>`, H): on the player's ACD, integers.
  - A level 20 rogue: `Level` 20, `Level_Cap` 70, `Experience_Next_Lo` 6546, no paragon attribute. The game's table
    (GameBalance `ExperienceTable` 1309, `ExperienceLevel.nDeltaXP`, entry 19) gives 139,640 for that level, so 6546 left is
    95.3 % done, as the HUD bar showed: the attribute is the experience **left** to the next level.
  - A level 70 barbarian at paragon 267: `Level` 70 = `Level_Cap`, `Paragon_Level` 267, `Paragon_Experience_Next_Lo`
    302,040,630, and `Experience_Next_Lo` still 7240 (a leftover: at the cap only the paragon pair counts).
  - The `_Hi` halves were unset in both. The name table also lies as plain strings in `Diablo IV.exe` on disk.
  - The game shows no tooltip for a mouse parked on the bar by `SendInput` (preset "keyboard only", mouse aiming off).
- **`Player_In_Town_Level_Area`** = 1 on the player in Kyovashad, Nevesk and Jirandai (same session); not read outside a town.
- **Other players** (L, 2026-11-13): assumed to be RActors with a player class's SNO (eType 7) and an ACD; the reader's own
  record is the closest of the player's SNO. Live: alone in those three towns the scan listed one player actor within 80-120
  units, the player's own, and the app's note stayed silent; no other player was met. Nothing read tells a party member from a
  stranger; leads, by name only: `Player_Is_Party_Invitable`, `Player IDX`, the four player slots at `[G + 0xA80]` (§6).
- **Quest gizmos** (live 2026-09-30, Darkened Way, 2 samples, M): `Gizmo_Is_Quest_Restricted` (0x226) = 1 marks a gizmo
  the quest controls, usable or not:
  - the scripted entrance gate `Qst_Frac_Ancients_UnderWorld_LargeEntrance_Door_01_Dyn` (gizmo 0, the game offers no
    interaction): quest-restricted, `Gizmo_State` = 0, **no** `MinimapActive`;
  - the demon body `Frac_UnderWorld_OreHoist_HangingCorpse_FallenBrute_Dyn` (gizmo 57 switch, the quest's next step, the
    player could use it): quest-restricted **and** `MinimapActive` = 1 (as are NPCs and an elevator nearby).
  The app reads quest-restricted + minimap as the quest step (quest loop) and quest-restricted alone, or
  `Gizmo_Disabled_By_Script` (0x222; seen set live on the Inarius door, 2026-09-30), as not usable yet (silent). The Neyrelle door the player opened
  carried neither. `+0x140` doesn't separate them: a usable village door also starts at `0x4046D66`.
  - **The gate unlocked with no trace:** once the quest advanced (tracked quest 889465 → 486210) the player could open
    it, yet its attributes, `MinimapActive` (absent) and RActor words (`+0xA0` 0x10B) were unchanged, and the player's
    ACD changed only `ManuallyTrackedQuestSNO`. So "quest-restricted off the minimap" is **not** "locked" for doors.
  - At the opening (ACD watch): `Gizmo_Has_Been_Operated` → 1, `Gizmo_State` 0 → 1, `Door_Timer` added; ACD slot
    `+0x518` 1 → 0 (0 on every other gizmo nearby: a closed-door flag, not "usable"), then `+0x258` 0x10 → 0 and
    `+0x614` 7 → 0 about 2.6 s later.
  Other candidates by name, unused: `Gizmo_Visibility_Is_Quest_Restricted` (0x227), `Untargetable` (0x160),
  `Operatable` (0x315), `Disabled` (0x317). `D4MemScan acd --names <regex>` lists the table.
- **Tracked quest:** the player's ACD holds `ManuallyTrackedQuestSNO` = the quest the player tracks (live: 889465
  `QST_Frac_Underworld_01`, then 486210 `QST_Frac_Underworld_02` right after the body was used; `OverrideTrackedQuestSNO`
  exists, never seen set). No per-phase attribute exists (`acd --names Quest|Phase`).
- **Quest → gizmos (offline, H on the 3 live cases):** a quest's callbacks carry a `ScriptMessageMap` whose parameters and
  event filters include `ScriptEventParamMarkerHandle` {`snoMarkerSet`, `nID`} naming a marker in a world layer set
  `<World> (<Layer>)` (world space). `QST_Frac_Underworld_01` names the body (`…_LiftGetsFixed` #34), `_02` names the
  gate (`Hub_Gate` #4), then the city dungeon blocker (`CityDGN_Closed` #4) and the blood petals; script event 32 on all of
  them. The gate is placed twice (`Hub_Gate`, `Hub_Gate_Open`); the live actor kept one ACD across the unlock. Rule the
  app applies (`QuestScriptMarkerReader`, `LiveDungeonSessionReader`): a quest-restricted gizmo is the quest step when on
  the minimap or when the tracked quest names a marker of its SNO within 2 units; otherwise silent. Phase granularity is
  unknown: a later step of the same quest (the city blocker) can sound early. **Solved by the current phase** (below).
- **Quest phases** (live 2026-09-30, build 3.2.2, `D4MemScan quest --sno 486210 --watch` / `--find`): a QuestDefinition's
  `arQuestPhases` each carry a `dwUID` (small numbers: 34, 47, 127, 183, 213, 236, 260, 271, 278, 281 for
  `QST_Frac_Underworld_02`) and their own callback sets, so each phase names its own markers. The array order is not the
  play order: the blood petal is 236, then 271 (`Ancients_Ruins_Blocker_Door` next to it), 260 (a trigger sphere), and
  only then 213, the city blocker that sounded early. The client holds the pair {u32 quest SNO, u32 current phase UID} in
  several places; one is in the module's data (RVA 0x30643CC, the only such pair there), others on the heap, one of them
  a queue of the next phases (236, 271, 260 → 271, 260, 213). All went 236 → 271 when the petal scene's conversation
  ended (not at the use). The app (`QuestPhaseLocator`, `LiveDungeonSessionReader.NamedByTrackedQuests`) finds the pair
  by content in the module data, reads it every actor poll, and names only the current phase's objects (all phases
  while the pair has never been found; a failed search waits 5 s). When a quest ends it can stay tracked for ~50 s
  after its pair is gone (live: 486210 → 486212), so a phase once seen and then lost names nothing. Quest 486212 then
  ran 283 → 350 → 346 → 362 → 326 in `CSD_Frac_Underworld_AncientCity`; the pair stayed at RVA 0x30643CC. Live: `Quest tracked: 486210, 1 object(s) named, phase 271`,
  the city blocker silent.
- **Quest places and DRLG frames** (live 2026-10-01, `CSD_Frac_Underworld_AncientMausoleum`, no quest tracked): the HUD
  said "chase Lilith" while `ManuallyTrackedQuestSNO` was empty; the {quest, phase} pair at RVA 0x30643CC held
  549310 `QST_Frac_Underworld2_02` at phase 80, whose only object is a `Trigger_Sphere_8m` to walk into. In a DRLG dungeon
  the quest's markers sit in **scene** layer sets, `<Scene> (<Layer>)` (`Ancients_Blood_FLEX_POI_CentralChamber_01
  (CSD_Frac_Underworld_AncientMausoleum_CentralChamber)`, `… (Game)`), scene-local: the chamber is placed at (0,0) so its
  (−1, 51) happened to be world space; phase 154's (1, 38) in `FLEX_POI_Underworld_01` placed at (−128, −64) is (−126.8, −26).
  The app (`LiveDungeonSessionReader`): with no tracked quest, the quests with markers in the world's or the visited scenes'
  layer sets (`QuestScriptMarkerReader.QuestsWithMarkersIn`) whose pair the module data holds (`QuestPhaseLocator.FindAll`,
  one pass every 5 s) are followed instead; scene markers land at `wp + rotate(q, local)` of the scene's single placement
  this visit. The current phase's markers become guide destinations in the quest tier (`ObjectiveMemory.ObservePlaces`).
  Live: `Quest in progress here (none tracked): 549310 … phase 135` → 154, `OBJECTIVE seen (quest place): Trigger_Sphere_8m
  at (-126,8,-26,0)`.
- **Shown vs hidden callbacks** (offline, same quest, after the user reached phase 154's trigger and the phase stayed):
  `QuestCallback.eIndicatorType` 2 marks the objective the game shows, 3 a hidden one. Phase 80: shown = player enters a
  level area, hidden = the trigger in the chamber's north passage (a good waypoint). Phase 154: shown = player + an actor
  group (`gbidActorGroup`, a GameBalance id, not resolved) with a map region (`arRegionOverrides`: centre (18.5, 15.4),
  radius 33.9, a 6-point polygon; frame not stated, likely `FLEX_POI_Underworld_01`'s, where the trigger sits on its edge),
  hidden = the trigger at (1.2, 38) the guide led to. So a quest place is not the end of the step: the guide now holds on it
  (one arrival chime, then silence) until the phase moves on, instead of turning to unexplored ground.
- **Trigger size and floor** (live 2026-10-01, second try): the hold came 8 units short and 23 units above the trigger:
  `Trigger_Sphere_8m` has a 4-unit radius (`Trigger_Sphere_16m` 8: the name is the diameter) and its marker is at local
  z −23.2 (world z ≈ −31, the Rathma temple floor) under the walkway at z ≈ −8. The phase moved 154 → 153 only once the
  player went down into the temple; 153 then named the blood petal, which the guide pointed at, exactly where it spawned.
  A quest place now carries its height and its trigger's radius (`QuestPlace.Z`, `GuideDestination.Z/Radius`, an item 3):
  the guide holds only inside it on its floor, and over or under it says once "El objetivo está más abajo/arriba".
- **Quest → gizmos by SNO alone** (live 2026-10-01, `CSD_Frac_GaleValley_HoradricVault`): a gizmo placed by a DRLG tile has
  no world-layer marker, so a phase names it only in its callbacks' `arSnonameTokens` (DT_SNO_NAME {group, id}). Phase 87 of
  549147 `QST_Frac_GaleValley_Neyrelle_06` names `QST_Frac_GaleValley2_HoradricBook` (actor 1036093, gizmo 57) that way;
  the book was quest-restricted, not on the minimap, and stayed silent as "locked". The app now also counts every placed
  copy of an actor the current phase names by SNO (`QuestScriptMarkerReader.PhaseObjects`); only quest-restricted gizmos
  are affected, so NPCs and bosses named the same way (Neyrelle, `Tchort_Boss`) change nothing. Live: `Quest tracked:
  549147, 1 object(s) named, phase 87`, the book looped with reason `quest`.
- **Overworld side quests** (offline 2026-10-02, after a tester's report: "place the wardstones" spots silent, an NPC to
  talk to heard): `QST_Scos_Blycroft_01` (991256, "Fields of Ruin", esES "Coloca las piedras protectoras") phase 14 names its
  three `QST_Scos_Blycroft_Wardstone_base` (gizmo 100) by markers #37/#40/#41 of `Scos_Downs (Scos_Downs_FieldsOfRuin)`, world
  space, in objective sets 15/27/30 inside phase 14 (set 33 counts `Wardstone_Placed` to 3 and links to 49). The data was read
  right; the quest was never followed: only the tracked quest was read, and the "none tracked" fallback matches world and scene
  frames, while 287 of 314 side quests mark their objects in **subzone** frames (`<Subzone> (<Layer>)`, 0 in world frames).
  The app now follows the tracked quests **plus** the quests in progress here (`ActiveQuests`): candidates with markers in the
  world or scene frames, or a world-space marker of a loaded actor's SNO within 2 units (`QuestScriptMarkerReader.QuestsNaming`),
  kept when the module data holds their {quest, phase} pair. An NPC showing a conversation icon whose SNO the current phase
  names (any spot: NPCs move) is the quest step too (`QuestNaming.ItsKind`; phases 3/49/63 name the quest giver Phelan).
  Side-quest census (1489 phases): 501 name an NPC, 175 a classifier gizmo, 310 only a place/trigger marker, 203 only a map
  circle (`QuestCallback.tRegionDefault`/`arRegionOverrides`, unread). **Open:** whether the module data holds the pair of a
  quest that is neither tracked nor the HUD's (RVA 0x30643CC held only the HUD's); check with `D4MemScan quest --sno 991256
  --find` while another quest is tracked.
- **Quest companions** (live 2026-09-30, `acd --match .` in Fractured Peaks): `NPC_QST_Neyrelle_Follower` and
  `NPC_QST_Vigo_Follower`, both following the player, carried `Follower_Quest` = 480289 (the quest), `Pet_Owner_ANN` =
  525136 and `Pet_Type`; no other NPC in range had them. The app silences NPCs with `Follower_Quest` (`AcdFlagReader`).
  Still to see: an escort the player must follow (the Vessel of Hatred light carrier).
- **In-engine cinematic** (live 2026-09-30, the Inarius door scene): the player's ACD held `RTC Playing` (id 0x313 in
  3.2.2; the name has a space) = 1 during the scene and 0 after it. `Busy`, `Invulnerable`, `Untargetable`,
  `CantStartDisplayedPowers` and `Is_Crowd_Control[0x1]` were also on during the scene, but a 30-min watch saw them
  flicker in NPC menus, teleports and short skill moments too, so only `RTC Playing` marks a cinematic. `In_Conversation`
  stayed absent. `D4MemScan acd --match <hero> --range 0.5 --watch N` watches it. A second 6-min watch (Gale Valley)
  saw `RTC Playing` on three times, each for a short story scene (`QST_Frac_GV2_Wolph_PC_01`/`_02`,
  `Frac_GV2_PH_FoundNeyrelle`): on 0.1–0.3 s before the conversation appeared and off within 0.3 s after it ended. It
  stayed 0 through NPC menus, teleports (`Hidden` on) and barks.

## 5. UI state: conversations and menus (live 2026-09-29)

**Method.** `D4MemScan player --snapshot-pointers <file> [--snapshot-count N --snapshot-every-ms M]` writes a depth-1
heap snapshot:
- Every 8-byte word in the live module's writable data that points into readable memory (≈32,000 pointers).
- The first 0x400 bytes at each target.
- About 35 MB per snapshot, one every ~0.55 s.

Snapshots taken in alternating states (closed/open/closed/open) are diffed per `[base+rva]+offset` word. That yields a
static route directly. Diffing the module data alone found nothing: UI state lives on the heap. `D4MemScan peek --address`
then watches the candidates live.

**Conversations (build 3.2.1.73552), used by the app (`D4Memory.Ui.ConversationReader`):**
- Dialogue menu: `u64[base+0x31326A0]` points to the option array, and `u32[base+0x31326A8]` is the option count, 0 while the
  menu is closed. Options are 0x20 bytes each, with the ConversationDefinition SNO at +0x10. The prologue menu with Vani had
  5 options: an empty one (SNO 0), `Frac_Prologue_Village_08`, then `Vani_OPT_03`, `_06` and `_05`. The array keeps
  stale entries after the menu closes.
- Playing conversations: a doubly linked list with its head at `base+0x30D28F8` (next, prev). The head points to itself
  when the list is empty, and each node's SNO is at +0x28. It held `Frac_Prologue_Vani_OPT_03` for the ~5 s of the chosen
  line and nothing before or after.
- The app mutes while the menu is open, and while a playing conversation is one of the menu's options (`ConversationMute`),
  so barks and taunts never mute. Live: "funcionó".
- Conversations started without the menu (quest NPCs, scripted story lines) were missed: a tester heard the cues during
  Deckard Cain. `ConversationDefinition.eConvType` (+0x8, census of 8411): 0 barks and floats (2742), 1 hero lines, town
  gossip and talk-menu greetings (1320, incl. `Vani_OPT_*`), 2 companion chatter (863), **3 standard NPC conversations and
  in-engine story scenes** (2498: `*_OPT*`, `*_Cine_*`, the Cain quest lines), 4 vendors (62), 5 lore books and
  announcements (909), 6 emotes (16). The app also mutes while a type-3 conversation plays (live 2026-09-30:
  `Frac_Prologue_Monk01a(3)`). The `TALK` debug line prints `Name(type)`, or `Name(type npc)` for an NPC line. Undercity
  guide lines mix types 0 and 3.
- Type 1 with an NPC speaker also mutes (villagers without a menu). Rule: mute if any line, lineset or case node of the
  ConversationDefinition has a `snoSpeaker` other than the hero's Speaker SNO `Player` (SNO group 72). The nodes are
  polymorphic arrays under `arRootNodes`; each node's `dwType` is its type's hash key in `definitions.json`, so sizes and
  fields come from the schema (`ConversationDefinitionReader.IsNpcTalk`, `SnoBlob.PolymorphicElements`,
  `TypeSchema.TypeName`). Census of the 1320 type-1 conversations: 502 hero-only (all 396 `HRO_*` error lines and the
  `*_Player_*` story lines; not muted), 796 NPC-only, 12 mixed (muted), 10 without lines (not muted). Every `TWN_*` gossip
  line is NPC. `eSpeakerTarget` does not separate hero from NPC. Live: `TWN_Frac_Kyovashad_VLG_G17(1 npc)` muted.

**Dialogue menu, build 3.3.0.74415 (live 2026-12-08, Bryce in Cerrigar: a quest option and `QST_Scos_Cerrigar_Fetch_03`):**
the 3.2.1 pointer + count is gone, and no data pointer leads to an array holding the options (`conversations --menu-probe`:
0 candidates). Found by diffing `sno-scan` hits open/closed: the options are **slots inline in the module data** at RVA
0x3608C38, 0x48 bytes each, filled from the first. A filled slot: 16-byte id at +0x00, heap pointer at +0x10, u32 at +0x18,
FFFFFFFF at +0x1C, module pointer at +0x20, the ConversationDefinition SNO at +0x30 (0 for the quest option). A free slot:
`FFFFFFFF 7FFFFFFF 0 0`, then one module pointer shared by every free slot at +0x10 and FFFFFFFF at +0x1C. Closing the
menu resets every slot to free; 13 slots were seen. The playing list (0x309FE08) kept the 3.2 shape: found while Bryce
spoke, empty after. `ConversationReader` reads up to 12 slots until the first free one; `ConversationDiscovery` looks for
filled slots (conversation SNOs or 0) followed by at least two free ones sharing a module pointer.

**Menus (build 3.2.1.73552), used by the app:** a heap table of screen records, located by scan.
- Name hash (UI controls and screens): `h = h * 33 + c` over the lowercased ASCII name, u32. `UIControlHandle` is
  `{ snoUI, hash(control name) }` (UI SNOs are group 46, e.g. `Inventory` 4007, root control `inventory_dialog_mainPage`).
  d4data field hashes are the same value `& 0x0FFFFFFF`.
- Screen registry: a hash table on the heap, 24-byte entries `{ u64 next, u32 key @+8, u32 padding, u64 value }`. `key` is
  the name hash, `next` is 0 or a chained entry with the same layout, `value` points to the screen record. The u32 after
  the key is leftover heap padding (0 in one session, 0x258 in the next), so only the u32 is matched. It held ~290 screens
  in 2026-09-30 (292 of the 441 `screen_*` names in memory had a validating record). `screen_DungeonCompanions` flips its
  whole flag word constantly, so it is not a real open bit.
- Screen record: `u32` at +0x10, **bit 0 = open**. +0x58 points into the main module (a callback, RVA 0x64D210 here).
- A second table with the same keys points to name strings. Its +0x58 holds text, so the module-pointer check rejects it.
- No static route. Pointer climbs from the table found only allocator bookkeeping and coincidental paths: owners are
  probably obfuscated like the pools (§1, §4). The app scans private RW memory upward for the key and validates the record.
  The table sat ~72 MB into the first heap arena. The scan is parallel (half the cores): on 16 cores and a 14 GB heap a
  full-heap miss took 8.7 s (57 s sequential) and a hit 0.3 s (3.3 s); the 7 screens were found in 0.3–1.8 s. After a
  character switch the UI is rebuilt and the old records stop validating (the first scan during loading found nothing,
  43 s sequential), so `MenuScreenTracker` retries 5 s after a scan and doubles the wait after each miss up to 60 s
  (`FirstRetryDelay`, `MaxRetryDelay`).
- Which screen opens with what (voice-guided snapshot series, 2–3 toggles each, all consistent):

| Screen | Open for |
|---|---|
| `screen_MenuPanel_Default` | inventory, skills (the character panel; with a controller other panels go through it) |
| `screen_MainInGameMenu` | map, pause menu (`screen_Map` also toggles with the map) |
| `screen_Signs` | reading a sign or notice board |
| `screen_Mailbox_Default` | Horadric shipments |
| `screen_Shop_default` | vendor (buy/sell) |
| `screen_crafting_default` | artisans: blacksmith and occultist live (the name is generic) |
| `screen_Stash_default` | stash |
| `screen_ActionBar_Left` | assigning a skill to a button (pad); the skills panel closes while it is open |
| `screen_Abilities_Expanded` | the skills panel's wide view (right stick on the skills panel, pad), where a skill is put on a button; `screen_MenuPanel_Default` and `screen_Abilities_Default` close while it is open (live 2026-12-13, build 3.3.x on Steam; watched since then, with the five `screen_PlayerProfile*_Expanded` screens, not seen open) |
| `screen_InteractPopup` | an NPC's interaction menu (live 2026-09-30, build 3.2.2: Neyrelle, one option; the conversation-options search found no dialogue menu while it was open) |

Each of these 8 was seen opening and closing live 2026-09-30 with a watcher that logged every registered screen's open
bit (the occultist also uses `screen_crafting_default`). The app watches 89 screens (`MenuScreens.Watched`): these 8, every
other side panel and the full menus opened on purpose. A side panel is a `<name>_Default` screen with Left/Right variants
(split-screen layouts, though `ActionBar_Left` opened alone in single player); the registry held 41 such screens. The
`ActionBar` family is the skill assignment, not the HUD bar: its screens stay closed in play. Left out too:
screens seen open during normal play (Chat, SocialNotifications, ConversationSubtitle, GenericSkillTreeTest,
StoreDetails_v2, Mailbox_Right, and after a character switch InGameLogout, WorldTiers, FollowerSwap, ModalRenameLoadout).
`screen_WorldTiers` is watched since 2026-11-01: it is the difficulty statue's menu (`Gizmo_World_Tier_Select`, gizmo 103,
in Kyovashad at (−1440.4,153.5)), where D-pad left switched the guide (tester); its open read after a character switch was a
stale record, which the seen-closed rule below keeps from muting. Not yet seen open live.
- The open flag is one byte: real toggles change only it (`0xE7010100` ↔ `0xE7010101`, `0` ↔ `1`), and all 292 records
  held 0 or 1 in play. During a character switch freed records read junk (`0xFFFFFFFF`, `0x876747B5`), so any other value
  makes the record invalid. **But a stale record can still validate** (live 2026-10-04): after a character switch,
  `screen_Hall_Of_Fallen_Heroes` read 1 from entering the open world for 6 minutes (Darkened Way included), muting every cue,
  while a fresh locate found its new record at another address reading 0. The app now locates every record again on each
  world change (`MenuScreenTracker.Relocate`), and (2026-10-05) counts a record as open only once it has been seen closed:
  the stale record read open from the moment it was located, a real menu toggles from 0. A record read open first never
  mutes, and a scan that skips it (`Locate(..., exclude)`) looks for the live record at once; the 15 s re-check stays as
  a last resort for a record that goes stale after it was seen closed (not seen live). The tabs of the character panel (`screen_Mercenary_Default`,
`screen_WarPlanActivities_Default`) open inside `screen_MenuPanel_Default`. `screen_InteractPopup` was open ~4 s during an
interaction: the NPC interaction menu, watched since 2026-09-30.

- Other toggles seen: the inventory's paper-doll camera record (`screen_Inventory_default` + `Camera 000`, flag `0xCE600` →
  `0xCE601`) and `screen_Abilities_Default` (skills). The map and the pause menu also set flags near HUD screen names
  (`ActionBar_Right`, `InteractPopup`).
- Dead ends: two allocator counters that follow what the UI loads (`[base+0x3046290]+0x358`, `[base+0x30434F0]+0x318`),
  and depth-1 module-pointer diffs. Full control-path strings (`Root.NormalLayer.*`) exist only for store screens.
- Method: `screen_*` strings scanned once, then 1 KB around each re-read per state. A Python script spoke each step through
  PRISM ("Abre el mapa.", "Cierra el menú.") and waited 8 s. Words constant within each state and different between them
  were kept.

## 6. Consequences for the assist

- The whole scene list is revealed at entry; positions exist only for loaded scenes. The layout is
  therefore accumulated by polling the loaded CScene window as the player explores. This naturally
  limits knowledge to what the player has approached, matching the "no reveal of unexplored areas" rule.
- Validation in the test run: 10 placed tiles, **12/12 adjacent exit pairs consistent**, and the layout
  matched the player's described route.
- Where the minimap keeps positions of unloaded scenes is still unknown.

**Surviving game updates (live 2026-09-30, build 3.2.1.73552 → 3.2.2.73764, TimeDateStamp 0x6A973496 → 0x6AAD7D16).**
Every RVA moved, by different amounts (G −0x1C870, attribute names −0x206D0, playing list −0x274F0); the structure
offsets (G+0xAB0/0xB78/0xC18, pool header, stride bases, slot and record fields, conversation layout) did not. So the
app keeps only the structure layout (`GameBuildOffsetsTable.Layout`) and finds the addresses at session start:
- **G** (`BuildOffsetsDiscovery`): every heap-looking u64 in the module's writable data (≈425,000) is tried as G; the
  one whose `[[G+0xAB0]]` container starts with `ActorCommonData` (and whose scene and actor containers are set) wins.
  New build: RVA 0x3670918. 118 ms in the app.
- **Attribute names:** the `Gizmo_Has_Been_Operated` string in the module, the data pointer to it (descriptor +0x40),
  back by id × 0x58 to the table; entries 0..2 must hold their own ids. New build: RVA 0x36CF540.
- **Pool seeds are not read** (`PoolContainer`): in the chunk table in use, occupied slots hold ids with
  `id & 0x7FFFF == index`; the other 15 tables (or another stride) don't. The first 64 slots of each table are tested with
  the layout's stride, then every 16-byte stride from 0x100 to 0x2000 if the record size changed; ≥ 2 matches, no
  contradiction. Kept per container. Live: scene k = 6, 9 slots; RActor and ACD pools read (25/25 ACD PASS).
- **CScene vtable:** not checked any more; `CSceneRecordMatcher` validates each record.
- **Conversations** (`ConversationDiscovery`, `ConversationAddresses`): only findable while live. The playing list is a
  data word H whose first node's prev is H and whose +0x28 is a ConversationDefinition SNO; the dialogue menu is a data
  pointer followed by a count 1..16 whose options are all conversations or 0. The app searches every 5 s in the background
  (≈0.5 s per search) until found, and saves the RVAs per build in `d4assist-addresses.json` next to the exe. New build:
  playing list RVA 0x30AB408 (found while an NPC spoke, empty again after); the dialogue menu not seen yet.
- **Wrong matches (issue #11, 2026-12-08):** a tester's file held menu RVA 0x342C7C0 (always "open": cues muted for good),
  the dev copy 0x35B8C08 (dropped live within 2 s). Both were tables shaped like the 3.2 menu, which no longer exists (§5:
  the 3.3.0 menu is an inline slot array); the tester's playing list 0x309FE08 was right. Rules now: the **dialogue menu**
  is searched only while `screen_InteractPopup` is open, every match is a candidate, and one is confirmed after a full
  cycle in step with that screen (options while open, none once closed, checked 2 s after the screen changes); a
  watched RVA out of step for 2 s in a row is dropped and skipped for the session (`DialogueMenuSync`): the slots empty
  at once on close and the screen registry follows a poll later. Live end to end (Ked Bardu pilgrim): 1 candidate,
  0x3608C38 confirmed on close, reopened menu read `QST_Skov_Prologue00_0013` and muted, unmuted on close. Without screen state the menu is
  unused. The **playing list** mutes once seen empty (live: confirmed after Bryce's line), is dropped when never empty
  for 10 min, and its search walks every node back to the head. Only confirmed parts are saved (`DialogueMenuRva`,
  `…Confirmed`); the old `OptionsPointerRva` is ignored. `TALK` found/confirmed/dropped lines are always logged.
- The screen registry (§5) and the player record (§3) were already found by content.
- Build 3.2.1.73552's RVAs stay in this file (§1, §4, §5) for reference.

**Build 3.3.0.74415 (season, live 2026-12-01, TimeDateStamp 0x6AFB6217): the first update that moved structure offsets.**
G's RVA 0x3665EF8 and the attribute table 0x36C4C40 were found as before, but the app read no actor or scene (issue #9:
`Layout: pools unreadable`, `Self-check: Actors FAILED`, the guide blocked by a false "difficulty statue" menu, F2
unreadable). What moved, found with `D4MemScan containers` and `gcheck`:
- **G's containers:** "RActors" G+0xB78 → **0xB70**, "Scenes" 0xC18 → **0xC10**; "ActorCommonData" stayed behind a pointer
  at 0xAB0. Every container in G starts with its ASCII name (G+0xAF8 "Splines", 0xB60 "Lights", 0xB70 "RActors", 0xC10
  "Scenes", 0xC80 "CWorlds", 0xD08 "Decals", …), held directly or behind one pointer, and the pool header (capacity
  2^shift at +0x100, shift/mask at +0x2B0) is the same in all of them.
- **G's plain fields** moved with the container after them: the map object (map view, world-tier menu) 0xC78 → **0xC70**
  (still "Scenes" + 0x60). The world tier 0x990, world states 0xA58 and player block 0xA80 (before "ActorCommonData")
  stayed. The old 0xC78 pointer is another object whose +0x3F0 is set, so the statue menu read as open all the time.
- **Currencies:** the array moved in the player slot, + 0x7688 → **+ 0x7788**, and grew 98 → 99 entries. Each entry is
  {i64 amount, u32 0, u32 0x7FF7}, the entry before it holds 0xFFFFFFFF. The cinders (25) and hearts (66) kept their
  eCurrencyType (ItemDefinition.eCurrencyType in the 3.3.0 files). Gold 1,687,062,703 matched the inventory.
- **Unchanged:** RActor and ACD slot fields (`layout`: all seven as known), strides (RActor 0xCA0, scene 0x950, ACD 0x650
  from the known stride bases), the player record, the screen registry (91/91), waypoints (36), completed quests (447),
  world states (788), the map-marker list, the CScene record (`gcheck` in Nahantu's open world: 7 scene slots, scene SNO
  at slot + 0x168, unit rotation at +80, grid positions at +96 such as (480,96) for S06_E02 around the player at
  (514,132); drlg 0 as expected outside a dungeon). Not seen in a dungeon yet.

**How the app survives the next one** (2026-12-01): nothing in G is read at a fixed offset any more.
- `GameObjectContainers` (D4Memory/SceneRoute): the RActor, scene and ACD containers are looked up **by name** in G's first
  0x2000 bytes at every discovery (direct or behind a pointer); the pool header offsets are checked on the three
  containers (shift/mask pair and capacity = 2^shift) and searched in their first 0x400 bytes when they fail.
- `BuildOffsetsDiscovery`: G is first tried with the ACD container at its known offset in **every** image copy; only when
  no copy has it there, every data pointer is tried as G (`HoldsPools`), nearest the last known RVA first: 2.1 s for G
  in the image with a hint 0x30000 off, 48 s through a copy without G (the app then never searches that copy again).
- `GameObjectFields`: the plain fields of G keep their distance to a named container (world tier, world states and the
  player block to "ActorCommonData", the map object to "Scenes"), and are checked by shape (a world-state pool with
  blocks; a player block whose slot carries its index and the local hotbar), searched ±0x100 around that place when the
  check fails. The world tier and the map object only follow their container: the tier has no shape, and the map's zoom
  and center mean nothing until the map was opened, so a search could land on the 0xC78 neighbour again.
- A full search that found no G in a copy is not repeated for 10 minutes (a search in a loading screen can miss).
- The pool header check accepts a capacity of any whole number of chunks (2^shift each).
- `CurrencyReader`: the array is found in the slot by its entry shape (at least 80 entries), its length read from memory.
  The app takes the cinders' and hearts' eCurrencyType from the game files (`CurrencyTypeReader`).
- Addresses kept from an earlier session of the same build are dropped and searched again when they no longer open the
  RActor and ACD pools (found at a bad moment, such as a loading screen).
- Inside the structures (2026-12-01, second pass): the map view's center is found again at the player's position when the
  known place reads nothing (the map opens centered on the player; zoom 8 bytes before; `MapViewReader.Relocate`, tried at
  most every 10 s while the map is open); the activated waypoints by the longest run of waypoint LevelArea SNOs in the
  local slot when the known place holds none; the completed-quest set by the nearest pointer in the player block that
  leads to a buffer of the set's shape. Each keeps what it found for the run and falls back to the known place first.
- The game files' types: d4data published 3.3.0.74415's `definitions.json` the same day; between the build the app embedded
  (3.2.x) and it only `ItemDefinition` (8 bytes inserted at +468, after `eCurrencyType` at +68) and a renamed
  `WorldDefinition` field changed among the types the app reads. The app now embeds 3.3.0's, and when the embedded copy fails
  `SchemaCheck` it downloads d4data's latest and uses it only if it passes (`SchemaUpdater`).
- Live after all of this (2026-12-01, Yarkey in the Varshan lair `Boss_WT3_Varshan`, a dungeon world): Addresses, Position,
  Actors, Attributes, Menus and Rooms ok (4 rooms, radar walls, the boss room); the map list's zoom and cursor jump read the
  map view at G+0xC70 (`WAYPOINT zoom 126 -> 417`).
- Third pass (0.1.42, 2026-12-01), the single points left:
  - **Player record** (§3): when the strict matcher finds none, the player actors' positions in the RActor pool (which needs
    no player record) lead to it: a vec3 at one of them with the current world SNO, a player actor and a known scene within
    64 bytes gives the record and its new layout (`PlayerRecordLayout.Find`, anchored on the rare world SNO). Live: it finds
    the same record (RVA 0x342FF54) with the known layout (scene −16, world −12, actor −8).
  - **Containers without names:** names first; then the offsets the game's own code reads (`CodeSignatures`): the mapped
    view of the image holds much decrypted code (45 MB of 60 MB readable live); next to `lea reg,[rip+"RActor with ID %d
    was not found!"]` the function loads G (`mov reg,[rip+G]`) and then `mov reg,[reg+0xB70]`. Live: RActors G+0xB70 ×3
    (+ 0xC60 ×1), Scenes G+0xC10 ×1 and G+0xB70 ×1 from "<CScene: NOT FOUND>", "INVALID SCENE" and "Invalid Scene Info…"
    (the RActor offset is taken first, so scenes get 0xC10); no ACD (the code reaches it through TLS). ~2 s, only when a
    name is missing. Last, the pools are told apart by their slots (`GameObjectContainers.ByContent`), and G itself is
    found as the object holding ≥ 10 pool containers. Only readable, non-executable pages are read.
  - **Attribute table:** anchored on eight attribute names the app reads, not only `Gizmo_Has_Been_Operated`.
  - **Diagnostics in the log:** the first self-check failure of a run writes `Diagnostics:` lines (G's named and pool
    containers, each pool's table/stride/slots, every G reader) so a user's log alone shows what an update moved.
  - Not given an alternative: the conversation layouts (a looser search could take a wrong list for the playing one and
    mute the cues outside conversations), the pool's id field (+8, mask 0x7FFFF), the RActor gizmo state.
- Still at fixed offsets, unchecked: the RActor gizmo state (+0x148), the CScene record's own fields (checked by
  `CSceneRecordMatcher` on every read), the attribute map layout, the player block's slot stride (0xF520) and saved data
  (+0xE0), the world-tier menu pointer (+0x3F0), the conversation node and option layouts. A change there shows in `gcheck`
  (null) or in a self-check.

**Two copies of the image (live 2026-10-01, same build, a fresh game start).** `ModuleLocator.LocateAll` finds the exe's
header at two bases: the image (`0x7FF636390000`) and a `MEM_MAPPED` view at a heap-like address (`0x2CA0A630000`). The
view comes first in address order and its writable data holds a live-looking player record, but none of its ≈450,000 data
pointers leads to `ActorCommonData` and the screen scan located 0/89 screens there. In the image copy: G at the usual RVA
0x3670918 (79–115 ms), 89/89 screens, quest phases, the player record too. Which copy comes first depends on where the
view is mapped, so before the fix the app lost everything but the position on some game starts, silently. The app now
tries discovery in each copy (the player's first), and reads the player record, the screens, the conversations and the
quest phases from the copy that holds G. Unknown: whether the view's pages are the same memory under another protection
(the writable-region filter would then hide them) or a stale copy.

**The view can hold G too (live 2026-10-05, same build).** On another game start the view came first again and its data held
G at the image's RVA 0x3670918, so discovery stopped there: no attribute table (its names point into the running copy), 0/89
screens (their +0x58 points there too), `Self-check: Attributes FAILED` spoken as "maybe Diablo IV was updated". NPCs went
silent (no interact flag) while gizmo loops and the radar kept working; a tester reported it as a game update breaking the
app. So the view mirrors the image's live data at another base. `FindOffsets` now takes the first copy where the whole
discovery succeeds (G and the attribute table), a copy with G alone only when none does; the log line names the copies
passed over. Live after the fix: attributes ok, 89/89 screens, NPC taps back.

**Structure layout check** (`D4Memory/SceneRoute/LayoutDiscovery.cs`, 2026-10-01): the slot fields live in the layout
(`GameBuildOffsets.ActorFields`, `AcdOffsets.Fields`, `SceneRecordOffset`) instead of reader constants. At the first session
of a build (per image copy) the app reads the RActor and ACD pools and checks each field by an invariant, keeping the known
offset when it passes and searching the slot only when it fails:
- RActor position and actor SNO: the slot holding the player record's position (within 1 unit) and the player's SNO; a
  searched SNO offset must hold real actor SNOs in ≥ 80 % of slots; a searched position prefers a unit quaternion 0x10 before
  it and placement 0 at +0x4C (rotation, world, scene and placement follow the position at fixed distances).
- RActor ACD id ↔ ACD RActor id: the player's RActor must lead to an ACD that leads back; a search tries the 8 RActor
  offsets most often holding a live ACD id against every ACD offset (never the pools' own id at +0x08).
- ACD actor SNO and position: ≥ 80 % of the linked pairs agree with the RActor's.
- ACD attribute container: the player's ACD pointer whose container holds ≥ 5 attributes with a name in the game's table.
- Scene record start (`a`): checked when the scene route reads no room (every 10 s at most): the offset where
  `CSceneRecordMatcher` accepts a slot's record.
- Not checked: the RActor gizmo state (+0x148), G's container offsets, the pool header, the CScene record's own fields, the
  attribute map layout. The log line `Layout: … as known` or `… MOVED 0x… -> 0x…` reports each field. Unit tests rebuild
  slots with every field moved and find them.

**Self-check** (`Game/ReadHealth.cs`): the session reports each read: player record found, G found, a scene-route read
with ≥ 1 room, the player's own RActor (its SNO, with an ACD id, ≤ 5 units from the player record) among the actors, all
ACD attribute names found, the screens located. The first success per run logs `Self-check: <read> ok.`; a read that never
works in a world for its grace (position and menus 60 s, rooms and actors 20 s, addresses and attributes at once) logs
`Self-check: <read> FAILED after N s: <reason>` and is spoken once per run. Live 2026-10-01: all six ok in town, after a
restart while mounted (the player's RActor is still listed) and in a dungeon.

### Activated waypoints (live 2026-10-18, build 3.2.3.73883, Temis)

- **Offline catalog** (`D4Data.Readers.WaypointCatalog`, H): the Global `global_markers` (332242) holds GlobalWaypointData
  whose `arGlobalMarkerActors` with a `GlobalMarkerActorWaypointData` ptData are the game's 53 waypoints: `snoLevelArea`,
  `snoWorld`, `tWorldTransform.wp` (e.g. Skov_Temis 1893662 at (2581,−482) in Sanctuary_Eastern_Continent; also
  Mercenary_Hideout, S03_Hub_TWN, X1R_Khazra_Hub_KeyRoom). Names: StringList `LevelArea_<name>`, label `Name`, from
  `Base\StringList-Text-<locale>.dat` (deDE: Skov_Philios_OracleTown → „Visionsende“). `D4MemScan waypoints` prints them.
- **Player slots** (H): `[G + 0xA80]` (G = the game object, RVA 0x3651918) points at a block whose four player slots
  start at +0x1F8, stride 0xF520; u32 slot index at slot+0. Each slot holds a `PlayerSavedData` at slot+0xE0:
  u32 `uSecondsPlayed` at +0x70, `arWaypointsActivated` (64 × u32 LevelArea SNO, in activation order) at +0x78.
  The other slots are other players in the same game (Temis town: two players with 35 and 37 waypoints, no hotbar).
- **The local player's slot** is the one whose `tHotbarBtnAssignments` (+0x00) hold power SNOs; others read 0xFFFFFFFF
  there (live: slot 0, Warlock_Summon_Lunatic / BurningSkull / WraithStep / Demonic_Drain, player actor warlockF; its
  seconds played rose 18082 → 20305 across a character switch and back). No ACD attribute names a player index.
- The list ends at the first word that is no waypoint LevelArea: unused slots read 0xFFFFFFFF in the other players'
  copies, but the local slot held other data right after its 36th entry (0x34CF077B…). So read entries in order while
  each is a catalog LevelArea, at most 64.
- Found with `D4MemScan waypoints --scan --saved` (runs of waypoint LevelAreas, 20 s heap scan) and pointer scans back to G.
- **Waypoints not activated yet (2026-10-26, not live-tested):** `Game/WaypointBeacons` loops at this world's catalog
  waypoints within the beacon reach (60) whose LevelArea is missing from this list, re-read every 2 s while one is near.
  The catalog position is the global marker's; whether it matches the `Waypoint_Temp` actor is unchecked.

### World tier (live 2026-11-07, build 3.2.4.74043, user at the Skovos difficulty statue)

- **G + 0x990: u32 eWorldTier**, the difficulty the statue sets: 0 Normal, 1 Hard, 2 Expert, 3 Penitent, 4 Torment 1 … 15
  Torment 12 (the counting is the ConditionDefinitions': `WorldTier_IsWorldTier_Torment_1` = equal 4,
  `WorldTier_ItemSource_Torment_12orGreater` = at least 15). Read 5, 4 (first run) and 7, 5, 0, 3 as the user set Torment 2,
  Torment 1, Torment 4, Torment 2, Normal, Penitent; the only spot behind a module pointer (16 module words, all reaching the
  same heap address, the game object's at +0x990) that followed every change. `WorldTierReader`.
- **The statue's menu** is no screen of the registry (a `screens` watch saw nothing at the statue; map and inventory toggled as usual). `[[G + 0xC78] + 0x3F0]` (the map view's object) is a pointer set while it is open, 0 otherwise: three openings, 0 through the map, the inventory and the blacksmith (module RVA 0x30471A8 flips 0/1 with it). Found by a diff of the module image and G's pointees, two closed and two open snapshots (71 words kept). `WorldTierMenuReader`; D-pad left is swallowed there (it started the guide before).
- G + 0x994 held 7 throughout: the highest tier the character has unlocked (Torment 4, user). Not read.
- Dead ends: a value-diff over the heap (2026-11-06 and again 2026-11-07 with `snap` skipping regions over 256 MB) never kept
  the spot, because G's block lies in a larger region; the stale hits that stepped through some changes were copies (menu
  state). The player ACD has no tier attribute (`Difficulty_Tier_Offset_On_Player` is absent).
- **What shows a boss lair on the map:** each lair portal's `GlobalMarkerActorPortalData.snoPhasingVisibilityCondition`,
  `PlayerWorldTier_GameWorldTier_IsWorldTier_Torment_1orGreater` (game tier and player tier at least 4; Belial's `S08_…`,
  Urivar's and the Harbinger's `Campaign_X1_Complete_…`), Mephisto's `Campaign_X2_Complete_…_Torment_10orGreater` (13).
  `WorldTierCondition` reads the floor; `DungeonEntrance.MinWorldTier`. Other portals with a floor: the Throne of Hatred and
  the Butcher's S12 lair (4), seasonal capstones and `MJD_*`/`X1R_*` places (`EntranceKind.Other`, not listed).

### Completed quests (live 2026-11-13, build 3.2.3, Dry Steppes, Qara-Yisu freed)

- **`[[[G + 0xA80] + 0xA8] + 0]`**: a hash set of the character's completed quest SNOs. Buffer: u32 capacity at +0x10 (512), u32
  entry size 16 at +0x14, entries from +0x50, each a chain pointer (or 0) and the quest SNO at +8; the u32 at +12 is leftover
  memory (high halves of pointers, `FFFFFFFF`, changing between reads), no state. 335 entries on a character that had freed six
  strongholds (Malnok, Kor Dragan, Altar of Ruin, Omaths, Túr Dúlra, Qara-Yisu: their map icons are gone) and no other of the 21;
  Qara-Yisu absent before the user freed it, present after (one entry added in between). A second character's set (another
  buffer after the switch) held 296 quests, names like `S01_Quest_Completed_Player_Hidden`, and no stronghold. `CompletedQuestsReader`;
  the map menu leaves freed strongholds out.
- Not proven: whether an accepted, unfinished quest is already in it.
- Dead ends: the zone_progress hero state (`ZoneProgressHeroStateDataPerZone`) holds only `uRewardClaimedFlags`; a stronghold's
  own waypoint marks it freed for 10 of 21 only (the waypoint activates on freeing, user); heap clusters of chain SNOs held all 21.

### Currencies (live 2026-10-28, build 3.2.3.73883, Scosglen helltide)

- **The local player's currencies sit at slot + 0x7688** (H): 98 entries 16 bytes apart, one per `eCurrencyType` (as many
  as `GlobalData.arCurrencyCaps`), each an i64 amount followed by 8 other bytes (high dword 0x7FF7). No schema field names it.
  Live: gold at 0 (93,051,377 → 93,217,242 as gold was picked up), the cinders at 25 (36 → 0 as the helltide ended at
  15:55), the Baneful Hearts at 66 (1); also 3 = 144, 12 = 1055, 14 = 1132 → 1136, 21 = 508 → 509 (crafting materials).
  The entry before index 0 reads 0xFFFFFFFF. A slot whose player leaves is zeroed (slot 2 here).
- **Which type is which** comes from `ItemDefinition.eCurrencyType` (+68): `Helltide_Currency` (1201932, deDE „Glut“) 25,
  `Helltide_BossSummon_Currency` (1817849, „Unheilsherz“) 66, `CraftingMaterial_Herb_Common` „Kräuterbündel“ 4, … (666
  item definitions with a type). The Global `globals` (1360) caps both at 999,999.
- **Not here:** no ACD attribute of the player holds them (the name table has only `Currency_Cap_Bonus_Amount` and the
  like), they are no inventory items (`D4MemScan acd --all` lists gems and runes with `ItemStackQuantityLo`, no heart), and
  no `Currency {u32 type, i64 amount}` record in the heap followed the cinders. Found by diffing the player block and the
  words behind its pointers before and after the helltide ended (36 → 0), then reading the run of 98 entries.

### World map view (live 2026-10-18, Gea Kul, 1920×1080 windowed)

- **Open:** `screen_Map` opens and closes with the map (together with `screen_MainInGameMenu`); the pause menu opens only
  `screen_MainInGameMenu` (`D4MemScan screens --watch`).
- **View state** (H): `[G + 0xC78]` points at the map object; f32 zoom at +0x2F4, f32 center X, Y (world units) at +0x2FC.
  The object stays at one address while the map closes and reopens; opening re-centers on the player. Panning with the
  left stick moved the center (681.6,−410.3) → (574.9,−267.6); zoom (right stick, or R2/L2) steps 125.6 · 417.6 ·
  1001.6 · 1877.6 (larger = farther out). Found by finding f32 pairs at the player's position with the map open, keeping
  those that stayed still, then watching which followed a pan; zoom is the word that changed on R2/L2.
- **Projection** (H, three screenshots at zoom 418 / 1002 / 1878, waypoints Gea Kul, Zarbinzet, Kurast Bazaar placed
  within ~3 px): for a world point at d = (dX, dY) from the center, pixel = C + (k / zoom) · (−dX + dY, dX + dY) with
  k ≈ 732 at a 1080-px-high client (≈ ⅔ · height, ⅔ = the open world's `ZoneMapParams.flZoneArtScale`), and C = (920, 541):
  the map area's middle, left of the 80-px side bar. Same axes as the play camera (screen right = −X+Y).
- **Other window shapes** (H, live 2026-12-05, windowed, Cerrigar; the window resized live, the map kept open at one zoom step):
  the game draws only between 16:10 and 3:1 and bars the rest of the client, centered (1600×1100 → 1600×1000 with 50-px
  bars; 2400×700 → 2100×700). Within the drawn area, at one step, pixels per unit follow its height alone (1000 vs 1100 px
  high: ratio 1.1006), but the reported zoom changes with its shape: 920.8 at 16:10, 1001.6 at 16:9, 1192.1 at 2400×1100,
  1283.1 at 2560×1080, 1428.0 at 8:3, 1593.2 at 3:1 (same at 1280×720 and 1920×1080, so it is the shape, not the size).
  zoom ∝ √(a² + 0.6726), a = drawn width / height, fits all nine within 0.1 %. `MapProjection.Normalized` divides that out,
  so every zoom constant stays the 16:9 one, and `ToClient` places the map area in the drawn rectangle (side bar, tab bar
  and hints scale with its height). End to end with the app's waypoint list (Tirmair): the cursor landed within 2 px of the
  icon at 1600×1100, 2400×700 and 2544×1369; the old height-only formula was 87 px off at 1600×1100. Tester report
  2026-12-05: windowed put the cursor in wrong spots, fullscreen (16:9) was fine.
- **Mouse:** the game ignores `SetCursorPos`; `SendInput` moves its cursor (only while it is the foreground window) and
  switches the game's input hints to mouse and keyboard. No world position under the mouse was found in memory.
- **Keys (live 2026-12-08, keyboard preset):** `SendInput` arrows move, D interacts, Tab opens the map; a mouse click
  picks a dialogue option. `SetForegroundWindow` needs an Alt press first. After a `SetForegroundWindow` (or Escape on a
  popup) the game sometimes takes Escape but ignores every gameplay key until an Alt+Tab away and back.

## 7. Open questions

- The tile-hash units for tiles larger than 32×32, and whether RVAs stay stable across restarts.
- Validate the static CScene route (§1) live with a minimal probe.
- The revealed-list signature (§2) matched 0 entries in the second dungeon; re-check it.
- **Target lock state (player request 2026-12-14, not found yet).** The keyboard preset binds "Fijar objetivo" to Caps Lock
  (controller: R3); the player's options have "persistent target lock" on and "hold to lock" off. Tried live in a helltide
  (Torment I, two mercenaries along): `player --snapshot-pointers` series diffed with lock off / on / off, by the player's R3
  and by `SendInput` Caps Lock. Ruled out by `peek`: `[RVA 0x34267E0]+0x238` (= `[0x34267F8]+0x2E0` = `[0x342DA08]+0x48`,
  one field) holds an actor-sized id (0x6C78) that flickers to 0 several times a second with no press and no enemy near,
  likely the auto-aim target; `[0x3119F40]`, `[0x3119F80]`, `[0x3119FA0]` (first u32 0 ↔ 1-3) flicker every frame;
  `[0x342B1A0]+0xD0` sits in a free-index list. The mercenaries killed each pack within seconds, so every snapshot caught
  a different fight and combat noise buried the signal (3,028 and 697 candidates). Next try: no mercenaries or ancestors,
  one sturdy enemy, then `acd --watch` on that monster (a lock flag or outline on the target) and alternating
  off/on/off/on snapshots within that one fight.

## 8. What a heap scan costs (measured 2026-11-07, no game: a helper process, Ryzen 7 6800H)

- **Reading a page gives it RAM (H):** `ReadProcessMemory` on a committed page the target never touched makes Windows back it: a helper
  with 4 GB committed and untouched went from 0.02 to 4.02 GB of working set, and stays there. Live 2026-11-07, on an APU: the game held
  15.34 GB of private read-write memory, 10.14 GB of it in RAM, so a whole-heap scan pulled in up to 5.2 GB more. `RegionWindows.ReadResident`
  reads only pages in the working set (`QueryWorkingSetEx`, about 50 ms per 4 GB; 350 ms for the game's 11,800 regions).
- **Memory shared with the GPU was most of a scan's cost (H, live 2026-11-07):** 5.97 of the 15.34 GB carry `PAGE_WRITECOMBINE` (protect 0x404, 10,002
  regions, most of 1-64 MB). Reading them took 5.2 s of kernel CPU per GB at 0.18 GB/s, against 0.06-0.5 s per GB at 2-8 GB/s for the rest. Scans skip
  them (`ProcessReader.Regions`, also `PAGE_NOCACHE`): every screen and the marker list were found without them, the marker list in 429 ms, was 1579.
  The first look at the map, a whole-heap scan, took 1.5 s, was about 10 s, and found 64 bounties and 2 events. A discrete GPU was not measured.
- **That query needs `PROCESS_QUERY_INFORMATION` (H):** with `PROCESS_QUERY_LIMITED_INFORMATION` it fails with error 5. The handle asks for it,
  user-approved 2026-11-07, and falls back to the limited right if refused (`Memory: the game refused…` in the log; scans then read everything).
- **A page out of RAM is never read:** Windows can't tell a page never touched from one trimmed under memory pressure, so an object on a trimmed
  page is missed until the game touches it. The menu scan had a full pass on a miss: dropped, it took a miss from 0.5 to 1.4 s and put 3 GB
  back into a helper's RAM. A screen so missed shows in `MENU located N/M … missing`, and is looked for at the next world change.
- **Looking at each word was the cost, not copying (H):** the bounty scan over 6 GB in use took 24 s of user and 3.6 s of kernel CPU (4.4-5.9 s on 8
  threads, 1.3 GB/s, about the 1.5 GB/s of the live scans); testing 8 words at once (`Vector256`), 0.3 s and 1.3 s (0.5 s on 4 threads).
  Over 3 GB in use and 3 GB untouched: 4.8 s and 23 s of CPU before, 0.3 s and 0.9 s now, the helper staying at 3 GB (6 GB before).

## 9. What the app itself costs (measured 2026-11-07, portable build, no game)

| | 0.1.31 | Now |
|---|---|---|
| In RAM after start | 861 MB | 335 MB |
| CPU to start | 7 s | 5 s |
| Idle, of one core | 3.7 % | about 2 % |

- **Names (H):** the store kept an upper-case copy of all 1.4 million SNO names, and WiseOwl's `CoreToc` their strings and objects, about 300 MB
  for the few names the app asks for. `SnoToc` keeps CoreTOC.dat as bytes (42 MB) and reads a name when asked; `Diablo4Storage` is no longer opened,
  since it parses a `CoreToc` and holds it (`TvfsSnoArchive` reads the same files, tested). Every entry reads the same as WiseOwl's.
- **Texts (H):** `StringListCatalog` built all 680,000 strings of a language. `TextBundle` keeps the file and reads a table when asked.
- **What loading leaves behind (H):** about 150 MB stayed committed: an idle app allocates too little to start a collection, so one runs after start.
- **Compressed single file (H):** unpacks into private memory, 80 MB; off in the portable profile. The exe grows from 52 to 122 MB, its zip from 47 to 48.
- **Left:** WiseOwl's CASC index, 148 MB (`Dictionary<ulong, EncodingKey>`, `Dictionary<ulong, ArchiveLocation>`), which needs another CASC reader to go.
- **Idle CPU (H):** the pool's threads spun before sleeping on every short timer, about 240 wake-ups a second with nothing to do. Pool spinning is off
  (`UnfairSemaphoreSpinLimit`), the cue players' timers stand still with nothing to play (`PausingTimer`), the pads poll at 32 ms, and empty XInput slots
  are asked every 2 s (Microsoft's advice: the empty slot is XInputGetState's slow path). What is left is mostly a pad's own reports: a DualSense on USB
  wakes its thread at 250 Hz; reading several reports per wake-up would need testing on the pads themselves.
- **Per poll:** `PagedReads` reads the attribute and marker nodes a page at a time, once per poll for every actor; a pool's walk reads each chunk's
  pointer once. Live 2026-11-07 (Release build, open world, 259 map markers, 16 processors): `CPU: 0.2% of the machine`, actors 3.7 ms, player 0.3 ms;
  the game took about 17 %. A helltide not measured. The first minute after start costs more (1.0 %: JIT, the first searches).
- **RAM in play (live 2026-11-07):** 762 MB a minute after start, 558 MB two minutes later without any collection forced: the GC gives regions back
  slowly. The live heap is 307 MB, as idle. `dotnet-trace` reserves its buffer in the process (256 MB by default): `--buffersize 32`, or RAM reads high.
- **Conversation search:** until a build's addresses are found it reads every pointer in the module's data every 5 s, about 5 % of one core. It ends at the
  first conversation of a game update, and the addresses are kept next to the exe.
