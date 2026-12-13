using D4Assist.Navigation;
using D4Assist.Speech;
using D4Assist.Strings;
using D4Data.Readers;

namespace D4Assist.Game;

/// <summary>Which ninth of the map a spot lies in: its middle, or the side or corner named by a direction.</summary>
public readonly record struct MapPart(bool Center, StickDirection Side = StickDirection.Up)
{
    /// <summary>A world needs this many spots to have a shape worth dividing.</summary>
    public const int MinSpots = 3;

    /// <summary>Spots spread over less than this along a screen axis divide nothing (a hub with its few waypoints side by side).</summary>
    public const double MinSpanUnits = 300;

    /// <summary>The part of the map the spot (x, y) lies in: the map is the box around the world's known spots (its waypoints) in
    /// screen axes (ScreenDirections: the map is drawn as the play camera sees the world), cut in three each way. A spot outside
    /// the box counts into its nearest edge. Null when the spots give the map no shape.</summary>
    public static MapPart? Of(IEnumerable<(double X, double Y)> spots, double x, double y)
    {
        var onScreen = spots.Select(s => ScreenDirections.ToScreen(s.X, s.Y)).ToList();
        if (onScreen.Count < MinSpots) return null;
        double left = onScreen.Min(s => s.Right), right = onScreen.Max(s => s.Right);
        double bottom = onScreen.Min(s => s.Up), top = onScreen.Max(s => s.Up);
        if (right - left < MinSpanUnits || top - bottom < MinSpanUnits) return null;
        var here = ScreenDirections.ToScreen(x, y);
        int column = Third((here.Right - left) / (right - left)), row = Third((here.Up - bottom) / (top - bottom));
        if (column == 0 && row == 0) return new MapPart(true);
        return new MapPart(false, (column, row) switch
        {
            (0, 1) => StickDirection.Up,
            (1, 1) => StickDirection.UpRight,
            (1, 0) => StickDirection.Right,
            (1, -1) => StickDirection.DownRight,
            (0, -1) => StickDirection.Down,
            (-1, -1) => StickDirection.DownLeft,
            (-1, 0) => StickDirection.Left,
            _ => StickDirection.UpLeft,
        });

        // -1, 0 or 1: the first, middle or last third.
        static int Third(double share) => share < 1.0 / 3 ? -1 : share > 2.0 / 3 ? 1 : 0;
    }
}

/// <summary>The waypoint nearest to the player: its name, how far and where it lies, and whether it is activated (null unknown).</summary>
public sealed record NearestWaypoint(string Name, double Distance, StickDirection Direction, bool? Activated);

/// <summary>
/// Ctrl+Alt+Shift+W (player request 2026-12-13): where the player is. The area's name with its territory and region, the part of
/// the map they stand in (up-left, center…; north-west with compass directions), and the waypoint nearest to them with its
/// distance and direction, said as not activated when the player's saved data doesn't list it. Spoken and shown on the braille
/// display. A world without waypoints (a dungeon) says the area alone.
/// </summary>
/// <param name="player">The player's spot; null when unread.</param>
/// <param name="currentWorld">The world the player is in (GameSession.CurrentWorldSno).</param>
/// <param name="waypoints">Every waypoint of the game (WaypointCatalog.All).</param>
/// <param name="nameOf">A waypoint's name in the current language.</param>
/// <param name="readActivated">The activated waypoints' LevelArea SNOs; null when unreadable.</param>
/// <param name="areaName">The name of the area at a spot in the current language ("Kyovashad, Fractured Peaks"); null when unknown.</param>
public sealed class WhereAnnouncer(
    Func<(double X, double Y)?> player, Func<int> currentWorld, IReadOnlyList<Waypoint> waypoints, Func<Waypoint, string> nameOf,
    Func<IReadOnlySet<int>, IReadOnlyList<int>?> readActivated, Func<(double X, double Y), string?> areaName, ISpeechSink speech,
    LanguageSetting language, DirectionStyle directionStyle, Action<string>? log = null)
{
    private readonly IReadOnlySet<int> _levelAreas = waypoints.Select(w => w.LevelAreaSno).ToHashSet();

    public void Announce()
    {
        var strings = WhereStrings.For(language.Current);
        if (player() is not { } here)
        {
            log?.Invoke("WHERE player unread");
            speech.Output(strings.Unreadable, interrupt: true);
            return;
        }
        int world = currentWorld();
        var inWorld = waypoints.Where(w => w.WorldSno == world).DistinctBy(w => w.LevelAreaSno).ToList();
        var part = MapPart.Of(inWorld.Select(w => ((double)w.Position.X, (double)w.Position.Y)), here.X, here.Y);
        NearestWaypoint? nearest = null;
        if (inWorld.MinBy(w => Distance(w, here)) is { } near)
        {
            var activated = readActivated(_levelAreas);
            nearest = new(nameOf(near), Distance(near, here), ScreenDirections.Bin(near.Position.X - here.X, near.Position.Y - here.Y),
                activated?.Contains(near.LevelAreaSno));
        }
        string? area = areaName(here);
        log?.Invoke($"WHERE ({here.X:F0},{here.Y:F0}) in world {world}: area {area ?? "unknown"}, part {(part is { } p ? p.Center ? "center" : p.Side.ToString() : "none")}, " +
            (nearest is null ? "no waypoint" : $"nearest {nearest.Name} at {nearest.Distance:F0}, activated {nearest.Activated?.ToString() ?? "unknown"}"));
        speech.Output(Text(area, part, nearest, strings, NavigationPhrases.For(language.Current), directionStyle), interrupt: true);
    }

    private static double Distance(Waypoint waypoint, (double X, double Y) from) =>
        Math.Sqrt(Math.Pow(waypoint.Position.X - from.X, 2) + Math.Pow(waypoint.Position.Y - from.Y, 2));

    /// <summary>What is said: the area, the part of the map and the nearest waypoint, each only when known.</summary>
    public static string Text(string? area, MapPart? part, NearestWaypoint? nearest, WhereStrings strings, NavigationPhrases phrases, DirectionStyle style)
    {
        var said = new List<string>();
        if (!string.IsNullOrWhiteSpace(area)) said.Add(string.Format(strings.AreaFormat, area));
        if (part is { } p) said.Add(string.Format(strings.PartFormat, p.Center ? strings.Center : phrases.Direction(p.Side, style)));
        if (nearest is not null)
            said.Add(string.Format(nearest.Activated == false ? strings.NearestNotActivatedFormat : strings.NearestFormat,
                nearest.Name, Math.Round(nearest.Distance), phrases.Direction(nearest.Direction, style)));
        return said.Count > 0 ? string.Join(" ", said) : strings.Unreadable;
    }
}
