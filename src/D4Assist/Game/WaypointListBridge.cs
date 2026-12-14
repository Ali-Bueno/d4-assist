using D4Assist.Input;
using D4Assist.Navigation;
using D4Assist.Speech;
using D4Assist.Strings;
using D4Data.Readers;
using D4Memory.Ui;

namespace D4Assist.Game;

/// <summary>
/// The map menu on the world map (user request 2026-11-06): Shift+F1 opens it with the waypoints first, then the other lists it
/// is given (dungeons, cellars; each only while it is offered); Enter opens a list, Escape in a list goes back to the menu and in
/// the menu closes it. Two more lists came with a player request of 2026-12-13: the quests in progress the map marks, each with the
/// distance to its nearest place (which quest is the shorter way), and the waypoints not activated yet. Without other lists Shift+F1 opens the waypoint list at once. Every list is nearest first; Enter zooms
/// the map out when that brings the entry into view, and an entry too far even zoomed out all the way puts the cursor on the
/// activated waypoint nearest to it that the cursor reaches (zooming out for it), to travel there and choose the entry again.
/// The waypoint list on the world map: Shift+F1 (only while the map shows and the game has the focus) lists the activated
/// waypoints of this world, nearest first; up and down read them, Enter puts the mouse cursor on the chosen one and closes
/// the list, Escape closes it. Everything it says also goes to the braille display (ISpeechSink.Output, user request
/// 2026-10-25). Only waypoints the player's saved data lists as activated are ever offered; when that list is unreadable the
/// list says so instead of guessing.
/// Shift+F2 opens the events menu (user request 2026-11-01): the helltide, the whispers and the events (legions and world bosses). Escape goes back
/// a level; in the menu it closes. The whispers and the events list nearest first with the grim favors each pays and, while readable, the minutes it has left; Enter zooms the map out when
/// that brings the whisper into view and puts the cursor on it (research/map-points.md §4b).
/// The helltide entry lists the helltides the server has active (the session's world states, ActiveHelltides; user request 2026-10-27),
/// each with the minutes it has left (user request 2026-10-27); Enter opens the same list as Shift+F1 over that helltide's objects the map marks
/// (user request 2026-10-25): tortured gifts, the accursed ritual, altars, spires, the doomsayer. The map marks them only while
/// the player is in the helltide's area outside a town (live 2026-10-25, Hawezar), so without them the list asks to go there.
/// The helltide's bounties the map marks from anywhere list at once: the Blood Maiden ("Tötet die Blutjungfrau", user request
/// 2026-10-27) and the others up in the rotation (cultists, rituals, tortured gifts…, user request 2026-10-29).
/// Enter on an object zooms the map in with the wheel until the cursor can point at it (user request 2026-10-27), and on while
/// any target lies under the player's own icon (tester 2026-11-01). Without
/// readable world states the helltide entry opens the objects at once.
/// </summary>
/// <param name="waypoints">Every waypoint of the game (WaypointCatalog.All).</param>
/// <param name="nameOf">A waypoint's name in the current language.</param>
/// <param name="regionOf">The region a waypoint lies in, in the current language (WaypointCatalog.Zone), spoken after its name
/// (user request 2026-10-25: "Nevesk, Zersplitterte Gipfel"); null for none.</param>
/// <param name="readActivated">The activated waypoints' LevelArea SNOs (the session's ReadActivatedWaypoints); null when unreadable.</param>
/// <param name="readMapView">The map's center and zoom; null when unreadable.</param>
/// <param name="currentWorld">The world the player is in (GameSession.CurrentWorldSno): asked on each Shift+F1, since the app can
/// start in a world entered before this bridge listened (live 2026-10-18: "0 in world -1").</param>
/// <param name="helltidePlace">A map marker as a helltide object of the list (name, level area, the helltide's area), null for any
/// other marker; null for no helltide list.</param>
/// <param name="readHelltides">The helltides the server has active (ActiveHelltides.From); null when the world states are unreadable.</param>
/// <param name="regionName">A helltide region's name in the current language ("Hawezar"), as the objects' areas end in it.</param>
/// <param name="now">The local time, for the minutes to a helltide's change.</param>
/// <param name="wait">Waits the given milliseconds (for the map's zoom to settle).</param>
/// <param name="helltideEndsEarly">A base-game helltide ends five minutes before the hour (game builds before 3.3.0).</param>
/// <param name="bountiesOf">The helltide's bounties up in a region, by name and spot ("Tötet die Blutjungfrau", HelltideBountyCatalog):
/// the map marks them from anywhere, so they list before the area is entered.</param>
/// <param name="goblinPlace">A map marker as a treasure goblin the map shows the player now (GoblinWatch: name, level area, area),
/// null for any other marker; null for no goblin list (Shift+F3, user request 2026-10-29).</param>
/// <param name="readWhispers">The whispers up now; null when the world states are unreadable. Null for no whispers' entry in the events menu.</param>
/// <param name="eventsReading">True while the map's first read since it opened still runs (MapBountyWatch.Reading): no event listed yet is no answer.</param>
/// <param name="placeChosen">Told the entry Enter chose in a map menu list other than the waypoints, or a helltide object or whisper,
/// whether or not the cursor can reach it: D-pad left then leads there (QuestPathBridge.Choose, user request 2026-11-06, issue #5).</param>
/// <param name="background">Runs a slow list's read (MapPlaceList.Slow) off the keys' thread; null for the thread pool.</param>
public sealed class WaypointListBridge(
    IReadOnlyList<Waypoint> waypoints, Func<Waypoint, string> nameOf, Func<IReadOnlySet<int>, IReadOnlyList<int>?> readActivated,
    Func<MapView?> readMapView, Func<int> currentWorld, ISpeechSink speech, LanguageSetting language, DirectionStyle directionStyle, IMapListKeys keys,
    IGameMouse mouse, Func<bool> isGameForeground, Action<string>? log = null, Func<Waypoint, string?>? regionOf = null,
    Func<MarkedActor, HelltidePlace?>? helltidePlace = null, Func<IReadOnlyList<HelltideRegion>?>? readHelltides = null,
    Func<HelltideRegion, string>? regionName = null, Func<DateTime>? now = null, Action<int>? wait = null, bool helltideEndsEarly = false,
    Func<HelltideRegion, IReadOnlyList<(string Name, double X, double Y)>>? bountiesOf = null,
    Func<MarkedActor, HelltidePlace?>? goblinPlace = null, Func<IReadOnlyList<WhisperEvent>?>? readWhispers = null, Func<bool>? eventsReading = null,
    IReadOnlyList<MapPlaceList>? placeLists = null, Action<MapPlaceChoice>? placeChosen = null, Action<Action>? background = null)
{
    private readonly object _gate = new();
    private readonly WaypointList _list = new();
    private readonly IReadOnlySet<int> _levelAreas = waypoints.Select(w => w.LevelAreaSno).ToHashSet();
    private PlayerState? _player;
    private IReadOnlyList<MarkedActor> _markers = [];
    private bool _mapOpen, _openKey;
    private Mode _mode;
    private IReadOnlyList<HelltideRegion> _regions = [];
    private IReadOnlySet<HelltideRegion> _markedOnly = new HashSet<HelltideRegion>();
    private int _regionIndex, _menuIndex, _mapMenuIndex;
    // The open list came from the map menu: Escape goes back to it.
    private bool _inMapMenu;
    private IReadOnlyDictionary<(string Name, double X, double Y), WhisperEvent> _whispers = new Dictionary<(string, double, double), WhisperEvent>();
    // A slow list read off the keys' thread (MapPlaceList.Slow): the list under way, and the key press its places answer. Every key
    // press and every close counts in _presses, so a read that ends after another key, the map closing or a world change is
    // dropped unheard. Its read holds no lock: the quest pins' heap scan took 4-6 s, and under _gate it held the player, menu and
    // world updates of the session's poll threads (review of PR #17, 2026-12-14).
    private MapListKind? _reading;
    private int _presses, _readAnswers;

    // What the open list holds: waypoints (Shift+F1); the events menu and from it the active helltides, one helltide's objects or
    // the whispers (Shift+F2); the treasure goblins the map shows (Shift+F3).
    private enum Mode { Waypoints, EventsMenu, Regions, Objects, Whispers, Goblins, MapMenu, Places }

    // Zoomed farther out than this the map shows the helltide's objects as no icon the cursor can point at (live 2026-10-25:
    // gifts said at zoom 1100, not at 1934 or 3046; the steps between are 1100 and 1934). Since 3.3.0.74415 the steps are 126, 417,
    // 1001, 1877, 3046, and at 1001 the map drew the helltide as dots only (screenshot 2026-12-04), at 417 every chest's icon.
    private const float HelltideMaxZoom = 700f;

    // The treasure goblins' icons: as the helltide's before 3.3.0 (not measured again).
    private const float GoblinMaxZoom = 1500f;

    // How far out the game still names a whisper under the cursor is not measured yet: no limit until the live test says otherwise.
    private const float WhisperMaxZoom = MapProjection.MaxZoom;

    // The wheel zooms the map a step per notch (3046 → 1934 → 1100 …), easing over several frames: on a handheld it still read
    // 1967 on its way to 1934 300 ms after a notch (tester 2026-11-01). Each notch waits until two reads in a row agree.
    private const int MaxZoomSteps = 4, ZoomPollMs = 50, ZoomSettleMs = 1000;
    private const float SettledWithin = 1f;

    // The cursor's target stays this far (pixels at 1080 px) from the player's own icon: a tortured gift 30 units off lay 13 px
    // from it (zoom 1134, 720p) and the game's cursor went back to the player (tester 2026-11-01). The closest zoom step is
    // 125.6 (research/client-memory.md, world map view); a target nearer than that step can part is pointed at as it is.
    private const double PlayerIconClearance = 48;
    private const float ClosestZoom = 125.6f;

    /// <summary>Hooks the keys; call once.</summary>
    public void Start()
    {
        keys.OpenPressed += Guarded(Open);
        if (helltidePlace is not null) keys.OpenEventsPressed += Guarded(OpenEvents);
        if (goblinPlace is not null) keys.OpenGoblinsPressed += Guarded(OpenGoblins);
        keys.UpPressed += Guarded(() => Move(_list.Previous, -1));
        keys.DownPressed += Guarded(() => Move(_list.Next, 1));
        keys.EnterPressed += Guarded(Choose);
        keys.EscapePressed += Guarded(Back);
        keys.OpenKeyTaken += (key, instead, taken) =>
            speech.Output(string.Format(taken ? EventText.KeyTakenFormat : EventText.KeysTakenFormat, key, instead), interrupt: false);
    }

    // A key reads the game and its data: one that fails after a game update says so and leaves the list as it was.
    private Action Guarded(Action key) => () =>
    {
        Interlocked.Increment(ref _presses);
        try { key(); }
        catch (Exception e)
        {
            log?.Invoke($"WAYPOINTS key failed: {e}");
            speech.Output(EventText.Unreadable, interrupt: true);
        }
    };

    /// <summary>Closes the list and forgets the player's spot: both belong to the world left.</summary>
    public void OnWorldChanged()
    {
        lock (_gate)
        {
            _player = null;
            CloseLocked(spoken: false);
        }
    }

    public void OnPlayerMoved(PlayerState player)
    {
        lock (_gate) _player = player;
    }

    /// <summary>Every actor the game's map marks (GameSession.MapMarkersRead): the helltide list's source.</summary>
    public void OnMapMarkers(IReadOnlyList<MarkedActor> markers)
    {
        lock (_gate) _markers = markers;
    }

    /// <summary>Gives Shift+F1 to this app while the map shows and the game has the focus; the map closing, or the game leaving the
    /// front, closes the list and so frees its keys.</summary>
    public void OnMenus(IReadOnlyList<string> open)
    {
        lock (_gate)
        {
            _mapOpen = open.Contains(MenuScreens.Map);
            bool openKey = _mapOpen && isGameForeground();
            if (openKey != _openKey)
            {
                _openKey = openKey;
                keys.SetOpenKey(openKey);
            }
            if (!openKey) CloseLocked(spoken: false);
        }
    }

    private WaypointStrings Text => WaypointStrings.For(language.Current);

    private void Open()
    {
        lock (_gate)
        {
            if (!_mapOpen) return;
            if (placeLists is not { Count: > 0 })
            {
                OpenWaypointsLocked();
                return;
            }
            CloseLocked(spoken: false);
            ShowMapMenu();
        }
    }

    private MapMenuStrings MapText => MapMenuStrings.For(language.Current);

    // The waypoints first, then each list offered now.
    private List<MapListKind> MapMenuEntries() =>
        [MapListKind.Waypoints, .. (placeLists ?? []).Where(l => l.Shown?.Invoke() != false).Select(l => l.Kind)];

    private void ShowMapMenu()
    {
        _list.Close();
        (_regions, _mode, _inMapMenu) = ([], Mode.MapMenu, false);
        keys.SetListKeys(true);
        speech.Output($"{MapText.MenuOpened} {MapMenuEntryText()}", interrupt: true);
    }

    private string MapMenuEntryText()
    {
        var entries = MapMenuEntries();
        _mapMenuIndex = Math.Clamp(_mapMenuIndex, 0, entries.Count - 1);
        return $"{MapText.Name(entries[_mapMenuIndex])}, {string.Format(HelltideStrings.For(language.Current).PositionFormat, _mapMenuIndex + 1, entries.Count)}";
    }

    // A list with nothing to show says so and the menu stays.
    private void ChooseMapMenu()
    {
        var entries = MapMenuEntries();
        var kind = entries[Math.Clamp(_mapMenuIndex, 0, entries.Count - 1)];
        if (kind == MapListKind.Waypoints)
        {
            OpenWaypointsLocked();
            if (_list.IsOpen) _inMapMenu = true;
            else (_mode, _inMapMenu) = (Mode.MapMenu, false);
            keys.SetListKeys(true);
            return;
        }
        var list = placeLists!.First(l => l.Kind == kind);
        int world = currentWorld();
        if (list.Slow)
        {
            _readAnswers = Volatile.Read(ref _presses);
            speech.Output(string.Format(MapText.ReadingFormat, MapText.Name(kind)), interrupt: true);
            if (_reading == kind) return; // the read under way answers this press
            _reading = kind;
            (background ?? (work => Task.Run(work)))(() => ReadSlow(list, world));
            return;
        }
        OpenPlacesLocked(list, list.Places(), world);
    }

    // A slow list's places, read outside the lock; heard only if no key was pressed and nothing closed meanwhile.
    private void ReadSlow(MapPlaceList list, int world)
    {
        IReadOnlyList<MapPlace>? places = null;
        try { places = list.Places(); }
        catch (Exception e) { log?.Invoke($"WAYPOINTS {list.Kind} read failed: {e}"); }
        lock (_gate)
        {
            if (_reading == list.Kind) _reading = null;
            if (Volatile.Read(ref _presses) != _readAnswers || _mode != Mode.MapMenu || !_mapOpen)
            {
                log?.Invoke($"MAPLIST {list.Kind}: read dropped, a key or the map moved on meanwhile");
                return;
            }
            if (places is null)
            {
                speech.Output(EventText.Unreadable, interrupt: true);
                return;
            }
            OpenPlacesLocked(list, places, world);
        }
    }

    private void OpenPlacesLocked(MapPlaceList list, IReadOnlyList<MapPlace> read, int world)
    {
        var kind = list.Kind;
        var places = read.Where(p => p.WorldSno == world).ToList();
        log?.Invoke($"MAPLIST {kind}: {places.Count} in world {world}");
        string name = MapText.Name(kind);
        if (places.Count == 0)
        {
            speech.Output(string.Format(MapText.EmptyFormat, name), interrupt: true);
            return;
        }
        var (fromX, fromY) = _player is { } p ? (p.X, p.Y) : readMapView() is { } view ? (view.CenterX, view.CenterY) : (0f, 0f);
        var byDistance = WaypointList.Build(places.Select(pl => (pl.Name, pl.Region, pl.X, pl.Y)), fromX, fromY);
        // Nearest first already: the first of each name is its nearest.
        _list.Open(list.NearestPerName ? [.. byDistance.DistinctBy(e => e.Name)] : byDistance);
        (_mode, _inMapMenu) = (Mode.Places, true);
        speech.Output($"{string.Format(MapText.ListOpenedFormat, name, _list.Count)} {EntryText()}", interrupt: true);
    }

    private void OpenWaypointsLocked()
    {
        if (readActivated(_levelAreas) is not { } activated)
        {
            log?.Invoke("WAYPOINTS activated list unreadable");
            CloseLocked(spoken: false);
            speech.Output(Text.Unreadable, interrupt: true);
            return;
        }
        int world = currentWorld();
        var here = waypoints.Where(w => w.WorldSno == world && activated.Contains(w.LevelAreaSno)).DistinctBy(w => w.LevelAreaSno);
        var (fromX, fromY) = _player is { } p ? (p.X, p.Y) : readMapView() is { } view ? (view.CenterX, view.CenterY) : (0f, 0f);
        _list.Open(WaypointList.Build(here.Select(w => (nameOf(w), regionOf?.Invoke(w), (double)w.Position.X, (double)w.Position.Y)), fromX, fromY));
        _mode = Mode.Waypoints;
        log?.Invoke($"WAYPOINTS {activated.Count} activated, {_list.Count} in world {world}");
        keys.SetListKeys(_list.IsOpen);
        speech.Output(_list.IsOpen ? $"{string.Format(Text.OpenedFormat, _list.Count)} {EntryText()}" : Text.Empty, interrupt: true);
    }

    // The activated waypoints of the player's world, as entries measured from a spot: the stopovers toward an entry too far.
    private IReadOnlyList<WaypointEntry> ActivatedHere(double fromX, double fromY)
    {
        if (readActivated(_levelAreas) is not { } activated) return [];
        int world = currentWorld();
        return WaypointList.Build(waypoints.Where(w => w.WorldSno == world && activated.Contains(w.LevelAreaSno)).DistinctBy(w => w.LevelAreaSno)
            .Select(w => (nameOf(w), regionOf?.Invoke(w), (double)w.Position.X, (double)w.Position.Y)), fromX, fromY);
    }

    private void OpenEvents()
    {
        lock (_gate)
        {
            if (!_mapOpen) return;
            CloseLocked(spoken: false);
            ShowMenu();
        }
    }

    private void ShowMenu()
    {
        _list.Close();
        (_regions, _mode) = ([], Mode.EventsMenu);
        _menuIndex = Math.Clamp(_menuIndex, 0, MenuCount - 1);
        keys.SetListKeys(true);
        speech.Output($"{EventText.MenuOpened} {MenuText()}", interrupt: true);
    }

    private EventStrings EventText => EventStrings.For(language.Current);

    // Without a source of whispers the menu holds the helltide alone.
    private int MenuCount => readWhispers is null ? 1 : 3;

    private string MenuText() =>
        $"{_menuIndex switch { 0 => EventText.Helltide, 1 => EventText.Whispers, _ => EventText.Events }}, {string.Format(HelltideStrings.For(language.Current).PositionFormat, _menuIndex + 1, MenuCount)}";

    // A menu entry with nothing to show says so and the menu stays.
    private void ChooseMenu()
    {
        if (_menuIndex == 0) OpenHelltide();
        else OpenWhispers(events: _menuIndex == 2);
    }

    private void OpenHelltide()
    {
        var text = HelltideStrings.For(language.Current);
        if (readHelltides?.Invoke() is not { } active)
        {
            log?.Invoke("HELLTIDE world states unreadable: the objects the map marks");
            if (!OpenObjectsLocked(null)) speech.Output(text.NoneOnMap, interrupt: true);
            return;
        }
        var marked = MarkedRegions().Except(active).ToHashSet();
        log?.Invoke($"HELLTIDE active: {(active.Count == 0 ? "none" : string.Join(", ", active))}; only on the map: {(marked.Count == 0 ? "none" : string.Join(", ", marked))}");
        if (active.Count + marked.Count == 0)
        {
            speech.Output(string.Format(text.NoneActiveFormat, ActiveHelltides.MinutesToNextBase(Now())), interrupt: true);
            return;
        }
        (_regions, _markedOnly, _regionIndex, _mode) = ([.. marked, .. active], marked, 0, Mode.Regions);
        speech.Output($"{text.RegionsOpened} {RegionText()}", interrupt: true);
    }

    // The regions the map marks helltide objects in: proof of a helltide the world states may not name (research/map-points.md §4c).
    private List<HelltideRegion> MarkedRegions()
    {
        var areas = _markers.Select(m => helltidePlace?.Invoke(m)?.Area).OfType<string>().Distinct().ToList();
        return [.. Enum.GetValues<HelltideRegion>().Where(r => regionName?.Invoke(r) is { } name && areas.Any(a => a.EndsWith(name, StringComparison.Ordinal)))];
    }

    private void OpenWhispers(bool events)
    {
        var text = EventText;
        if (readWhispers!() is not { } whispers)
        {
            log?.Invoke("WHISPERS world states unreadable");
            speech.Output(text.Unreadable, interrupt: true);
            return;
        }
        log?.Invoke($"WHISPERS {whispers.Count} up");
        whispers = [.. whispers.Where(w => w.IsEvent == events)];
        if (whispers.Count == 0)
        {
            speech.Output(!events ? text.NoWhispers : eventsReading?.Invoke() == true ? text.EventsReading : text.NoEvents, interrupt: true);
            return;
        }
        // Their spots lie in the open world: from inside a dungeon the player's own spot says nothing, so the map's center counts.
        int world = currentWorld();
        var (fromX, fromY) = _player is { } p && whispers.Any(w => w.WorldSno == world) ? (p.X, p.Y)
            : readMapView() is { } view ? (view.CenterX, view.CenterY) : (0f, 0f);
        _whispers = whispers.DistinctBy(w => (w.Name, w.X, w.Y)).ToDictionary(w => (w.Name, w.X, w.Y));
        _list.Open(WaypointList.Build(whispers.Select(w => (w.Name, (string?)WhisperDetails(w, text), w.X, w.Y)), fromX, fromY));
        _mode = Mode.Whispers;
        speech.Output($"{string.Format(events ? text.EventsOpenedFormat : text.WhispersOpenedFormat, _list.Count)} {EntryText()}", interrupt: true);
    }

    // Said after a whisper's name, where a waypoint says its region.
    private static string WhisperDetails(WhisperEvent whisper, EventStrings text)
    {
        var parts = new List<string>();
        if (whisper.Region is { } region) parts.Add(region);
        parts.Add(whisper.Favors == 1 ? text.OneFavor : string.Format(text.FavorsFormat, whisper.Favors));
        if (whisper.MinutesToStart?.Invoke() is { } start) parts.Add(start == 1 ? text.StartsInOneMinute : string.Format(text.StartsInFormat, start));
        if (whisper.MinutesLeft?.Invoke() is { } minutes) parts.Add(minutes == 1 ? text.OneMinuteLeft : string.Format(text.MinutesLeftFormat, minutes));
        return string.Join(", ", parts);
    }

    // Escape: back a level; in the menu, or in a list no menu opened, it closes.
    private void Back()
    {
        lock (_gate)
        {
            switch (_mode)
            {
                case Mode.Objects when _regions.Count > 0:
                    _list.Close();
                    _mode = Mode.Regions;
                    speech.Output($"{HelltideStrings.For(language.Current).RegionsOpened} {RegionText()}", interrupt: true);
                    break;
                case Mode.Objects or Mode.Regions or Mode.Whispers:
                    ShowMenu();
                    break;
                case Mode.Waypoints or Mode.Places when _inMapMenu:
                    ShowMapMenu();
                    break;
                default:
                    CloseLocked(spoken: true);
                    break;
            }
        }
    }

    // The treasure goblins the map shows, nearest first, each with the level area it runs in.
    private void OpenGoblins()
    {
        lock (_gate)
        {
            if (!_mapOpen || goblinPlace is null) return;
            CloseLocked(spoken: false);
            var text = GoblinStrings.For(language.Current);
            var goblins = Goblins();
            log?.Invoke($"GOBLINS {goblins.Count} shown among {_markers.Count} map markers");
            if (goblins.Count == 0)
            {
                speech.Output(text.NoneOnMap, interrupt: true);
                return;
            }
            var (fromX, fromY) = _player is { } p ? (p.X, p.Y) : readMapView() is { } view ? (view.CenterX, view.CenterY) : (0f, 0f);
            _list.Open(WaypointList.Build(goblins.Select(g => (g.Place.Name, g.Place.Region ?? g.Place.Area, (double)g.Marker.X, (double)g.Marker.Y)),
                fromX, fromY));
            _mode = Mode.Goblins;
            keys.SetListKeys(true);
            speech.Output($"{string.Format(text.OpenedFormat, _list.Count)} {EntryText()}", interrupt: true);
        }
    }

    private List<(MarkedActor Marker, HelltidePlace Place)> Goblins() =>
        [.. _markers.Select(m => (Marker: m, Place: goblinPlace!(m))).Where(g => g.Place is not null).Select(g => (g.Marker, g.Place!))];

    // A goblin runs: Enter takes its spot from the latest markers, the one of its name nearest to where the list had it.
    private WaypointEntry Fresh(WaypointEntry entry)
    {
        var now = Goblins().Where(g => g.Place.Name == entry.Name)
            .OrderBy(g => Math.Pow(g.Marker.X - entry.X, 2) + Math.Pow(g.Marker.Y - entry.Y, 2)).FirstOrDefault();
        return now.Place is null ? entry : entry with { X = now.Marker.X, Y = now.Marker.Y };
    }

    // The objects the map marks of the helltide in region (null: of any), nearest first; false when it marks none.
    private bool OpenObjectsLocked(HelltideRegion? region)
    {
        var places = _markers.Select(m => (Marker: m, Place: helltidePlace!(m)))
            .Where(p => p.Place is not null)
            .DistinctBy(p => (p.Marker.ActorSno, MathF.Round(p.Marker.X), MathF.Round(p.Marker.Y)))
            .ToList();
        // With two helltides up, an object belongs to the one whose region its area names ("Auen von Fethis, Hawezar").
        if (region is { } r && _regions.Count > 1 && regionName?.Invoke(r) is { } name)
            places = places.Where(p => p.Place!.Area?.EndsWith(name, StringComparison.Ordinal) == true).ToList();
        var bounties = region is { } up && bountiesOf is not null ? bountiesOf(up) : [];
        log?.Invoke($"HELLTIDE {places.Count} object(s) among {_markers.Count} map markers, {bounties.Count} bounty(ies)" +
            (region is { } shown ? $" for {shown}" : ""));
        if (places.Count == 0 && bounties.Count == 0) return false;
        var (fromX, fromY) = _player is { } p ? (p.X, p.Y) : readMapView() is { } view ? (view.CenterX, view.CenterY) : (0f, 0f);
        _list.Open(WaypointList.Build(
            places.Select(h => (h.Place!.Name, h.Place.Region, (double)h.Marker.X, (double)h.Marker.Y))
                .Concat(bounties.Select(b => (b.Name, (string?)null, b.X, b.Y))), fromX, fromY));
        _mode = Mode.Objects;
        // The area most of them lie in names the helltide, else its region; one with no known area still lists.
        string? area = places.Select(h => h.Place!.Area).OfType<string>().GroupBy(a => a).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key
            ?? (region is { } named ? RegionName(named) : null);
        keys.SetListKeys(true);
        speech.Output($"{string.Format(HelltideStrings.For(language.Current).OpenedFormat, area ?? "?", _list.Count)} {EntryText()}", interrupt: true);
        return true;
    }

    private DateTime Now() => now?.Invoke() ?? DateTime.Now;

    private string RegionText()
    {
        var region = _regions[_regionIndex];
        var text = HelltideStrings.For(language.Current);
        // A helltide only the map shows has no known end.
        string entry = _markedOnly.Contains(region) ? $"{RegionName(region)}."
            : string.Format(text.RegionEntryFormat, RegionName(region), ActiveHelltides.MinutesLeft(region, Now(), helltideEndsEarly));
        return _regions.Count > 1 ? $"{entry} {string.Format(text.PositionFormat, _regionIndex + 1, _regions.Count)}" : entry;
    }

    private string RegionName(HelltideRegion region) => regionName?.Invoke(region) ?? region.ToString();

    // At either end the list stays and says its entry again.
    private void Move(Func<bool> step, int regionStep)
    {
        lock (_gate)
        {
            if (_mode == Mode.EventsMenu)
            {
                _menuIndex = Math.Clamp(_menuIndex + regionStep, 0, MenuCount - 1);
                speech.Output(MenuText(), interrupt: true);
                return;
            }
            if (_mode == Mode.MapMenu)
            {
                _mapMenuIndex = Math.Clamp(_mapMenuIndex + regionStep, 0, MapMenuEntries().Count - 1);
                speech.Output(MapMenuEntryText(), interrupt: true);
                return;
            }
            if (_mode == Mode.Regions)
            {
                _regionIndex = Math.Clamp(_regionIndex + regionStep, 0, _regions.Count - 1);
                speech.Output(RegionText(), interrupt: true);
                return;
            }
            if (!_list.IsOpen) return;
            step();
            speech.Output(EntryText(), interrupt: true);
        }
    }

    private void Choose()
    {
        lock (_gate)
        {
            if (_mode == Mode.EventsMenu)
            {
                ChooseMenu();
                return;
            }
            if (_mode == Mode.MapMenu)
            {
                ChooseMapMenu();
                return;
            }
            if (_mode == Mode.Regions)
            {
                ChooseRegion();
                return;
            }
            if (_list.Current is not { } entry) return;
            if (_mode == Mode.Goblins) entry = Fresh(entry);
            // A helltide object or a whisper stands still: D-pad left can lead there too (issue #5). A goblin runs off.
            if (_mode is Mode.Places or Mode.Objects or Mode.Whispers)
            {
                log?.Invoke($"MAPLIST chosen {entry.Name} at ({entry.X:F0},{entry.Y:F0}) for D-pad left");
                placeChosen?.Invoke(new MapPlaceChoice(entry.Name, currentWorld(), entry.X, entry.Y));
            }
            if (mouse.ClientSize() is not { } size || ReadView(size) is not { } view)
            {
                speech.Output(Text.MapUnreadable, interrupt: true);
                return;
            }
            // Helltide objects and goblins are small icons the cursor can point at only zoomed in.
            float farthestZoom = _mode switch { Mode.Objects => HelltideMaxZoom, Mode.Goblins => GoblinMaxZoom, Mode.Whispers => WhisperMaxZoom, _ => MapProjection.MaxZoom };
            // Zooming out brings an entry into view when the map is only zoomed in too far (whispers; the map menu's lists, user
            // request 2026-11-06; helltide objects as far as their icons show, user request 2026-12-04: a chest 165 units off at
            // the closest zoom was "zoom out" instead); one out of view even zoomed out all the way takes a stopover (below).
            if (MapProjection.ToClient(view, entry.X, entry.Y, size.Width, size.Height, TargetInset) is null
                && MapProjection.ToClient(view with { Zoom = farthestZoom }, entry.X, entry.Y, size.Width, size.Height, TargetInset) is not null)
                view = ZoomOut(entry, view, size);
            if (view.Zoom > farthestZoom)
            {
                log?.Invoke($"WAYPOINT {entry.Name}: zoom {view.Zoom:F0} too far out for the helltide's icons");
                if (ZoomIn(entry, view, size, farthestZoom) is not { } zoomed)
                {
                    speech.Output(string.Format(HelltideStrings.For(language.Current).ZoomInFormat, entry.Name), interrupt: true);
                    return;
                }
                view = zoomed;
            }
            view = ClearOfPlayer(entry, view, size);
            if (MapProjection.ToClient(view, entry.X, entry.Y, size.Width, size.Height, TargetInset) is not { } pixel)
            {
                log?.Invoke($"WAYPOINT {entry.Name} off the map view (center {view.CenterX:F0},{view.CenterY:F0} zoom {view.Zoom:F0})");
                if (MapProjection.ToClient(view with { Zoom = Math.Max(view.Zoom, farthestZoom) }, entry.X, entry.Y, size.Width, size.Height,
                        TargetInset) is not null)
                {
                    speech.Output(string.Format(Text.ZoomOutFormat, entry.Name), interrupt: true);
                    return;
                }
                // A stopover is an activated waypoint to travel to, the one nearest to the entry the cursor reaches; zoomed out all
                // the way the most of them are in reach (user request 2026-11-06). A waypoint's icon takes the cursor at any zoom:
                // held at a helltide object's zoom, the only one in view was the one the player stood at (issue #5).
                if (view.Zoom < MapProjection.MaxZoom - SettledWithin)
                    view = ZoomOut(entry with { X = view.CenterX, Y = view.CenterY }, view, size, all: true);
                if (Hop(entry, view, size) is { } hop && mouse.MoveTo(hop.Pixel.X, hop.Pixel.Y))
                {
                    log?.Invoke($"WAYPOINT hop {hop.Entry.Name} -> ({hop.Pixel.X},{hop.Pixel.Y}) on the way to {entry.Name}");
                    CloseLocked(spoken: false);
                    speech.Output(string.Format(Text.HopFormat, entry.Name, hop.Entry.Name), interrupt: true);
                    return;
                }
                var direction = ScreenDirections.Bin(entry.X - view.CenterX, entry.Y - view.CenterY);
                speech.Output(string.Format(Text.OffMapFormat, entry.Name, NavigationPhrases.For(language.Current).Direction(direction, directionStyle)),
                    interrupt: true);
                return;
            }
            bool moved = mouse.MoveTo(pixel.X, pixel.Y);
            log?.Invoke($"WAYPOINT jump {entry.Name} at ({entry.X:F0},{entry.Y:F0}) -> ({pixel.X},{pixel.Y}) in {size.Width}x{size.Height}, center {view.CenterX:F0},{view.CenterY:F0} zoom {view.Zoom:F0}{(moved ? "" : ": not moved")}");
            if (!moved)
            {
                speech.Output(Text.MapUnreadable, interrupt: true);
                return;
            }
            CloseLocked(spoken: false);
            speech.Output(string.Format(Text.CursorFormat, entry.Name), interrupt: true);
        }
    }

    // Enter on an active helltide: its objects, or, when the map marks none yet, where to go for them; the list stays for another.
    private void ChooseRegion()
    {
        var region = _regions[_regionIndex];
        if (OpenObjectsLocked(region)) return;
        speech.Output(string.Format(HelltideStrings.For(language.Current).NotEnteredFormat, RegionName(region)), interrupt: true);
    }

    // Zoomed out past HelltideMaxZoom (goblins: GoblinMaxZoom) the cursor can't point at a helltide object: the wheel zooms in a
    // step at a time, with the cursor kept on the object in case the map zooms about it. A wheel turn that zooms out reverses the direction once. Null when
    // the map didn't get close enough.
    private MapView? ZoomIn(WaypointEntry entry, MapView view, (int Width, int Height) size, float farthest) =>
        Zoom(entry, view, size, inward: true, v => v.Zoom <= farthest, out var zoomed) ? zoomed : null;

    // Out until the entry is in view or the map is out all the way (or stops answering); the view it ended on.
    // With all, out all the way.
    private MapView ZoomOut(WaypointEntry entry, MapView view, (int Width, int Height) size, bool all = false)
    {
        Zoom(entry, view, size, inward: false,
            v => (!all && MapProjection.ToClient(v, entry.X, entry.Y, size.Width, size.Height, TargetInset) is not null)
                || v.Zoom >= MapProjection.MaxZoom - SettledWithin, out var zoomed);
        return zoomed;
    }

    // A target next to the player shares its icon on the map: the wheel zooms in until they lie PlayerIconClearance apart, and
    // back out a step should the target leave the view.
    private MapView ClearOfPlayer(WaypointEntry entry, MapView view, (int Width, int Height) size)
    {
        if (_player is not { } player) return view;
        double apart = Math.Sqrt(Math.Pow(entry.X - player.X, 2) + Math.Pow(entry.Y - player.Y, 2));
        bool Clear(MapView v) => apart * MapProjection.ScaleAtReference / v.Zoom >= PlayerIconClearance;
        bool InView(MapView v) => MapProjection.ToClient(v, entry.X, entry.Y, size.Width, size.Height, TargetInset) is not null;
        if (Clear(view) || !Clear(view with { Zoom = ClosestZoom }) || !InView(view)) return view;
        log?.Invoke($"WAYPOINT {entry.Name}: {apart:F0} units from the player, under its icon at zoom {view.Zoom:F0}");
        Zoom(entry, view, size, inward: true, v => Clear(v) || !InView(v) || v.Zoom <= ClosestZoom + SettledWithin, out var zoomed);
        if (!InView(zoomed)) Zoom(entry, zoomed, size, inward: false, InView, out zoomed);
        return zoomed;
    }

    private bool Zoom(WaypointEntry entry, MapView view, (int Width, int Height) size, bool inward, Func<MapView, bool> done, out MapView zoomed)
    {
        zoomed = view;
        if (done(view)) return true;
        int notch = inward ? 1 : -1;
        bool reversed = false;
        int unchanged = 0;
        for (int step = 0; step < MaxZoomSteps; step++)
        {
            // On the target, in case the map zooms about the cursor; else on the map's middle, away from its bars.
            if ((MapProjection.ToClient(zoomed, entry.X, entry.Y, size.Width, size.Height, TargetInset)
                    ?? MapProjection.ToClient(zoomed, zoomed.CenterX, zoomed.CenterY, size.Width, size.Height)) is { } pixel)
                mouse.MoveTo(pixel.X, pixel.Y);
            if (!mouse.Scroll(notch))
            {
                log?.Invoke($"WAYPOINT zoom stopped at {zoomed.Zoom:F0}: the game is not in front");
                return false;
            }
            if (Settled(zoomed) is not { } next)
            {
                log?.Invoke($"WAYPOINT zoom stopped at {zoomed.Zoom:F0}: the map is unreadable");
                return false;
            }
            log?.Invoke($"WAYPOINT zoom {zoomed.Zoom:F0} -> {next.Zoom:F0} (wheel {notch:+0;-0})");
            // A notch the map ignored twice running won't be taken (the closest or farthest step, or a cursor off the map).
            if (next == zoomed && ++unchanged == 2) break;
            if (next != zoomed) unchanged = 0;
            bool wrongWay = inward ? next.Zoom > zoomed.Zoom : next.Zoom < zoomed.Zoom;
            if (wrongWay && !reversed) (notch, reversed) = (-notch, true);
            zoomed = next;
            if (done(zoomed)) return true;
        }
        log?.Invoke($"WAYPOINT zoom gave up at {zoomed.Zoom:F0}");
        return false;
    }

    // The view once the map has eased to the zoom a notch asked for: two reads in a row that agree on a changed view, or the last
    // read when the time is up; null when the map is unreadable.
    // The map's view with its zoom as at 16:9, the shape every zoom constant here was measured at.
    private MapView? ReadView((int Width, int Height) size) =>
        readMapView() is { } view ? MapProjection.Normalized(view, size.Width, size.Height) : null;

    private MapView? Settled(MapView before)
    {
        MapView? last = null;
        for (int waited = 0; waited < ZoomSettleMs; waited += ZoomPollMs)
        {
            (wait ?? Thread.Sleep)(ZoomPollMs);
            if (mouse.ClientSize() is not { } size || ReadView(size) is not { } now) return null;
            if (now != before && last is { } previous && Math.Abs(now.Zoom - previous.Zoom) < SettledWithin
                && Math.Abs(now.CenterX - previous.CenterX) < SettledWithin && Math.Abs(now.CenterY - previous.CenterY) < SettledWithin)
                return now;
            last = now;
        }
        return last;
    }

    // Even zoomed out all the way the map shows only ~1400 units above and below its center (live 2026-10-19: Farobru from
    // Temis and from Ichorfall). A waypoint farther off is reached in two jumps: to the activated waypoint in view nearest to
    // it, preferring one from which it is in view, and on from there.
    // A stopover stays this far (pixels at 1080 px) inside the map's edges: at its very top the cursor sat on Wejinhani at
    // y 104 and the trip didn't happen (live 2026-10-19), likely under the tab bar.
    private const double StopoverInset = 120;

    // The cursor's target stays this far inside the map's edges: from Ichorfall Wejinhani shows at y 102 zoomed out all the
    // way, so the trip failed again (user, 2026-10-25, from Skovos via the stopover Ichorfall). Closer to the edge it counts as
    // out of view and a stopover from which it is farther in takes over (Temis -> Kurast Bazaar, Wejinhani at y 139).
    private const double TargetInset = 60;

    // The activated waypoint nearest to the target that the cursor reaches in this view and that lies nearer to it than the view's
    // center and, by StopoverGainUnits, than the player (user request 2026-11-06: "the nearest waypoint"); null for none.
    private (WaypointEntry Entry, (int X, int Y) Pixel)? Hop(WaypointEntry target, MapView view, (int Width, int Height) size)
    {
        double Remaining(double x, double y) => Math.Sqrt(Math.Pow(target.X - x, 2) + Math.Pow(target.Y - y, 2));
        double fromHere = Math.Min(Remaining(view.CenterX, view.CenterY),
            _player is { } player ? Remaining(player.X, player.Y) - StopoverGainUnits : double.PositiveInfinity);
        return ActivatedHere(view.CenterX, view.CenterY)
            .Where(e => Remaining(e.X, e.Y) > SamePlaceUnits && Remaining(e.X, e.Y) < fromHere)
            .Select(e => (Entry: e, Pixel: MapProjection.ToClient(view, e.X, e.Y, size.Width, size.Height, StopoverInset)))
            .Where(c => c.Pixel is not null)
            .OrderBy(c => Remaining(c.Entry.X, c.Entry.Y))
            .Select(c => ((WaypointEntry, (int, int))?)(c.Entry, c.Pixel!.Value))
            .FirstOrDefault();
    }

    // A waypoint this close to the target is the target itself.
    private const double SamePlaceUnits = 1;

    // A stopover cuts the way left by at least this much: the waypoint the player stood by, Samuk, cut 11 of 2025 units and was
    // offered again after the trip (issue #5). A trip this short is a walk the guide leads (QuestPathBridge.MovedAwayUnits).
    private const double StopoverGainUnits = QuestPathBridge.MovedAwayUnits;

    private void Close(bool spoken)
    {
        lock (_gate) CloseLocked(spoken);
    }

    private void CloseLocked(bool spoken)
    {
        Interlocked.Increment(ref _presses); // a slow list's read under way is no longer awaited
        if (_mode is not (Mode.Regions or Mode.EventsMenu or Mode.MapMenu) && !_list.IsOpen) return;
        _list.Close();
        (_mode, _inMapMenu) = (Mode.Waypoints, false);
        keys.SetListKeys(false);
        if (spoken) speech.Output(Text.Closed, interrupt: true);
    }

    private string EntryText()
    {
        var entry = _list.Current!;
        string direction = NavigationPhrases.For(language.Current).Direction(entry.Direction, directionStyle);
        // A hub that is its own region (Die Torhalle) says its name once.
        // A whisper's details are said anew: the list can stay open for minutes while its time runs.
        string? details = _mode == Mode.Whispers && _whispers.TryGetValue((entry.Name, entry.X, entry.Y), out var whisper) ? WhisperDetails(whisper, EventText) : entry.Region;
        string label = details is { } region && region != entry.Name ? $"{entry.Name}, {region}" : entry.Name;
        return string.Format(Text.EntryFormat, label, Math.Round(entry.Distance), direction, _list.Index + 1, _list.Count);
    }
}
