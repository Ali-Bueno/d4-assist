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
public sealed record MapPlaceList(MapListKind Kind, Func<IReadOnlyList<MapPlace>> Places, Func<bool>? Shown = null, bool NearestPerName = false);

/// <summary>A place chosen with Enter in a map menu list (not the waypoints): D-pad left leads to it (user request 2026-11-06).</summary>
public sealed record MapPlaceChoice(string Name, int WorldSno, double X, double Y);

/// <summary>The map menu's quest list (player request 2026-12-13: how far away each quest is).</summary>
public static class MapQuestList
{
    /// <summary>The places the map marks for the quests in progress, as places of a list: a quest's places the game shows, or its
    /// hidden ones when it shows none. The list keeps the nearest of each quest (MapPlaceList.NearestPerName).</summary>
    public static IReadOnlyList<MapPlace> Places(IReadOnlyList<QuestMapPlace> places, int worldSno) =>
    [
        .. places.GroupBy(p => p.QuestName)
            .SelectMany(quest => quest.Any(p => !p.Hidden) ? quest.Where(p => !p.Hidden) : quest)
            .Select(p => new MapPlace(p.QuestName, null, worldSno, p.Position.X, p.Position.Y)),
    ];
}
