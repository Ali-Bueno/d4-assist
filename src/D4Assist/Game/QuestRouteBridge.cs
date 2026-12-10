using System.Diagnostics;
using System.Numerics;
using D4Assist.Audio;
using D4Assist.Input;
using D4Assist.Navigation;
using D4Assist.Speech;
using D4Assist.Strings;

namespace D4Assist.Game;

/// <summary>
/// Leads through a campaign route (<see cref="QuestRouteCatalog"/>) with the guide ping, straight at the next point:
/// the overworld has no detailed walkable grid to path on (research/campaign-routes.md). A route starts when one of its
/// quest actors shows up in the live actor list at its start or at one of its points (the guide NPC also stands at other
/// quests' places), or when the player stands at the quest's own marker. It ends at its end (or last point), when the
/// player leaves its area, or on a world change; a finished route doesn't restart in the same world visit. After each
/// shelter the ping holds while the player stays there (a shelter is where they wait out the storm) and leads on once
/// they step away; a trail leads straight on from point to point and speaks only its end. D-pad left mutes and unmutes
/// the ping while a route leads; a route that ends drops the mute, so the next one starts audible.
/// </summary>
public sealed class QuestRouteBridge
{
    /// <summary>A point counts as reached this close to its marker; the safe-zone trigger's own size isn't in the data.</summary>
    public const float ReachRadius = 4f;

    /// <summary>A trail point counts as reached this close: its markers lie about 10 units apart, so a player walking a
    /// little beside the trail still moves the ping on.</summary>
    public const float TrailReachRadius = 6f;

    /// <summary>Standing this close to the quest's marker starts the route when none of its actors is visible live; a quest actor
    /// starts it this close to the marker or to a point.</summary>
    public const float StartRadius = 15f;

    /// <summary>Farther than this from the start and every point, the player has left the route.</summary>
    public const float AreaRadius = 150f;

    /// <summary>The ping holds while the player stays this close to the point just reached.</summary>
    public const float HoldRadius = 10f;

    /// <summary>Closer than this to the lead actor the ping keeps its next point: he is beside the player, so it says nothing more.</summary>
    public const float LeadCloseRadius = 3f;

    /// <summary>At the end of a route's part (QuestRoute.Sections) the ping waits this long for the quest to move on, then leads
    /// on to the next part.</summary>
    public static readonly TimeSpan SectionWait = TimeSpan.FromSeconds(6);

    private readonly IReadOnlyList<LoadedQuestRoute> _routes;
    private readonly GuidePingPlayer _ping;
    private readonly ISpeechSink _speech;
    private readonly LanguageSetting _language;
    private readonly Func<int, string?> _nameOf;
    private readonly Action<string>? _log;
    private readonly Func<TimeSpan> _clock;
    // Feed events arrive on different poll threads.
    private readonly object _gate = new();
    private readonly HashSet<string> _finished = [];
    // A part-wise route the quest moved on from: where it goes on, kept across worlds (the quest's dungeon lies between the parts).
    private readonly Dictionary<string, int> _resumeAt = [];
    // Routes stopped there that wait until the player has been away before they start again: their start actor stays used.
    private readonly HashSet<string> _awaitingReturn = [];
    private int _startedAt;
    private TimeSpan? _sectionEndAt;
    private IReadOnlyList<LoadedQuestRoute> _worldRoutes = [];
    private LoadedQuestRoute? _active;
    private RouteGuide? _guide;
    private Vector2? _player;
    private Vector2? _holdAt;
    private bool _muted;
    // Where the route's lead actor (Meshif) stood at the last actor poll, null when he isn't in the live list; and whether the ping follows him.
    private Vector2? _lead;
    private bool _followingLead;

    /// <summary>True while a route leads, when D-pad left mutes and unmutes it.</summary>
    public bool IsActive { get { lock (_gate) return _active is not null; } }

    /// <param name="pad">D-pad left mutes the route's ping; null for no toggle.</param>
    /// <param name="nameOf">CoreTOC name of an actor SNO, for the log.</param>
    /// <param name="log">Debug sink for start, point and stop lines; null when not debugging.</param>
    /// <param name="clock">Time since start; null for a stopwatch.</param>
    public QuestRouteBridge(
        IDungeonFeed feed, IReadOnlyList<LoadedQuestRoute> routes, GuidePingPlayer ping, ISpeechSink speech,
        LanguageSetting? language = null, IGuideTogglePad? pad = null, Func<int, string?>? nameOf = null, Action<string>? log = null,
        Func<TimeSpan>? clock = null)
    {
        var stopwatch = Stopwatch.StartNew();
        _clock = clock ?? (() => stopwatch.Elapsed);
        _routes = routes;
        _ping = ping;
        _speech = speech;
        _language = language ?? new LanguageSetting();
        _nameOf = nameOf ?? (_ => null);
        _log = log;

        if (feed.CurrentWorld is { } startWorld) EnterWorld(startWorld.Name); // app started mid-world
        feed.WorldChanged += (_, name, _) => { lock (_gate) EnterWorld(name); };
        feed.ActorsUpdated += actors => { lock (_gate) OnActors(actors); };
        feed.PlayerMoved += p => { lock (_gate) OnPlayer(new Vector2(p.X, p.Y)); };
        if (pad is not null) pad.DpadLeftPressed += OnTogglePressed;
    }

    private void EnterWorld(string worldName)
    {
        Stop();
        _finished.Clear();
        _awaitingReturn.Clear();
        _player = null;
        _worldRoutes = [.. _routes.Where(r => r.Route.WorldName == worldName)];
    }

    private void OnActors(IReadOnlyList<ActorState> actors)
    {
        if (_active is { } active)
        {
            _lead = NearestLead(active, actors);
            if (_player is { } now) Lead(now);
            return;
        }
        if (_player is not { } player) return;
        foreach (var route in _worldRoutes.Where(r => !_finished.Contains(r.Route.Name) && !_awaitingReturn.Contains(r.Route.Name)
            && InArea(r, player)))
        {
            if (actors.FirstOrDefault(a => route.ActivationSnos.Contains(a.ActorSno) && (!route.Route.StartWhenUsed || a.Operated)
                && AtStartOrPoint(route, new Vector2(a.X, a.Y))) is not { } seen) continue;
            Start(route, $"actor {_nameOf(seen.ActorSno) ?? seen.ActorSno.ToString()} at ({seen.X:F1},{seen.Y:F1})");
            return;
        }
    }

    // The nearest live actor of the route's lead SNO to the player; null when the route has none or he isn't in view.
    private Vector2? NearestLead(LoadedQuestRoute route, IReadOnlyList<ActorState> actors)
    {
        if (route.LeadSno is not { } sno || _player is not { } player) return null;
        return actors.Where(a => a.ActorSno == sno).Select(a => new Vector2(a.X, a.Y))
            .OrderBy(p => Vector2.DistanceSquared(p, player)).Cast<Vector2?>().FirstOrDefault();
    }

    private void OnPlayer(Vector2 player)
    {
        _player = player;
        _awaitingReturn.RemoveWhere(name => _worldRoutes.FirstOrDefault(r => r.Route.Name == name) is not { } r || !InArea(r, player));
        if (_active is null)
        {
            var atStart = _worldRoutes.FirstOrDefault(r =>
                r.Route.Quest is not null && !_finished.Contains(r.Route.Name) && Vector2.Distance(player, r.Start) <= StartRadius);
            if (atStart is null) return;
            Start(atStart, "player at the quest marker");
        }
        Lead(player);
    }

    private void Start(LoadedQuestRoute route, string reason)
    {
        _active = route;
        bool inOrder = route.Route.Kind == RouteKind.Pentagram;
        _guide = new RouteGuide(route.Start, route.Path, route.Route.ReachUnits ?? (route.Route.Kind == RouteKind.Shelters ? ReachRadius : TrailReachRadius), inOrder);
        if (_resumeAt.TryGetValue(route.Route.Name, out int resume)) _guide.StartAt(resume);
        _startedAt = _guide.Reached;
        _sectionEndAt = null;
        if (_player is { } player && !inOrder) // a pentagram is traced from its first point
        {
            _guide.JoinAt(player);
            if (Holds(route) && _guide.Reached > 0 && Vector2.Distance(player, route.Path[_guide.Reached - 1]) <= HoldRadius)
                _holdAt = route.Path[_guide.Reached - 1]; // started while waiting at a point
        }
        Log($"ROUTE {route.Route.Name} started ({reason}), next point {_guide.Reached + 1} of {_guide.Count}");
        _speech.Speak(AppStrings.For(_language.Current).RouteStarted(route.Route.Kind), interrupt: false);
        if (_player is { } now) Lead(now);
    }

    private void Lead(Vector2 player)
    {
        if (_active is not { } route || _guide is not { } guide) return;
        if (!InArea(route, player))
        {
            Log($"ROUTE {route.Route.Name} stopped: player left its area at ({player.X:F1},{player.Y:F1})");
            Stop();
            return;
        }

        if (guide.Update(player))
        {
            Log($"ROUTE {route.Route.Name} reached point {guide.Reached} of {guide.Count} at ({player.X:F1},{player.Y:F1})");
            var strings = AppStrings.For(_language.Current);
            if ((guide.Reached <= route.Points.Count
                    ? strings.RoutePointReached(route.Route.Kind, guide.Reached, route.Points.Count)
                    : strings.RouteEndReached(route.Route.Kind)) is { } spoken)
            {
                if (!_muted) _ping.PlayArrived();
                _speech.Speak(spoken, interrupt: false);
            }
            if (guide.Finished)
            {
                _finished.Add(route.Route.Name);
                _resumeAt.Remove(route.Route.Name);
                Stop();
                return;
            }
            if (Holds(route)) _holdAt = route.Path[guide.Reached - 1];
            if (SectionEnds(route).Contains(guide.Reached))
            {
                _sectionEndAt = _clock();
                Log($"ROUTE {route.Route.Name} end of a part at point {guide.Reached}: waiting for the quest");
            }
        }
        if (_sectionEndAt is { } partEnd)
        {
            if (_clock() - partEnd < SectionWait) { _ping.Silence(); return; }
            _sectionEndAt = null;
            Log($"ROUTE {route.Route.Name} the quest did not move on: leading on to point {guide.Reached + 1} of {guide.Count}");
        }

        if (_holdAt is { } hold && Vector2.Distance(player, hold) > HoldRadius)
        {
            _holdAt = null;
        _sectionEndAt = null;
            Log($"ROUTE {route.Route.Name} leading on to point {guide.Reached + 1} of {guide.Count}");
        }
        if (_muted || _holdAt is not null || guide.Target is not { } target) { _ping.Silence(); return; }
        // The quest goes on along the companion's path, so while he is in view the ping leads to him, not to the next point.
        if (_lead is { } lead && Vector2.Distance(player, lead) > LeadCloseRadius) target = lead;
        bool following = _lead is not null && target == _lead;
        if (following != _followingLead)
        {
            _followingLead = following;
            Log($"ROUTE {route.Route.Name} {(following ? "following the lead actor" : "lead actor out of view: leading to the next point")}");
        }
        var (right, up) = ScreenDirections.ToScreen(target.X - player.X, target.Y - player.Y);
        _ping.Aim(right, up, Vector2.Distance(player, target));
    }

    private static bool Holds(LoadedQuestRoute route) => route.Route.Kind == RouteKind.Shelters;

    // The point counts at which a part of the route ends (the last point's excluded: the route ends there); empty for one part.
    private static IReadOnlyList<int> SectionEnds(LoadedQuestRoute route)
    {
        if (route.Route.Sections is not { } sections || sections.Sum() != route.Points.Count) return [];
        var ends = new List<int>();
        int end = 0;
        foreach (int count in sections.SkipLast(1)) ends.Add(end += count);
        return ends;
    }

    /// <summary>A followed quest moved on (GameSession.QuestMovedOn): a part-wise route walked into stops, to go on with its next part
    /// once the player has been away and comes back. The quest moving on as the route starts (the sacrifice used) leaves it be.</summary>
    public void OnQuestMovedOn()
    {
        lock (_gate)
        {
            if (_active is not { } route || _guide is not { } guide || route.Route.Sections is null || guide.Reached <= _startedAt) return;
            int resume = SectionEnds(route).FirstOrDefault(end => end >= guide.Reached, route.Points.Count);
            Log($"ROUTE {route.Route.Name} stopped: the quest moved on at point {guide.Reached}; next time from point {resume + 1}");
            if (resume >= route.Points.Count)
            {
                _finished.Add(route.Route.Name);
                _resumeAt.Remove(route.Route.Name);
            }
            else
            {
                _resumeAt[route.Route.Name] = resume;
                _awaitingReturn.Add(route.Route.Name);
            }
            Stop();
        }
    }

    private static bool InArea(LoadedQuestRoute route, Vector2 player) =>
        Vector2.Distance(player, route.Start) <= AreaRadius || route.Path.Any(p => Vector2.Distance(player, p) <= AreaRadius);

    private static bool AtStartOrPoint(LoadedQuestRoute route, Vector2 at) =>
        Vector2.Distance(at, route.Start) <= StartRadius || route.Points.Any(p => Vector2.Distance(at, p) <= StartRadius);

    private void Stop()
    {
        _active = null;
        _guide = null;
        _holdAt = null;
        _lead = null;
        _followingLead = false;
        _muted = false; // the mute is for the route leading now: the next one starts audible, as its announcement says
        _ping.Silence();
    }

    private void OnTogglePressed()
    {
        lock (_gate)
        {
            if (_active is null) return;
            _muted = !_muted;
            var strings = AppStrings.For(_language.Current);
            Log($"ROUTE {_active.Route.Name} {(_muted ? "muted" : "unmuted")}");
            _speech.Speak(_muted ? strings.GuideOff : strings.GuideOn, interrupt: true);
            if (_muted) _ping.Silence();
            else if (_player is { } player) Lead(player);
        }
    }

    private void Log(string message) => _log?.Invoke($"[{_clock().TotalSeconds,7:F1}s] {message}");
}
