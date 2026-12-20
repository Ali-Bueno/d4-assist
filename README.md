# Diablo 4 Assist

This is a companion for Diablo 4 that adds navigation cues for dungeons, quests, objects, characters and boss
fights. It runs next to the game, talks through your screen reader (NVDA or JAWS) and plays sounds that come from
wherever things are around you.

> [!WARNING]
> **Beware of unofficial forks that add gameplay automation.**
> Only download Diablo 4 Assist from this official repository (`Ali-Bueno/d4-assist`). Unofficial forks or modified builds that add **auto-walk, auto-pickup, auto-interact, auto-abilities, or farming loops** are **not** part of this project, are **strictly prohibited** by our [license](LICENSE), violate Blizzard's rules, and carry a **much higher risk of account bans**. Issues for automation forks are not supported and will be closed.

## About the ban risk

To know where things are, the program reads the game's memory. It only reads, it never writes anything to the game or
injects anything into it. Still, Blizzard could see it as against their rules, so there's a risk of getting your
account banned. I play with it on my own account, but you decide. Use it at your own risk.

## It doesn't play for you

And I mean it: it never moves your character. No autowalk, no "take me there", no aiming or fighting for you. That
would be against the rules and it would look like cheating, and honestly that's not the point. The idea is just to give
you the info a sighted player gets by looking at the screen and the minimap, and you play the game yourself.

Same thing with monsters and loot: they don't make any sound. The only exception is the monsters a dungeon's objective
asks you to kill, because the game marks those for everyone anyway.

## How to start

Grab the zip from [Releases](../../releases), unzip it anywhere, open `D4Assist.exe` and run the game. That's it. It says
"Diablo 4 Assist active" and stays in the system tray, next to the clock. To close it, go to its tray icon and choose
Exit.

It finds the game through Battle.net, Steam or the running game, and else looks for a "Diablo IV" folder on your
drives. If it still can't find it, it asks you to choose the Diablo IV folder (the one with `Diablo IV.exe` in it) and
remembers it. You can change that folder later in the settings, General tab, with the Browse button.

It checks for new versions when it starts. If there is one, it tells you and asks if you want to update; say yes and it
updates itself and restarts, keeping your settings. You can turn that off in the settings, General tab, or check by hand
from the tray icon, with Check for updates. If you leave it open, it checks again every few hours and asks once you're out
of the game: update now, remind me later, or skip that version.

It talks in the same language your game is in (13 languages). Only English and Spanish were written by me; the rest
are machine translations, so if something sounds weird in your language, let me know.

**On Linux (Steam with Proton)**, start `D4Assist.exe` with Proton in the game's prefix, with its `wine` folder (next to
`D4Assist.exe`) in `WINEDLLPATH`: that's how it reaches Linux's speech, through PRISM's Wine bridges, and Wine only reads
`WINEDLLPATH` when the program starts. Orca or Cthulhu has to be running (Speech Dispatcher and Spiel have bridges too,
but nobody has heard them yet). From the D4Assist folder, with the Proton your game uses:

```sh
export STEAM_COMPAT_DATA_PATH="$HOME/.local/share/Steam/steamapps/compatdata/2344520"
export STEAM_COMPAT_CLIENT_INSTALL_PATH="$HOME/.local/share/Steam"
WINEDLLPATH="$PWD/wine" "$HOME/.local/share/Steam/steamapps/common/Proton - Experimental/proton" run ./D4Assist.exe
```

Don't use `protontricks-launch`: it doesn't pass `WINEDLLPATH` on. Cthulhu's Wine Access (its NVDA stand-in) doesn't
work with it any more either: PRISM can't check NVDA under Wine. Under Wine it never uses Wine's own Windows voice, which
is silent under Proton. If it finds no voice, `d4assist-log.txt` says why, with the path to put in `WINEDLLPATH`. Not
tried on Linux by me yet.

## What it does

All the directions are the ones from your stick, on the screen: up, down, left, right and the diagonals. If it says an
exit is up-left, push the stick up-left and you're going there. If you'd rather hear north, east and so on, there's a
check box for that in the settings: north is up, so up-left is northwest. And the sounds come from where things are:
something on your right plays on your right, and it gets louder as you get closer.

**Rooms.** When you walk into a junction, a big room or a dead end, it tells you what it is and where the exits are,
like "Junction. Exits: up, right unexplored." The ones you haven't been through yet are marked as unexplored.

**Radar.** Short sounds in four directions (up, down, left, right) that tell you what's ahead if you keep walking that
way. Left and right come from their side; up and down come from the middle, and down sounds a bit lower. It only plays
when something changes.

- A bright tone is an exit. Two quick pips right after it mean the exit leads somewhere you haven't been yet.
- A dull knock is a wall, and two knocks a closed door.
- A soft breath is open floor: it rises for up, falls for down and stays flat for left and right.

One thing: corridors in this game go diagonal a lot, so a corridor right between two directions can sound like a wall
until you turn a bit toward it.

**Guide.** Press left on the D-pad (or Ctrl+Alt+Shift+G on the keyboard) and a ping starts leading you, following the
actual path, to the nearest place you haven't explored. It pings faster as you get closer and plays three notes when you
get there. Press it again to turn it off. When you turn it on, it tells you where it's taking you. It goes first to
where your quest wants you (even if you don't have the quest tracked), then to objectives you already heard and haven't
done, then to unexplored stuff, and when everything's explored, to a portal. It's on by default in the Undercity and the
Pit, and off in normal dungeons. It knows where your quest's objective is even when it's far away, if the game marks it on
the map (a door or a lever at the other end of the dungeon), and if that's somewhere you haven't explored yet, it explores
toward it. At an objective it plays three notes and goes quiet until you use it, so the object's own sound guides the last
steps; step away and it points you back. If you walk well away from it without using it (say it needs a key), it moves on.
A spot you only have to walk into (a story trigger) is different: once you've walked through it, it moves on as soon as you
step out, and it never sends you back to one you already passed. If the quest wants you to bring something there first (a
stone for a sealed gate), walk away and it explores; once you pick the thing up, it points you back. If it still keeps
leading somewhere you don't want to go,
hold left on the D-pad for a second (or press Ctrl+Alt+Shift+E): it says "Guía: exploración." and leads only to unexplored
places, ignoring objectives; hold it again for "Guía: objetivos.". Each new dungeon starts on objectives.
In the big seasonal dungeons with side dungeons inside, it also leads to the side dungeons' entrances you haven't used yet,
even before you've seen them.

**Sandstorm.** In the desert quest where Meshif leads you through the sandstorm, the guide ping leads you to
Meshif while he is near you, and to the next shelter when he is too far away. Each shelter is announced ("Shelter 1 of
3" and so on), the ping waits while you're sheltering, and after the third one it takes you to Meshif on the palace
steps.

**Sounds on things.** They repeat from where the thing is, louder as you get closer:

- The quest sound (Ctrl+Alt+Shift+6 plays it) is for what your quest or the dungeon wants from you: levers, things you
  have to carry and where they go, quest chests, stuff your quest asks you to use or break, the person your quest asks you
  to talk to, and the monsters the dungeon asks you to kill. Tracked or not: any quest you have in progress counts.
- Portals, including the Undercity's warp pads, have their own sound so you can find the way out.
- Waypoints you haven't activated yet play the game's own "waypoint discovered" sound when you get near, until you activate them.
- Doors, chests, bodies you can search, books and notes, spots to look at, healing wells and the War Plans' Horadric altars in Nightmare Dungeons have their own sounds too. Prisoners play
  the corpse sound, and go quiet once a freed prisoner walks along with you.
- Characters you can talk to get a little wooden tap, the two nearest at once (the settings let you pick 1 to 4).
  Companions who follow you in a quest stay quiet.
- Other players near you can play a soft, slow note, up to three at once and from about twice as far as the tap. It is
  off until you turn on "Other players" in the settings (Characters): it can't tell your party from other players yet,
  and it hasn't been tried with another player around.
- Bosses growl with a metallic ring, and unique monsters growl with chattering teeth, everywhere, quest or not: the
  nearest of each. A boss nothing can hurt for now goes quiet, so what you must kill meanwhile stands out.

Everything goes quiet once you've used it, except the spots to look at. In the settings each of these sounds has its own
switch and volume.

**Boss fights.** Safe spots you have to stand in, like Donan's or Vigo's barriers, play their own sound and go quiet once
you're inside. The Undercity braziers have their own sound too. There are also sounds for Mephisto's skill orbs,
Akarat's lights and the Horadric Guardian's vessels, but I haven't tested those yet. Against the Echo of Diablo, the gates
it summons its clones from play the quest sound from far away, and the boss goes quiet while nothing can hurt it: break the
gates and it can be hit again.

**Barriers and locked doors.** Some dungeons block a path with a wall until you kill someone, or with a door you can't
open yet (it needs a key, or it opens once some monsters die). While the wall is there, the radar hears it as a wall, and
the guide doesn't send you behind the wall or the locked door. If you stand at a closed door and walk away without it
opening, the guide also takes it as locked, until your quest moves on or you turn the guide off and on again. Once a wall
or a locked door opens, the guide takes you through it first, before going back to anything you left behind.

**Silence.** All the sounds stop during conversations, cutscenes, game menus and when you switch to another window.

**Warnings.** If a game update breaks something, it tells you what stopped working instead of just going silent.

## Where it works

In every kind of dungeon you get everything: normal ones, campaign, expansion, Nightmare, the Undercity and the Pit. In
fixed story areas like Tristram or the hells you get the radar and the sounds, but no room announcements. In the open
world just the nearby sounds, because the game's navigation assist already does a good job there. In both, left on the
D-pad leads you to the places your quest marks on the map, along a path the app finds (over jumps and slides too), and
around doors that are still shut. After the quest places it offers the entrances of dungeons and cellars within 150 meters:
handy when the game's navigation assist says you've arrived but the door is below a ledge or behind a rock.
Inside a stronghold whose quest is in progress, left on the D-pad leads like in a dungeon: to each place the quest's
step marks, with the arrival sound at each, and it explores by itself when the step marks nothing left. On the way, the
path goes round crates and stands, and a spot you stay stuck at (stick pushed, hardly moving) counts as blocked: the app
says so and finds another way, and remembers that spot for 60 days.

## Settings and shortcuts

Ctrl+Alt+Shift+C opens the settings from anywhere (also from the tray icon). Ctrl+Alt+Shift+Q exits the app at once. You can turn off any sound, change its
volume, and change how fast the repeating ones repeat, by group or one by one. The master volume starts at 50%. The
General tab has the Diablo IV folder and a Browse button to choose another one. "Smoother sound" there, on by default,
keeps more sound ready so it doesn't crackle or drop out when the computer is busy; every sound then starts 40 milliseconds
later, and you can turn it off if you'd rather have them sooner.

Ctrl+Alt+Shift plus a number from 1 to 8 plays each sound with its name, so you can learn them: exit, open floor, wall,
door, unexplored exit, quest sound, guide ping and arrival. For every other sound, Ctrl+Alt+Shift+9 steps forward through
all of them and Ctrl+Alt+Shift+0 steps back: each press says the sound's group and name, then plays it.

Ctrl+Alt+Shift+X says your level and how much experience is left to the next one; at the level cap, your paragon level
and what is left to the next.

Ctrl+Alt+Shift+W says where you are: the area and its region, which part of the map you're in (up-left, center and so on,
or northwest with compass directions), and the nearest waypoint with its distance and direction, and whether you still
have to activate it. For example: "Kyovashad, Fractured Peaks. Part of the map: up. Nearest waypoint: Kyovashad, 40 meters,
down-left."

Left on the D-pad turns the guide on and off in dungeons (Xbox controllers, PlayStation's DualSense or DualShock 4, and other gamepads);
it acts when you let go of the button, and holding it for a second switches between objectives and exploring instead.
Outside dungeons it leads to the nearest place your quest marks on the map and says the quest and how far; press it again
for the next place, and after the last one it turns off. In the
desert sandstorm quest it mutes and unmutes the ping that leads you from shelter to shelter. While a game menu is open the
D-pad does nothing, because there it belongs to the game. On the keyboard, Ctrl+Alt+Shift+G does the same as left on the
D-pad, also in menus. While Diablo IV isn't the window in front (you play something else), the D-pad and the keys of the
program do nothing and are left to the other programs; only Ctrl+Alt+Shift+C (settings) and Ctrl+Alt+Shift+Q (exit) work.

**Map menu.** With the world map open, Shift+F1 opens the map menu: Waypoints, Quests, Waypoints not activated, Dungeons,
Cellars and Strongholds (those not yet freed), and Boss lairs on a Torment tier. Up and down choose, Enter opens a list, Escape goes back to the menu and closes it from there. Every list is nearest first; Enter puts the mouse
cursor on the entry and zooms the map out if needed. An entry too far for the map puts the cursor on the activated waypoint
nearest to it: travel there and choose the entry again. A dungeon, cellar or stronghold chosen with Enter is also where D-pad left
leads first, from up to 1500 meters away, until you reach it.

**Quest list.** In the map menu, Quests lists the quests of your journal, nearest first, each with the distance and
direction to its nearest place: so you know which quest is the shorter way before you set out. Enter puts the cursor on
the quest's place, and D-pad left then leads there first. In the open world the list comes from the pins the map itself
keeps for the journal's quests, however far away they are; reading them takes a few seconds, and the program says so
("Quests: reading, a few seconds") while it reads. A quest you have just
handed in may stay in the list for a while. Inside a dungeon or a town of its own the list holds the quests the map marks
near you, and the ones the program saw a step of earlier.

**Waypoints not activated.** In the map menu, this lists the waypoints of this world you haven't activated yet, nearest
first, with their region. Enter works as in the other lists: if the waypoint is too far for the map, the cursor goes to
the activated waypoint nearest to it, and once you're within 1500 meters D-pad left leads you to it. Waypoints of an
expansion you don't own are listed too.

**Waypoint list.** In the map menu, Waypoints lists the waypoints you have activated in this world, nearest first.
Up and down read them (name, distance and direction), Enter puts the mouse cursor on the chosen waypoint and closes the
list, and Escape closes it. Shift+F1 belongs to the program only while the map is open, and the arrows, Enter and Escape
only while the list is. If the waypoint lies outside the map view, zoom out and choose it again. The program only moves
the cursor; it never clicks.

## Known issues

If you open the program in the middle of a dungeon, the first room it announces is called the entrance even if it isn't.
I've tried to give a sound to everything that needs one, but some things might still be missing it. If you find one, let
me know.

On a ROG Xbox Ally in the Xbox full screen experience, the handheld's own buttons don't reach the program, so left on its
D-pad does nothing (an external controller works, and so does the handheld in desktop mode). Map one of its back buttons
to Ctrl+Alt+Shift+G instead, and another to Ctrl+Alt+Shift+E if you want to switch the guide's mode.

## If something's not working

The program saves a log next to it, `d4assist-log.txt` (and the one before as `d4assist-log.old.txt`). Close the
program, open an [issue](../../issues), tell me where you were in the game and attach both files.

Speech goes through [PRISM](https://github.com/ethindp/prism) and the game data definitions come from
[d4data](https://github.com/blizzhackers/d4data). The source code is in this repository under the [Diablo 4 Assist Source-Available Fair-Play License](LICENSE) (free to download and contribute read-only accessibility improvements; gameplay automation forks are strictly prohibited):
[DEVELOPMENT.md](DEVELOPMENT.md) explains how it's built and organised.

## ❤️ Support this project

I'm a blind developer from Brazil. I build these accessibility mods so that blind players can enjoy games that were never designed for us. Every mod takes many hours of reverse engineering, testing, and fixing things after each game update.

If this mod is useful to you, you can support my work with a one-time tip on Ko-fi. There's no subscription and no obligation; any amount helps me keep the mods updated and make new ones.

**[Support me on Ko-fi](https://ko-fi.com/alibueno)**

- **Español:** si este mod te resulta útil, puedes apoyarme con una donación única en [Ko-fi](https://ko-fi.com/alibueno), sin suscripción.
- **Português:** se este mod é útil para você, pode me apoiar com uma doação única no [Ko-fi](https://ko-fi.com/alibueno), sem assinatura.
