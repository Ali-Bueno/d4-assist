using D4Data.Readers;
using D4Assist.Navigation;

namespace D4Assist.Game;

/// <summary>One activated waypoint as the list speaks it: its name, its region (null when unknown), its spot, and how far and where
/// it lies from the player.</summary>
public sealed record WaypointEntry(string Name, string? Region, double X, double Y, double Distance, StickDirection Direction);

/// <summary>
/// The list of activated waypoints opened on the world map (Shift+F1): nearest first, moved through with up and down, which
/// stop at either end. Pure state; WaypointListBridge speaks it and moves the cursor.
/// </summary>
public sealed class WaypointList
{
    private IReadOnlyList<WaypointEntry> _entries = [];

    public bool IsOpen { get; private set; }

    /// <summary>The position of <see cref="Current"/>, 0-based.</summary>
    public int Index { get; private set; }

    public int Count => _entries.Count;

    /// <summary>Every entry, nearest to the player first; empty while closed.</summary>
    public IReadOnlyList<WaypointEntry> Entries => _entries;

    /// <summary>The entry the list stands on; null while closed.</summary>
    public WaypointEntry? Current => IsOpen ? _entries[Index] : null;

    /// <summary>The waypoints as entries, nearest to the player first.</summary>
    public static IReadOnlyList<WaypointEntry> Build(
        IEnumerable<(string Name, string? Region, double X, double Y)> waypoints, double playerX, double playerY) =>
        [.. waypoints
            .Select(w => new WaypointEntry(w.Name, w.Region, w.X, w.Y, Math.Sqrt(Math.Pow(w.X - playerX, 2) + Math.Pow(w.Y - playerY, 2)),
                ScreenDirections.Bin(w.X - playerX, w.Y - playerY)))
            .OrderBy(e => e.Distance).ThenBy(e => e.Name, StringComparer.CurrentCulture)];

    /// <summary>Opens on the first entry; an empty list stays closed.</summary>
    public void Open(IReadOnlyList<WaypointEntry> entries)
    {
        _entries = entries;
        Index = 0;
        IsOpen = entries.Count > 0;
    }

    public void Close()
    {
        IsOpen = false;
        _entries = [];
        Index = 0;
    }

    /// <summary>Moves to the next entry; false at the last one (the list stays there).</summary>
    public bool Next()
    {
        if (!IsOpen || Index >= _entries.Count - 1) return false;
        Index++;
        return true;
    }

    /// <summary>Moves to the previous entry; false at the first one.</summary>
    public bool Previous()
    {
        if (!IsOpen || Index == 0) return false;
        Index--;
        return true;
    }
}

/// <summary>A helltide object of the map's helltide list: its name, the level area it lies in and the helltide's area
/// ("Auen von Fethis, Hawezar"), in the current language; the last two null when unknown.</summary>
public sealed record HelltidePlace(string Name, string? Region, string? Area);

/// <summary>A whisper of the map's events menu: its name and region in the current language (null when unknown), its spot and world, the grim
/// favors it pays, the minutes it has left and until it starts as of the asking (null when not known or not coming), and whether it is a legion or a world boss, which the menu lists apart.</summary>
public sealed record WhisperEvent(string Name, string? Region, double X, double Y, int WorldSno, int Favors, Func<int?>? MinutesLeft = null, bool IsEvent = false, Func<int?>? MinutesToStart = null);

/// <summary>A list of the map menu on Shift+F1 (user request 2026-11-06).</summary>
public enum MapListKind { Waypoints, Dungeons, Cellars, Strongholds, Lairs, Quests, NotActivated }

/// <summary>A place of a map menu list other than the waypoints: its name and region in the current language (region null when
/// unknown), its world and spot.</summary>
public sealed record MapPlace(string Name, string? Region, int WorldSno, double X, double Y);

/// <summary>A list of the map menu: its kind, its places (asked anew each time it opens, so names follow the language and
/// filters read the game anew), and whether the menu offers it now (null: always).</summary>
/// <param name="NearestPerName">Of several places of one name the list keeps the nearest alone (a quest marks a step with
/// several places: the list says how far each quest is).</param>
/// <param name="Slow">Its places take seconds to read (the quest pins' heap scan, 4-6 s): they are read off the keys' thread and
/// outside the map menu's lock, after a word that they are being read.</param>
public sealed record MapPlaceList(MapListKind Kind, Func<IReadOnlyList<MapPlace>> Places, Func<bool>? Shown = null, bool NearestPerName = false,
    bool Slow = false);

/// <summary>A place chosen with Enter in a map menu list (not the waypoints): D-pad left leads to it (user request 2026-11-06).</summary>
public sealed record MapPlaceChoice(string Name, int WorldSno, double X, double Y);

/// <summary>The map menu's quest list (player request 2026-12-13: how far away each quest is).</summary>
public static class MapQuestList
{
    /// <summary>The places of the quests remembered as in progress (QuestPhaseHistory.All), from the game files: the markers the
    /// step last read names in world space, when it is shown in this world. The game's map marks only what is loaded around the
    /// player (live 2026-12-13: 111 markers, none farther than ~300 units, and "Quests: none in this world" with quests a few
    /// hundred units off), so the far quests come from here. A quest not read for a while may have moved on meanwhile.</summary>
    /// <param name="lastPhases">Each quest's last phase read.</param>
    /// <param name="completed">The quests the character has completed, left out; null when unreadable.</param>
    /// <param name="phases">The objects each phase of a quest names (QuestScriptMarkerReader.PhaseObjects).</param>
    /// <param name="nameOf">A quest's name as the game shows it; null for one it never names (a step of another quest), left out.</param>
    public static IReadOnlyList<QuestMapPlace> Remembered(
        IReadOnlyDictionary<int, uint> lastPhases, IReadOnlySet<int>? completed, Func<int, IReadOnlyList<QuestPhaseObjects>> phases,
        Func<int, string?> nameOf, int worldSno)
    {
        var places = new List<QuestMapPlace>();
        foreach (var (quest, phase) in lastPhases.OrderBy(q => q.Key))
        {
            if (phase == ActiveQuests.StrayPhase || completed?.Contains(quest) == true) continue;
            if (phases(quest).FirstOrDefault(p => p.PhaseUid == phase) is not { } step || step.Worlds?.Contains(worldSno) != true) continue;
            if (nameOf(quest) is not { } name) continue;
            places.AddRange(step.Markers.Select(m =>
                new QuestMapPlace(quest, name, m.Sno, new System.Numerics.Vector2(m.Position.X, m.Position.Y), Hidden: step.HiddenMarkers?.Contains(m) == true)));
        }
        return places;
    }

    /// <summary>The journal's quests where the map pins them (QuestPinReader): every quest in progress, however far. Whisper
    /// bounties share the map's table and are left out, as are those with no name. The completed set is not asked: live
    /// 2026-12-13 it held quests still in the journal (Wayward, Braega's Chronicles and four more, its size going 312, 298,
    /// 299 within two hours), and the list fell from ten quests to four.</summary>
    /// <param name="quests">Each quest's name in the game files and as the game shows it.</param>
    public static IReadOnlyList<QuestMapPlace> Pinned(
        IReadOnlyList<D4Memory.Ui.QuestPin> pins, IReadOnlyDictionary<int, string> quests) =>
    [
        .. pins.Where(p => quests.ContainsKey(p.QuestSno))
            .Select(p => new QuestMapPlace(p.QuestSno, quests[p.QuestSno], 0, new System.Numerics.Vector2(p.X, p.Y))),
    ];

    /// <summary>The quest list's places. With pins read they are the journal: only pinned quests are listed, from what the map
    /// marks near the player when it marks them (the step as it is now), else from the pin. Live 2026-12-13: two quests the
    /// player had done ("A Plea For Aid", "What Ails Thee", not in the completed set) were still marked near their NPCs and
    /// had no pin. Without pins (a dungeon, an unreadable heap): what is marked, then what is remembered.</summary>
    public static IReadOnlyList<QuestMapPlace> Journal(
        IReadOnlyList<QuestMapPlace> marked, IReadOnlyList<QuestMapPlace> pinned, IReadOnlyList<QuestMapPlace> remembered)
    {
        if (pinned.Count == 0) return Merge(marked, remembered);
        var journal = pinned.Select(p => p.QuestSno).ToHashSet();
        return Merge([.. marked.Where(p => journal.Contains(p.QuestSno))], pinned);
    }

    /// <summary>The quest places from each source in turn, a quest only from the first source that has it: what the map marks near
    /// the player is the step as it is now, then the map's own pins, then what is remembered.</summary>
    public static IReadOnlyList<QuestMapPlace> Merge(params IReadOnlyList<QuestMapPlace>[] sources)
    {
        var places = new List<QuestMapPlace>();
        foreach (var source in sources)
        {
            var had = places.Select(p => p.QuestSno).ToHashSet();
            places.AddRange(source.Where(p => !had.Contains(p.QuestSno)));
        }
        return places;
    }

    /// <summary>The places the map marks for the quests in progress, as places of a list: a quest's places the game shows, or its
    /// hidden ones when it shows none. The list keeps the nearest of each quest (MapPlaceList.NearestPerName).</summary>
    public static IReadOnlyList<MapPlace> Places(IReadOnlyList<QuestMapPlace> places, int worldSno) =>
    [
        .. places.GroupBy(p => p.QuestName)
            .SelectMany(quest => quest.Any(p => !p.Hidden) ? quest.Where(p => !p.Hidden) : quest)
            .Select(p => new MapPlace(p.QuestName, null, worldSno, p.Position.X, p.Position.Y)),
    ];
}
