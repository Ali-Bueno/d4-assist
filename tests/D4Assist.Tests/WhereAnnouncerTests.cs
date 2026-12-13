using System.Numerics;
using D4Assist.Game;
using D4Assist.Navigation;
using D4Assist.Speech;
using D4Assist.Strings;
using D4Data.Readers;

namespace D4Assist.Tests;

public class WhereAnnouncerTests
{
    private const int OpenWorld = 69068, Dungeon = 123;

    // Screen axes (ScreenDirections): up is (-1,-1), right is (-1,+1). Four towns at the map's four sides.
    private static readonly Waypoint Top = new(1, "Top", OpenWorld, new Vector3(-1000, -1000, 0));
    private static readonly Waypoint Bottom = new(2, "Bottom", OpenWorld, new Vector3(1000, 1000, 0));
    private static readonly Waypoint Left = new(3, "Left", OpenWorld, new Vector3(1000, -1000, 0));
    private static readonly Waypoint Right = new(4, "Right", OpenWorld, new Vector3(-1000, 1000, 0));
    private static readonly IReadOnlyList<Waypoint> Catalog = [Top, Bottom, Left, Right, new(5, "Hub", Dungeon, new Vector3(0, 0, 0))];

    private static MapPart? Part(double x, double y) =>
        MapPart.Of(Catalog.Where(w => w.WorldSno == OpenWorld).Select(w => ((double)w.Position.X, (double)w.Position.Y)), x, y);

    [Fact]
    public void The_middle_of_the_map_is_its_center() => Assert.Equal(new MapPart(true), Part(0, 0));

    [Theory]
    [InlineData(-900, -900, StickDirection.Up)]
    [InlineData(900, 900, StickDirection.Down)]
    [InlineData(900, -900, StickDirection.Left)]
    [InlineData(-900, 900, StickDirection.Right)]
    [InlineData(0, -1400, StickDirection.UpLeft)]
    [InlineData(-1400, 0, StickDirection.UpRight)]
    [InlineData(1400, 0, StickDirection.DownLeft)]
    [InlineData(0, 1400, StickDirection.DownRight)]
    public void A_side_or_corner_is_named_by_its_screen_direction(double x, double y, StickDirection side) =>
        Assert.Equal(new MapPart(false, side), Part(x, y));

    [Fact]
    public void A_spot_beyond_the_known_spots_counts_into_the_nearest_edge() =>
        Assert.Equal(new MapPart(false, StickDirection.Up), Part(-5000, -5000));

    [Fact]
    public void Too_few_spots_or_spots_side_by_side_give_the_map_no_shape()
    {
        Assert.Null(MapPart.Of([(0, 0), (1000, 1000)], 0, 0));
        Assert.Null(MapPart.Of([(0, 0), (10, 10), (20, 0)], 0, 0));
    }

    [Fact]
    public void It_says_the_area_the_part_of_the_map_and_the_nearest_waypoint()
    {
        var (where, speech) = Create((-900, -800), activated: [1], area: "Kyovashad, Fractured Peaks");

        where.Announce();

        Assert.Equal("Kyovashad, Fractured Peaks. Part of the map: up. Nearest waypoint: Top, 224 meters, up.", speech.Last);
        Assert.True(speech.Brailled);
    }

    [Fact]
    public void A_nearest_waypoint_not_activated_is_said_so()
    {
        var (where, speech) = Create((0, 100), activated: [1]);

        where.Announce();

        Assert.Equal("Part of the map: center. Nearest waypoint: Bottom, not activated, 1345 meters, down.", speech.Last);
    }

    [Fact]
    public void Compass_directions_name_the_part_as_a_compass_point()
    {
        var (where, speech) = Create((0, -1400), activated: [1, 2, 3, 4], style: DirectionStyle.Compass);

        where.Announce();

        Assert.StartsWith("Part of the map: northwest.", speech.Last);
    }

    [Fact]
    public void With_the_activated_waypoints_unreadable_the_nearest_is_said_plainly()
    {
        var (where, speech) = Create((-900, -900), activated: null);

        where.Announce();

        Assert.Equal("Part of the map: up. Nearest waypoint: Top, 141 meters, up.", speech.Last);
    }

    [Fact]
    public void A_world_without_a_map_shape_says_the_area_and_its_waypoint_alone()
    {
        var (where, speech) = Create((30, 40), activated: [5], area: "The Den", world: Dungeon);

        where.Announce();

        Assert.Equal("The Den. Nearest waypoint: Hub, 50 meters, up.", speech.Last);
    }

    [Fact]
    public void Without_the_player_or_anything_known_it_says_it_cannot_read()
    {
        var (unread, speech) = Create(null, activated: [1]);
        unread.Announce();
        Assert.Equal(WhereStrings.English.Unreadable, speech.Last);

        var (nowhere, said) = Create((0, 0), activated: [1], world: 999);
        nowhere.Announce();
        Assert.Equal(WhereStrings.English.Unreadable, said.Last);
    }

    [Fact]
    public void Every_language_fills_in_each_part()
    {
        foreach (var language in Enum.GetValues<SpeechLanguage>())
        {
            var strings = WhereStrings.For(language);
            var phrases = NavigationPhrases.For(language);
            foreach (bool? activated in new bool?[] { true, false, null })
            {
                string text = WhereAnnouncer.Text("Kyovashad", new MapPart(false, StickDirection.UpLeft),
                    new NearestWaypoint("Nevesk", 4242, StickDirection.Down, activated), strings, phrases, DirectionStyle.Screen);
                Assert.Contains("Kyovashad", text);
                Assert.Contains(phrases.Direction(StickDirection.UpLeft), text);
                Assert.Contains("Nevesk", text);
                Assert.Contains("4242", text);
                Assert.Contains(phrases.Direction(StickDirection.Down), text);
            }
            Assert.Contains(strings.Center, WhereAnnouncer.Text(null, new MapPart(true), null, strings, phrases, DirectionStyle.Screen));
            Assert.NotEqual(strings.NearestFormat, strings.NearestNotActivatedFormat);
            Assert.NotEmpty(strings.Unreadable);
        }
    }

    private static (WhereAnnouncer, FakeSpeech) Create(
        (double X, double Y)? player, int[]? activated, string? area = null, int world = OpenWorld, DirectionStyle style = DirectionStyle.Screen)
    {
        var speech = new FakeSpeech();
        var where = new WhereAnnouncer(
            () => player, () => world, Catalog, w => w.LevelAreaName, _ => activated, _ => area, speech,
            new LanguageSetting(SpeechLanguage.English), style);
        return (where, speech);
    }

    private sealed class FakeSpeech : ISpeechSink
    {
        public string? Last;
        public bool Brailled;
        public string BackendName => "test";
        public void Speak(string text, bool interrupt) => (Last, Brailled) = (text, false);
        public void Output(string text, bool interrupt) => (Last, Brailled) = (text, true);
        public void Dispose() { }
    }
}
