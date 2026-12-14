using System.Numerics;
using D4Assist.Navigation;
using D4Data.Readers;
using D4Memory.Actors;
using D4Memory.Safety;
using D4Memory.Pools;
using D4Memory.Scan;
using D4Memory.Ui;
using D4Memory.SceneRoute;

namespace D4Assist.Game;

/// <summary>
/// Production IDungeonSessionReader: opens the game process read-only, locates the main module and the
/// static player record once, then serves cheap repeated reads (research/client-memory.md §1/§3).
/// </summary>
public sealed class LiveDungeonSessionReader : IDungeonSessionReader
{
    // Matches D4MemScan's Commands/GameData.MainModuleFileName — the exe's on-disk file name, next to
    // the install directory each command/session is pointed at.
    public const string ExecutableFileName = "Diablo IV.exe";

    private readonly ProcessReader _process;
    private readonly CandidateIndex _candidates;
    private GameBuildOffsets? _offsets;
    private DateTime _nextSceneRecordCheck = DateTime.MinValue;
    private readonly long _moduleBase;
    private readonly ModuleRange _module;
    private readonly MenuScreenTracker? _menus;
    private readonly long _positionAddress;
    private readonly Func<int, bool> _readsFlags;
    private readonly int _playerActorSno;
    private readonly ActiveQuests? _activeQuests;
    private readonly int _worldSno;
    // Where each scene was placed this visit (tile reads), to land scene-local quest markers in the world.
    private readonly Dictionary<int, List<(Vector3 Wp, Quaternion Q)>> _placements = [];
    private readonly SceneLayerPlacement _layers;
    private IReadOnlyList<PlacedMarker> _questPlaces = [];
    private IReadOnlyList<PlacedMarker> _markedPlaces = [];
    private IReadOnlySet<PlacedMarker> _hiddenPlaces = new HashSet<PlacedMarker>();
    private readonly BlueprintPlacement _blueprints = new();
    private IReadOnlyList<(int Sno, Vector3 Position, bool Marked)> _questGizmosAhead = [];
    // The places of a sub-quest whose phase can't be read, by step (QuestNames.Steps, 1 first).
    private IReadOnlyList<(PlacedMarker Marker, int Step)> _stepPlaces = [];
    private IReadOnlySet<int> _questActorSnos = new HashSet<int>();
    private readonly Func<int, IReadOnlyList<TileActor>>? _tileGizmos;
    private readonly MapMarkerTracker? _mapMarkers;
    private readonly ConversationAddresses? _conversations;
    private readonly uint _build;
    private readonly IReadOnlyList<MemoryRegion> _moduleData;
    private bool _actorFailureLogged;
    private AcdFlagReader? _flags;
    private bool _flagsMissing;
    private uint? _playerAcdId;
    private readonly ReadHealth? _health;
    private readonly SwitchStateLog? _switches;
    private readonly Func<int, int?>? _questOwner;
    private readonly Func<int, bool> _staysPut;
    private readonly SteadyInvulnerability _invulnerability = new();
    private readonly HashSet<(int ActorSno, uint Quest)> _offersLogged = [];

    // The actors' flags, plus the player's cinematic flag and life.
    private static readonly string[] AcdNames =
        [.. ActorFilter.AcdFlags, AcdFlagReader.RtcPlaying, AcdFlagReader.HitpointsCur, AcdFlagReader.HitpointsMaxTotal];

    // Read when the game's table has them, never reported missing: the player's level and experience (ExperienceAnnouncer).
    private static readonly string[] ExperienceAcdNames =
        [AcdFlagReader.Level, AcdFlagReader.LevelCap, AcdFlagReader.ExperienceNextLo, AcdFlagReader.ExperienceNextHi,
         AcdFlagReader.ParagonLevel, AcdFlagReader.ParagonExperienceNextLo, AcdFlagReader.ParagonExperienceNextHi];

    // With the switch log, its attributes too, when the game's table has them.
    private static readonly string[] DiagnosticAcdNames = [.. AcdNames, .. SwitchStateLog.Attributes.Except(AcdNames)];

    private LiveDungeonSessionReader(
        ProcessReader process, CandidateIndex candidates, GameBuildOffsets? offsets, ModuleRange module, long positionAddress, MenuScreenTracker? menus,
        Func<int, bool> readsFlags, int playerActorSno, Func<int, IReadOnlyList<QuestPhaseObjects>>? questMarkers,
        ConversationAddresses? conversations, uint build, IReadOnlyList<MemoryRegion> moduleData, int worldSno,
        Func<QuestSearchArea, IReadOnlyList<int>>? questsHere, ReadHealth? health, SwitchStateLog? switches,
        Func<int, IReadOnlyList<TileActor>>? tileGizmos, MapMarkerTracker? mapMarkers, Func<int, int?>? questOwner,
        QuestPhaseHistory? questHistory, Func<int, bool>? staysPut,
        SceneLayerPlacement? layers, PlayerRecordLayout? recordLayout = null)
    {
        _recordLayout = recordLayout ?? PlayerRecordLayout.Known;
        _questOwner = questOwner;
        _staysPut = staysPut ?? (_ => false);
        _layers = layers ?? new SceneLayerPlacement(Console.WriteLine);
        _health = health;
        _switches = switches;
        _tileGizmos = tileGizmos;
        _mapMarkers = mapMarkers;
        (_conversations, _build, _moduleData) = (conversations, build, moduleData);
        _worldSno = worldSno;
        _readsFlags = readsFlags;
        _playerActorSno = playerActorSno;
        _activeQuests = questMarkers is null ? null : new ActiveQuests(process, moduleData, questMarkers, questsHere, worldSno: worldSno, history: questHistory);
        _process = process;
        _candidates = candidates;
        _offsets = offsets;
        _moduleBase = module.Base;
        _module = module;
        _menus = menus;
        _positionAddress = positionAddress;
        if (health is not null)
            health.Diagnostics = () => _offsets is { } known
                ? GameDiagnostics.Describe(_process, _moduleBase, known)
                : ["no game object found: no pools, rooms or actors (see the Memory: line above)"];
    }

    /// <summary>Throws InvalidOperationException when the game isn't running, and GameUnreadableException with the reason when
    /// the process can't be read, the module can't be located, or no live player record is in this world yet.</summary>
    /// <param name="readsFlags">True for an actor SNO whose ACD flags are read (gizmos and NPCs); null reads none.</param>
    /// <param name="questMarkers">The objects each phase of a quest names (QuestScriptMarkerReader.PhaseObjects); null ignores quests.</param>
    /// <param name="questsHere">The quests with markers in the world, its placed scenes or on the loaded actors
    /// (QuestScriptMarkerReader), followed with the tracked ones while in progress; null for none.</param>
    /// <param name="health">Told whether the addresses, rooms, actors, attributes and menus read; null checks nothing.</param>
    /// <param name="isActorSno">True for an actor SNO the game files hold; with it the structure layout is checked live
    /// (LayoutDiscovery), null keeps it as known.</param>
    /// <param name="switches">Debug log of the multi-use switches' state signals, one per world session; null for none.</param>
    /// <param name="tileGizmos">The gizmos a scene places that a quest may name by SNO (TileActorReader.In); null for none.</param>
    /// <param name="mapMarkers">The client's map-marker list, where server-placed objectives stand (doors, levers); null for none.</param>
    /// <param name="questOwner">The quest a quest chest belongs to by name (QuestOwnerIndex); it stays locked while that quest is not
    /// followed. Null for none.</param>
    /// <param name="questHistory">The last phase of each quest read in any world, shared by every world session; null for this one's own.</param>
    /// <param name="layers">Which tile carries each scene layer in this world, shared with the exploration save; null for this session's own.</param>
    public static LiveDungeonSessionReader? TryOpen(
        string installPath, CandidateIndex candidates, IReadOnlySet<int> playerActorSnos, int worldSno, IReadOnlySet<int> sceneSnos,
        MenuScreenTracker? menus = null, Func<int, bool>? readsFlags = null, Func<int, IReadOnlyList<QuestPhaseObjects>>? questMarkers = null,
        ConversationAddresses? conversations = null, Func<QuestSearchArea, IReadOnlyList<int>>? questsHere = null,
        ReadHealth? health = null, Func<int, bool>? isActorSno = null, SwitchStateLog? switches = null,
        Func<int, IReadOnlyList<TileActor>>? tileGizmos = null, MapMarkerTracker? mapMarkers = null, Func<int, int?>? questOwner = null,
        QuestPhaseHistory? questHistory = null, Func<int, bool>? staysPut = null,
        SceneLayerPlacement? layers = null)
    {
        ProcessReader process;
        using (var game = ProcessLocator.Find()) // InvalidOperationException when the game isn't running; caller decides how to react
        {
            try { process = ProcessReader.Open(game.Id); }
            catch (InvalidOperationException e) { throw new GameUnreadableException(e.Message); }
        }
        if (!process.KnowsResidentPages) Console.WriteLine("Memory: the game refused to say which pages are in RAM; scans read them all.");
        // Any failure from here on (the exe locked by an update, a read that throws) must not leak the process handle.
        try
        {
            return OpenWith(process, installPath, candidates, playerActorSnos, worldSno, sceneSnos, menus, readsFlags, questMarkers,
                conversations, questsHere, health, isActorSno, switches, tileGizmos, mapMarkers, questOwner, questHistory, staysPut,
                layers);
        }
        catch
        {
            process.Dispose();
            throw;
        }
    }

    private static LiveDungeonSessionReader OpenWith(
        ProcessReader process, string installPath, CandidateIndex candidates, IReadOnlySet<int> playerActorSnos, int worldSno,
        IReadOnlySet<int> sceneSnos, MenuScreenTracker? menus, Func<int, bool>? readsFlags,
        Func<int, IReadOnlyList<QuestPhaseObjects>>? questMarkers, ConversationAddresses? conversations,
        Func<QuestSearchArea, IReadOnlyList<int>>? questsHere, ReadHealth? health, Func<int, bool>? isActorSno,
        SwitchStateLog? switches, Func<int, IReadOnlyList<TileActor>>? tileGizmos, MapMarkerTracker? mapMarkers, Func<int, int?>? questOwner,
        QuestPhaseHistory? questHistory, Func<int, bool>? staysPut,
        SceneLayerPlacement? layers)
    {
        string exePath = Path.Combine(installPath, ExecutableFileName);
        // A store that keeps the exe outside the data root: identify the module by the running game's own file.
        if (!File.Exists(exePath) && ProcessLocator.ExecutablePath() is { } runningExe) exePath = runningExe;
        s_isActorSno ??= isActorSno;
        var regions = process.ImageRegions();
        var modules = ModuleLocator.LocateAll(regions, process, exePath);
        uint build = PeHeaderReader.ReadFromFile(exePath).TimeDateStamp;
        if (modules.Count == 0)
            throw new GameUnreadableException($"game module not found in the process (installed exe build 0x{build:X8}).");

        PlayerRecordHit? player = null;
        ModuleRange liveModule = default;
        foreach (var module in modules)
        {
            var hit = FindLivePlayerRecord(
                process, ModuleLocator.WritableRegionsAt(regions, module.Base), playerActorSnos, worldSno, sceneSnos);
            if (hit is null) continue;
            (player, liveModule) = (hit, new ModuleRange(module.Base, module.SizeOfImage));
            break;
        }
        // An update that rearranged the player record: the player actors' positions in the RActor pool (found without the record)
        // lead to it, and to its new layout (research/client-memory.md §3, §6).
        var recordLayout = PlayerRecordLayout.Known;
        if (player is null && FindMovedPlayerRecord(process, regions, modules, build, playerActorSnos, worldSno, sceneSnos) is { } moved)
        {
            (player, liveModule, recordLayout) = moved;
            Console.WriteLine($"Memory: the player record moved its fields: scene {recordLayout.SceneSno}, world {recordLayout.WorldSno}, " +
                $"actor {recordLayout.ActorSno} bytes from the position (known {PlayerRecordLayout.Known.SceneSno}, " +
                $"{PlayerRecordLayout.Known.WorldSno}, {PlayerRecordLayout.Known.ActorSno}).");
        }
        if (player is not { } found)
        {
            string records = DescribePlayerRecords(process, regions, modules, playerActorSnos, worldSno, sceneSnos);
            throw new GameUnreadableException($"player not found in world {worldSno}; {records}");
        }

        string playerCopy = $"0x{liveModule.Base:X}";
        var (offsets, offsetsModule, addresses) = FindOffsets(process, regions, liveModule, modules, build);
        // The menus, conversations and quest phases are read in the copy that holds the game object too, and so is the player
        // record when that copy has it.
        if (offsets is not null && offsetsModule.Base != liveModule.Base)
        {
            if (FindLivePlayerRecord(process, ModuleLocator.WritableRegionsAt(regions, offsetsModule.Base), playerActorSnos, worldSno, sceneSnos)
                is { } there)
                (found, playerCopy) = (there, $"0x{offsetsModule.Base:X}");
            liveModule = offsetsModule;
        }
        Console.WriteLine($"Memory: player actor {found.ActorSno} in copy {playerCopy} " +
            $"(of {string.Join(", ", modules.Select(m => $"0x{m.Base:X}"))}), game build 0x{build:X8}, {addresses}" +
            (offsets is null ? " (no rooms, radar walls or actor sounds)." : "."));
        health?.Report(ReadCheck.Addresses, offsets is not null, addresses);
        if (offsets is not null && isActorSno is not null) offsets = LayoutFor(process, liveModule, build, offsets, found, isActorSno);
        return new LiveDungeonSessionReader(
            process, candidates, offsets, liveModule, found.PositionAddress, menus, readsFlags ?? (_ => false), found.ActorSno, questMarkers,
            conversations, build, ModuleLocator.WritableRegionsAt(regions, liveModule.Base), worldSno, questsHere, health, switches, tileGizmos, mapMarkers,
            questOwner, questHistory, staysPut,
            layers, recordLayout);
    }

    private static (PlayerRecordHit Hit, ModuleRange Module, PlayerRecordLayout Layout)? FindMovedPlayerRecord(
        ProcessReader process, IReadOnlyList<MemoryRegion> regions, List<MainModule> modules, uint build, IReadOnlySet<int> playerActorSnos,
        int worldSno, IReadOnlySet<int> sceneSnos)
    {
        var buffer = new byte[RegionWindows.DefaultWindowBytes];
        foreach (var module in modules)
        {
            var range = new ModuleRange(module.Base, module.SizeOfImage);
            if (OffsetsFor(process, regions, range, build, search: false, out _) is not { } offsets) continue;
            if (!PoolContainer.TryOpen(process, module.Base, offsets, offsets.Actor, out var pool)) continue;
            var positions = new List<Vector3>();
            var slot = new byte[offsets.ActorFields.Position + 12];
            foreach (var (address, _) in pool.OccupiedSlots())
            {
                if (!process.TryRead(address, slot, slot.Length)) continue;
                if (!playerActorSnos.Contains(BitConverter.ToInt32(slot, offsets.ActorFields.ActorSno))) continue;
                positions.Add(new Vector3(BitConverter.ToSingle(slot, offsets.ActorFields.Position),
                    BitConverter.ToSingle(slot, offsets.ActorFields.Position + 4), BitConverter.ToSingle(slot, offsets.ActorFields.Position + 8)));
            }
            if (positions.Count == 0) continue;
            foreach (var region in ModuleLocator.WritableRegionsAt(regions, module.Base))
                foreach (var (address, data) in RegionWindows.ReadRegion(process, region, buffer))
                    foreach (var (at, layout) in PlayerRecordLayout.Find(data.Span, address, worldSno, playerActorSnos, sceneSnos, positions))
                    {
                        var around = new byte[PlayerRecordLayout.WindowBytes];
                        if (!process.TryRead(at - PlayerRecordLayout.Reach, around, around.Length)) continue;
                        var (scene, world, actor, position) = layout.Parse(around);
                        return (new PlayerRecordHit(at, scene, world, actor, position, 0, 1), range, layout);
                    }
        }
        return null;
    }

    // The game maps its image more than once (research/client-memory.md §6), and the copy that holds the game object pointer
    // is not always the one the player record is found in (live 2026-10-01: the player in the first copy, G only in another).
    // A copy can hold G and still not be the one the game runs at (live 2026-10-05: the mapped view had G at the image's RVA
    // but no attribute table, and 0/89 screens), because the attribute names and the screen records point into the running
    // copy: the first copy where the whole discovery succeeds wins, and a copy with G alone only when none does.
    private static (GameBuildOffsets? Offsets, ModuleRange Module, string Report) FindOffsets(
        ProcessReader process, IReadOnlyList<MemoryRegion> regions, ModuleRange playerModule, List<MainModule> modules, uint build)
    {
        var misses = new List<string>();
        (GameBuildOffsets Offsets, ModuleRange Module, string Report)? partial = null;
        var copies = modules.Select(m => new ModuleRange(m.Base, m.SizeOfImage)).OrderBy(m => m.Base == playerModule.Base ? 0 : 1).ToList();
        // First the known offsets in every copy (milliseconds); the search through every pointer (seconds, up to a minute in
        // a copy without G) only when no copy has G where the layout says, after an update moved it (§6).
        foreach (bool search in new[] { false, true })
        {
            misses.Clear();
            foreach (var module in copies)
            {
                var offsets = OffsetsFor(process, regions, module, build, search, out string report);
                // Addresses kept from an earlier session that no longer open the actor pools were found at a bad moment
                // (a loading screen, a G that was being rebuilt): they are searched again instead of being kept for the run.
                if (offsets is not null && report == "known" && !PoolsOpen(process, module.Base, offsets))
                {
                    Forget(build, module.Base);
                    offsets = OffsetsFor(process, regions, module, build, search, out report);
                    report = $"searched again, the kept ones read no pool: {report}";
                }
                misses.Add($"0x{module.Base:X}: {report}");
                if (offsets is null) continue;
                string found = $"addresses in 0x{module.Base:X}: {report}";
                if (offsets.Acd is not null)
                    return (offsets, module, misses.Count > 1 ? $"{found} (passed over {string.Join("; ", misses[..^1])})" : found);
                partial ??= (offsets, module, found);
            }
            if (partial is not null) break;
        }
        return partial ?? (null, playerModule, string.Join("; ", misses));
    }

    // The structure layout holds for the whole build: checked once per build and copy, when the pools could be read.
    private static readonly Dictionary<(uint Build, long Base), GameBuildOffsets> CheckedLayouts = [];

    private static GameBuildOffsets LayoutFor(
        ProcessReader process, ModuleRange module, uint build, GameBuildOffsets offsets, PlayerRecordHit player, Func<int, bool> isActorSno)
    {
        lock (CheckedLayouts)
        {
            if (CheckedLayouts.TryGetValue((build, module.Base), out var known)) return known;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var checkedOffsets = LayoutDiscovery.CheckLive(
                process, module.Base, offsets, player.Position, player.ActorSno, isActorSno, out string report, out bool conclusive);
            Console.WriteLine($"Layout: {report} ({clock.ElapsedMilliseconds} ms).");
            if (conclusive) CheckedLayouts[(build, module.Base)] = checkedOffsets;
            return checkedOffsets;
        }
    }

    // A scene record that moved in its slot, found by LayoutDiscovery the first time the route reads no room.
    private static readonly Dictionary<(uint Build, long Base), int> SceneRecordOffsets = [];

    // The addresses hold for the whole build, so they are searched once per build and module copy and kept for later sessions.
    private static readonly Dictionary<(uint Build, long Base), GameBuildOffsets> DiscoveredByBuild = [];

    // Tells the pools apart by their slots should an update strip the containers' names (GameObjectContainers.ByContent).
    private static Func<int, bool>? s_isActorSno;

    // The RActor and ACD pools open with these offsets (they always do in the world, where sessions start).
    private static bool PoolsOpen(IMemoryReader memory, long moduleBase, GameBuildOffsets offsets) =>
        PoolContainer.TryOpen(memory, moduleBase, offsets, offsets.Actor, out _)
        && (offsets.Acd is not { } acd || PoolContainer.TryOpen(memory, moduleBase, offsets, acd.Pool, out _));

    private static void Forget(uint build, long moduleBase)
    {
        lock (DiscoveredByBuild) DiscoveredByBuild.Remove((build, moduleBase));
        lock (CheckedLayouts) CheckedLayouts.Remove((build, moduleBase));
        lock (SceneRecordOffsets) SceneRecordOffsets.Remove((build, moduleBase));
    }

    // A copy the full search found nothing in, and when: not searched again for a while (a minute each time otherwise), but
    // searched again later, since a search in a loading screen can miss the containers that are there in the world.
    private static readonly Dictionary<(uint Build, long Base), DateTime> SearchedWithoutG = [];
    private static readonly TimeSpan SearchAgainAfter = TimeSpan.FromMinutes(10);

    private static GameBuildOffsets? OffsetsFor(
        ProcessReader process, IReadOnlyList<MemoryRegion> regions, ModuleRange module, uint build, bool search, out string report)
    {
        lock (DiscoveredByBuild)
        {
            if (DiscoveredByBuild.TryGetValue((build, module.Base), out var known)) { report = "known"; return known; }
            if (search && SearchedWithoutG.TryGetValue((build, module.Base), out var searched) && DateTime.UtcNow - searched < SearchAgainAfter)
            {
                report = "searched recently, no game object";
                return null;
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var offsets = BuildOffsetsDiscovery.Discover(process, regions, module, out report, search, s_isActorSno);
            report += $" ({clock.ElapsedMilliseconds} ms)";
            if (offsets is not null) DiscoveredByBuild[(build, module.Base)] = offsets;
            else if (search) SearchedWithoutG[(build, module.Base)] = DateTime.UtcNow;
            return offsets;
        }
    }

    // Which field stops the match: the log line stays the same while walking unless that changes.
    private static string DescribePlayerRecords(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> regions, List<MainModule> modules, IReadOnlySet<int> playerActorSnos,
        int worldSno, IReadOnlySet<int> sceneSnos)
    {
        var buffer = new byte[RegionWindows.DefaultWindowBytes];
        var hits = new List<PlayerRecordHit>();
        foreach (var module in modules)
            foreach (var region in ModuleLocator.WritableRegionsAt(regions, module.Base))
                foreach (var (address, data) in RegionWindows.ReadRegion(memory, region, buffer))
                    hits.AddRange(PlayerRecordMatcher.FindLooseHits(data.Span, address, playerActorSnos));
        if (hits.Count == 0) return $"no record holds a player actor ({playerActorSnos.Count} known).";

        var described = hits.OrderByDescending(PlayerRecordMatcher.IsLive).Take(3).Select(h =>
            $"world {h.WorldSno}{(h.WorldSno == worldSno ? "" : " (differs)")}, " +
            (sceneSnos.Contains(h.SceneSno) ? "scene known" : $"scene {h.SceneSno} unknown") +
            $", actor {h.ActorSno}, flag {h.TrailingWord}");
        return $"{hits.Count} candidate record(s): " + string.Join("; ", described) + ".";
    }

    private static PlayerRecordHit? FindLivePlayerRecord(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> regions, IReadOnlySet<int> playerActorSnos, int worldSno,
        IReadOnlySet<int> sceneSnos)
    {
        var buffer = new byte[RegionWindows.DefaultWindowBytes];
        foreach (var region in regions)
            foreach (var (address, data) in RegionWindows.ReadRegion(memory, region, buffer))
                foreach (var hit in PlayerRecordMatcher.FindHits(data.Span, address, playerActorSnos, worldSno, sceneSnos))
                    if (PlayerRecordMatcher.IsLive(hit))
                        return hit;
        return null;
    }

    // The player record's layout: the known one, or the one PlayerRecordLayout.Find derived after an update moved its fields.
    private readonly PlayerRecordLayout _recordLayout;

    public PlayerState? ReadPlayer()
    {
        if (_recordLayout != PlayerRecordLayout.Known)
        {
            var around = new byte[PlayerRecordLayout.WindowBytes];
            if (!_process.TryRead(_positionAddress - PlayerRecordLayout.Reach, around, around.Length)) return null;
            var (scene, _, _, position) = _recordLayout.Parse(around);
            return new PlayerState(position.X, position.Y, position.Z, scene);
        }
        var buffer = new byte[PlayerSampleWindow.WindowSize];
        long windowStart = _positionAddress - PlayerSampleWindow.PositionOffsetInWindow;
        if (!_process.TryRead(windowStart, buffer, buffer.Length)) return null;

        var sample = PlayerSampleWindow.Parse(buffer);
        return new PlayerState(sample.Position.X, sample.Position.Y, sample.Position.Z, sample.SceneSno);
    }

    public IReadOnlyList<TileState>? ReadTilesViaRoute()
    {
        if (_offsets is not { } offsets) return null;
        lock (SceneRecordOffsets)
            if (SceneRecordOffsets.TryGetValue((_build, _moduleBase), out int recordOffset) && recordOffset != offsets.SceneRecordOffset)
                _offsets = offsets = offsets with { SceneRecordOffset = recordOffset };
        bool read = SceneRouteReader.TryRead(_process, _moduleBase, offsets, _candidates, out var hits);
        if (read && hits.Count == 0 && DateTime.UtcNow >= _nextSceneRecordCheck) CheckSceneRecord(offsets);
        _health?.Report(ReadCheck.Rooms, read && hits.Count > 0, read ? "the scene route holds no known room" : "the scene route is unreadable");
        return read ? ToTileStates(hits) : null;
    }

    // While the route reads no room, every SceneRecordCheckInterval: a scene record that moved in its slot is found again.
    private static readonly TimeSpan SceneRecordCheckInterval = TimeSpan.FromSeconds(10);

    private void CheckSceneRecord(GameBuildOffsets offsets)
    {
        _nextSceneRecordCheck = DateTime.UtcNow + SceneRecordCheckInterval;
        if (LayoutDiscovery.CheckSceneRecordLive(_process, _moduleBase, offsets, _candidates) is not { } found) return;
        if (found == offsets.SceneRecordOffset) return;
        Console.WriteLine($"Layout: scene record MOVED 0x{offsets.SceneRecordOffset:X} -> 0x{found:X}.");
        lock (SceneRecordOffsets) SceneRecordOffsets[(_build, _moduleBase)] = found;
    }

    // From the last menu read (same poll, just after the conversation read); checks the dialogue menu's address.
    private bool? _npcScreenOpen;

    public ConversationSnapshot? ReadConversation()
    {
        if (_conversations is null) return null;
        _conversations.SearchIfDue(_process, _moduleData, _module, _build, _npcScreenOpen);
        return _conversations.Read(_process, _moduleBase, _build, _npcScreenOpen);
    }

    public IReadOnlyList<string>? ReadMenus()
    {
        if (_menus is null) return null;
        var open = _menus.Read(_process, _module);
        _npcScreenOpen = open?.Contains(MenuScreens.NpcInteraction);
        _health?.Report(ReadCheck.Menus, open is not null, "no watched menu screen located");
        return open;
    }

    // The player's RTC Playing flag (research/runtime-signals.md §2); the ACD id comes from the last actor read.
    public bool? ReadCinematic() =>
        _flags is { } flags && _playerAcdId is { } acd && flags.Known.Contains(AcdFlagReader.RtcPlaying)
            ? flags.Values(acd).ContainsKey(AcdFlagReader.RtcPlaying)
            : null;

    // The player's life (ACD Hitpoints_Cur of Hitpoints_Max_Total); the ACD id comes from the last actor read. A dead player's
    // Hitpoints_Cur is 0, so unset: life 0.
    public PlayerLife? ReadLife()
    {
        if (_flags is not { } flags || _playerAcdId is not { } acd || !flags.Known.Contains(AcdFlagReader.HitpointsMaxTotal)) return null;
        var numbers = flags.Numbers(acd);
        return numbers.TryGetValue(AcdFlagReader.HitpointsMaxTotal, out float max) && max > 0
            ? new PlayerLife(numbers.GetValueOrDefault(AcdFlagReader.HitpointsCur), max)
            : null;
    }

    // The player's level and the experience left to the next one (ACD Level, Level_Cap, Experience_Next_Lo/Hi and their paragon
    // counterparts); the ACD id comes from the last actor read.
    public PlayerExperience? ReadExperience()
    {
        if (_flags is not { } flags || _playerAcdId is not { } acd || !flags.Known.Contains(AcdFlagReader.ExperienceNextLo)) return null;
        var read = flags.Integers(acd);
        if (read.Count == 0) return null;
        long Wide(string lo, string hi) => (read.GetValueOrDefault(hi) << 32) | read.GetValueOrDefault(lo);
        return new PlayerExperience(
            (int)read.GetValueOrDefault(AcdFlagReader.Level), Wide(AcdFlagReader.ExperienceNextLo, AcdFlagReader.ExperienceNextHi),
            (int)read.GetValueOrDefault(AcdFlagReader.ParagonLevel),
            Wide(AcdFlagReader.ParagonExperienceNextLo, AcdFlagReader.ParagonExperienceNextHi),
            (int)read.GetValueOrDefault(AcdFlagReader.LevelCap));
    }

    // The player's own record: the closest one with the player's actor SNO (another player of the same class can be near).
    private RActorRecord? PlayerRecord(IReadOnlyList<RActorRecord> records, PlayerState? p) =>
        p is not null
            ? records.Where(r => r.ActorSno == _playerActorSno && r.AcdId != RActorRecord.NoAcd)
                .OrderBy(r => Vector2.DistanceSquared(new(r.Position.X, r.Position.Y), new(p.X, p.Y))).Select(r => (RActorRecord?)r).FirstOrDefault()
            : null;

    // The player record and the player's RActor are written at different moments; a moved field reads garbage far away.
    private const float OwnActorReach = 5f;

    // The actor pool reads right when the player's own actor is in it, where the player record says the player is.
    private void ReportOwnActor(RActorRecord? self, PlayerState? p, int count)
    {
        if (_health is null || p is null) return;
        bool found = self is { } r && Vector2.Distance(new(r.Position.X, r.Position.Y), new(p.X, p.Y)) <= OwnActorReach;
        _health.Report(ReadCheck.Actors, found, $"the player's actor {_playerActorSno} is not among the {count} actors read");
    }

    // Opened on first use and retried while the pool is unreadable; a build whose table lacks the attribute gives up once.
    private AcdFlagReader? FlagReader(GameBuildOffsets offsets)
    {
        if (_flags is not null || _flagsMissing) return _flags;
        if (offsets.Acd is null)
        {
            _health?.Report(ReadCheck.Attributes, ok: false, "no ACD pool among this build's addresses");
            return null;
        }
        if (!AcdReader.TryOpen(_process, _moduleBase, offsets, out _)) return null;
        _flags = AcdFlagReader.TryOpen(_process, _moduleBase, offsets, [.. _switches is null ? AcdNames : DiagnosticAcdNames, .. ExperienceAcdNames]);
        var missing = AcdNames.Except(_flags?.Known ?? []).ToList();
        if (missing.Count > 0) Console.WriteLine($"ACD attributes not found: {string.Join(", ", missing)}.");
        _health?.Report(ReadCheck.Attributes, missing.Count == 0, $"attributes not found: {string.Join(", ", missing)}");
        _flagsMissing = _flags is null;
        return _flags;
    }

    public IReadOnlyList<ActorState>? ReadActors()
    {
        if (_offsets is { } offsets && RActorReader.TryRead(_process, _moduleBase, offsets, out var records))
        {
            var position = ReadPlayer();
            var player = PlayerRecord(records, position);
            ReportOwnActor(player, position, records.Count);
            var flags = FlagReader(offsets);
            flags?.Refresh();
            _switches?.Observe(records, r => r.AcdId == RActorRecord.NoAcd ? null : flags?.Values(r.AcdId), flags?.Known ?? []);
            if (flags is null) return ActorFilter.Placed(records);
            _playerAcdId = player?.AcdId;
            var named = NamedByActiveQuests(player, flags, records);
            (_polledMarkers, _markersPolled) = (_mapMarkers?.Read(_process, _moduleBase, offsets.GameObjectPointerRva), true);
            var marked = _polledMarkers ?? [];
            List<PlacedMarker> Placed(QuestNames n) => [.. n.Markers.Concat(InWorld(n.SceneMarkers, marked, records))
                .Concat(n.KindMarkers.Count == 0 ? [] : _blueprints.Place(n.KindMarkers,
                    [.. records.Where(r => r.IsPlaced).Select(r => (r.ActorSno, r.Position)), .. marked.Select(m => (m.ActorSno, m.Position))]))];
            var places = Placed(named);
            _questPlaces = places;
            // A step the game hides leads only after the shown ones (research/dungeon-objectives.md §36).
            _hiddenPlaces = named.Hidden is null ? new HashSet<PlacedMarker>() : Placed(named.HiddenOnly()).ToHashSet();
            _stepPlaces = [.. (named.Steps ?? []).SelectMany((step, i) => Placed(step).Select(m => (m, i + 1)))];
            _markedPlaces = [.. places.Where(p => marked.Any(m => m.ActorSno == p.Sno
                && Vector2.Distance(new(m.Position.X, m.Position.Y), new(p.Position.X, p.Position.Y)) <= ActiveQuests.MarkerReach))];
            _questActorSnos = named.ActorSnos;
            var mapped = MarkedGizmos(marked);
            var mappedBySno = mapped.ToLookup(g => g.Sno);
            _questGizmosAhead = [.. PlacedByTiles(named.ActorSnos).Select(g => (g.Sno, g.Position, false)),
                .. mapped.Where(g => named.ActorSnos.Contains(g.Sno)).Select(g => (g.Sno, g.Position, true))];
            var actors = _invulnerability.Apply(ActorFilter.Placed(records, r => FlagsOf(r, flags),
                r => Naming(r, named, places), r => mappedBySno[r.ActorSno].Any(g =>
                    Vector2.Distance(new(g.Position.X, g.Position.Y), new(r.Position.X, r.Position.Y)) <= ActiveQuests.MarkerReach),
                _activeQuests?.Owned));
            if (player is { } own) actors = ActorFilter.MarkLocalPlayer(actors, own.Id);
            return _questOwner is null || _activeQuests is null ? actors : ActorFilter.LockOthersQuests(actors, _questOwner, _activeQuests.Owned);
        }

        if (_offsets is not null) _health?.Report(ReadCheck.Actors, ok: false, "the actor pool is unreadable");
        if (!_actorFailureLogged) // once per session: the route is either unknown for this build or not yet populated
        {
            _actorFailureLogged = true;
            Console.WriteLine("Actor pool unavailable; beacons wait for it.");
        }
        return null;
    }

    // Which quest an NPC's conversation icon belongs to, once per NPC and quest: the step to talk to it when that quest is followed.
    private IReadOnlyDictionary<string, uint>? FlagsOf(RActorRecord r, AcdFlagReader flags)
    {
        if (r.AcdId == RActorRecord.NoAcd || !_readsFlags(r.ActorSno)) return null;
        var values = flags.Values(r.AcdId);
        if (values.TryGetValue(AcdFlagReader.ConversationIconQuest, out uint quest) && _offersLogged.Add((r.ActorSno, quest)))
            Console.WriteLine(quest == uint.MaxValue // the icon's quest cleared (-1) once the talk is done
                ? $"Quest conversation: actor {r.ActorSno} offers no quest now."
                : $"Quest conversation: actor {r.ActorSno} offers quest {quest}{(_activeQuests?.Owned.Contains((int)quest) == true ? " (followed)" : "")}.");
        if (values.ContainsKey(AcdFlagReader.BuffVisualEffect))
        {
            // One key per effect it shows, followed by the effect's SNO (ActorFilter.BuffFlagPrefix).
            var withBuffs = values.ToDictionary();
            foreach (int buff in flags.Parameters(r.AcdId, AcdFlagReader.BuffVisualEffect)) withBuffs[ActorFilter.BuffFlagPrefix + buff] = 1;
            values = withBuffs;
        }
        return values;
    }

    // A scene-local marker lands where its scene is placed: world = wp + rotate(q, local) (research/client-memory.md §5), on the
    // tile that carries its layer (SceneLayerPlacement).
    private IEnumerable<PlacedMarker> InWorld(IReadOnlyList<SceneMarker> markers, IReadOnlyList<MapMarker> marked, IReadOnlyList<RActorRecord> records)
    {
        if (markers.Count == 0) return [];
        Dictionary<int, List<(Vector3 Wp, Quaternion Q)>> placed;
        lock (_placements) placed = _placements.ToDictionary(kv => kv.Key, kv => kv.Value.ToList());
        var map = marked.Select(m => (m.ActorSno, m.Position)).ToList();
        return [.. _layers.Place(markers, placed, map, [.. records.Where(r => r.IsPlaced).Select(r => (r.ActorSno, r.Position)), .. map])];
    }

    // What the active quests' current phases name (research/client-memory.md §4); the player's record holds the tracked quests.
    private QuestNames NamedByActiveQuests(RActorRecord? player, AcdFlagReader flags, IReadOnlyList<RActorRecord> records)
    {
        if (_activeQuests is null) return QuestNames.None;
        int[]? tracked = player is { } self ? TrackedQuests(flags.Values(self.AcdId)) : null;
        return _activeQuests.Update(tracked, () =>
        {
            int[] scenes;
            lock (_placements) scenes = [.. _placements.Keys];
            return new QuestSearchArea(_worldSno, scenes, [.. records.Where(r => r.IsPlaced).Select(r => (r.ActorSno, r.Position))]);
        });
    }

    private static int[] TrackedQuests(IReadOnlyDictionary<string, uint> playerFlags) =>
        [.. new[] { AcdFlagReader.TrackedQuest, AcdFlagReader.OverrideTrackedQuest }
            .Select(name => playerFlags.TryGetValue(name, out uint sno) ? (int)sno : 0).Where(sno => sno > 0).Distinct().Order()];

    // A named marker of the actor's SNO at its spot, or its SNO named outright, names this actor; one elsewhere (or a blueprint's
    // not placed yet), its kind.
    private static QuestNaming Naming(RActorRecord r, QuestNames named, IReadOnlyList<PlacedMarker> places)
    {
        if (named.ActorSnos.Contains(r.ActorSno)) return QuestNaming.It;
        bool kind = false;
        foreach (var m in places)
        {
            if (m.Sno != r.ActorSno) continue;
            if (Vector2.Distance(new(m.Position.X, m.Position.Y), new(r.Position.X, r.Position.Y)) <= ActiveQuests.MarkerReach) return QuestNaming.It;
            kind = true;
        }
        return kind || named.KindMarkers.Any(m => m.Marker.Sno == r.ActorSno) ? QuestNaming.ItsKind : QuestNaming.None;
    }

    public IReadOnlyList<QuestPlace>? ReadQuestPlaces() =>
        _activeQuests is null ? null :
        [
            .. _questPlaces.Select(m => new QuestPlace(m.Sno, m.Position.X, m.Position.Y, m.Position.Z, Marked: _markedPlaces.Contains(m), Hidden: _hiddenPlaces.Contains(m))),
            .. _stepPlaces.Select(s => new QuestPlace(s.Marker.Sno, s.Marker.Position.X, s.Marker.Position.Y, s.Marker.Position.Z, Step: s.Step)),
            .. _questGizmosAhead.Select(g => new QuestPlace(g.Sno, g.Position.X, g.Position.Y, g.Position.Z, Ahead: true, g.Marked)),
        ];

    public int QuestPhaseChanges => _activeQuests?.PhaseChanges ?? 0;

    // The list an actor read just took: the open world's runs to thousands of nodes, one memory read each.
    private IReadOnlyList<MapMarker>? _polledMarkers;
    private bool _markersPolled;

    public IReadOnlyList<MarkedActor>? ReadMapMarkers()
    {
        if (_offsets is not { } offsets) return null;
        var markers = _markersPolled ? _polledMarkers : _mapMarkers?.Read(_process, _moduleBase, offsets.GameObjectPointerRva);
        (_polledMarkers, _markersPolled) = (null, false);
        return markers?.Select(m => new MarkedActor(m.ActorSno, m.Position.X, m.Position.Y, m.Position.Z, m.LevelAreaSno, m.Kind, m.Flags)).ToList();
    }

    public IReadOnlySet<int>? ReadQuestActorSnos() => _activeQuests is null ? null : _questActorSnos;

    public IReadOnlyList<int>? ReadOwnedQuests() => _activeQuests?.Owned;

    public bool QuestStepElsewhere => _activeQuests?.StepElsewhere ?? false;

    public IReadOnlySet<int> AwaitedLevelAreas => _activeQuests?.AwaitedLevelAreas ?? new HashSet<int>();

    public bool QuestStepCountsWaves => _activeQuests?.StepCountsWaves ?? false;

    public IReadOnlyDictionary<int, uint>? FindQuestPhases(IReadOnlyDictionary<int, IReadOnlySet<uint>> quests) =>
        _activeQuests is null ? null : QuestPhaseLocator.FindAllCandidates(_process, _moduleData, quests)
            .Select(found => (Quest: found.Key, found.Value.First(c => c.Address == QuestPhaseLocator.Pick(found.Value)).Phase))
            .Where(found => found.Phase != 0).ToDictionary(found => found.Quest, found => found.Phase);

    public IReadOnlyList<int>? ReadActivatedWaypoints(IReadOnlySet<int> waypointLevelAreas) =>
        ReadThroughFields(offsets => ActivatedWaypointsReader.Read(_process, _moduleBase, offsets.GameObjectPointerRva, waypointLevelAreas, offsets.GameFields));

    public IReadOnlyList<long>? ReadCurrencies() =>
        ReadThroughFields(offsets => CurrencyReader.Read(_process, _moduleBase, offsets.GameObjectPointerRva, offsets.GameFields));

    // G's fields are placed once per build and copy (GameObjectFields.Resolve), and a field whose pointer reads nothing yet, as in
    // a loading screen, is searched near its place: the player block's shape check passes for several neighbours (nine pointers
    // around G+0xA80 in 3.3.0.74415, live 2026-12-04), so a search at a bad moment kept a neighbour for the whole run and the
    // waypoint list read "unreadable". A read through the fields that finds nothing places them again, at most every few seconds.
    private T? ReadThroughFields<T>(Func<GameBuildOffsets, T?> read) where T : class
    {
        if (_offsets is not { } offsets) return null;
        if (read(offsets) is { } value) return value;
        if (DateTime.UtcNow < _nextFieldCheck) return null;
        _nextFieldCheck = DateTime.UtcNow + FieldCheckEvery;
        if (!PoolContainer.TryReadU64(_process, _moduleBase + offsets.GameObjectPointerRva, out ulong g) || g == 0) return null;
        var fields = GameObjectFields.Resolve(_process, (long)g, offsets, _module.Contains, out string report);
        if (fields == offsets.GameFields) return null;
        Console.WriteLine($"Memory: G fields placed again ({report}): {offsets.GameFields} -> {fields}.");
        var placed = offsets with { GameFields = fields };
        _offsets = placed;
        lock (DiscoveredByBuild)
            if (DiscoveredByBuild.ContainsKey((_build, _moduleBase))) DiscoveredByBuild[(_build, _moduleBase)] = placed;
        return read(placed);
    }

    private DateTime _nextFieldCheck = DateTime.MinValue;
    private static readonly TimeSpan FieldCheckEvery = TimeSpan.FromSeconds(5);

    public MapView? ReadMapView()
    {
        if (_offsets is not { } offsets) return null;
        if (MapViewReader.Read(_process, _moduleBase, offsets.GameObjectPointerRva, offsets.GameFields) is { } view) return view;
        // Nothing at the known place: an update may have moved the view in the map object. The map opens on the player, so it
        // is searched there (MapViewReader.Relocate), at most every few seconds since a panned map shows somewhere else.
        if (DateTime.UtcNow - s_lastMapViewSearch < MapViewSearchEvery || ReadPlayer() is not { } player) return null;
        s_lastMapViewSearch = DateTime.UtcNow;
        int? moved = MapViewReader.Relocate(_process, _moduleBase, offsets.GameObjectPointerRva, player.X, player.Y, offsets.GameFields);
        Console.WriteLine(moved is { } o ? $"Map view: center found at map object + 0x{o:X} (known 0x{MapViewReader.KnownCenterOffset:X})."
            : "Map view: unreadable, and no center at the player's position in the map object.");
        return moved is null ? null : MapViewReader.Read(_process, _moduleBase, offsets.GameObjectPointerRva, offsets.GameFields);
    }

    private static DateTime s_lastMapViewSearch = DateTime.MinValue;
    private static readonly TimeSpan MapViewSearchEvery = TimeSpan.FromSeconds(10);

    public int? ReadWorldTier() => _offsets is { } offsets ? WorldTierReader.Read(_process, _moduleBase, offsets.GameObjectPointerRva, offsets.GameFields) : null;

    public IReadOnlySet<int>? ReadCompletedQuests() =>
        ReadThroughFields(offsets => CompletedQuestsReader.Read(_process, _moduleBase, offsets.GameObjectPointerRva, offsets.GameFields));

    public bool? ReadWorldTierMenuOpen() =>
        _offsets is { } offsets ? WorldTierMenuReader.IsOpen(_process, _moduleBase, offsets.GameObjectPointerRva, offsets.GameFields) : null;

    private MapBountyTableReader? _mapBounties;

    public MapBounties? ReadMapBounties(IReadOnlySet<int> quests, MapBountyScanMemory memory) =>
        (_mapBounties ??= new MapBountyTableReader(_process, remembered: memory)).Read(quests);

    public IReadOnlyList<QuestPin>? ReadQuestPins(IReadOnlySet<int> quests) => new QuestPinReader(_process).Read(quests);

    public IReadOnlyDictionary<int, int>? ReadWorldStates()
    {
        if (_offsets is not { } offsets) return null;
        var conflicting = new List<int>();
        var states = WorldStateReader.Read(_process, _moduleBase, offsets.GameObjectPointerRva, conflicting, offsets.GameFields);
        foreach (int sno in conflicting)
            if (_worldStateConflictsLogged.Add(sno)) Console.WriteLine($"WORLD STATE {sno} held twice with different values; the later block's taken.");
        return states;
    }

    private readonly HashSet<int> _worldStateConflictsLogged = [];

    // The gizmos and triggers the map marks, wherever they are: those the current phases name are quest places even out of reach
    // (the server places some, the Labyrinth's lair door, and the game only streams actors in about 25 units around the player);
    // a quest gizmo marked is open to the player (ActorFilter).
    // The markers of actors that stay where they are: gizmos and triggers, and the structures a quest has the player break, which
    // the map lists with the monsters. The Weeping Cairns' ward-stone altar was marked from the moment its step began, and the
    // guide, which knew only gizmos there, kept the player at the sealed gate (tester log 0.1.18, 2026-10-28).
    private List<(int Sno, Vector3 Position)> MarkedGizmos(IReadOnlyList<MapMarker> markers) =>
        [.. markers.Where(m => m.Kind == MapMarkerReader.KindGizmo || (m.Kind == MapMarkerReader.KindBoss && _staysPut(m.ActorSno)))
            .Select(m => (m.ActorSno, m.Position))];

    // The gizmos the current phases name by SNO alone, wherever the loaded tiles place them.
    private List<(int Sno, Vector3 Position)> PlacedByTiles(IReadOnlySet<int> snos)
    {
        if (_tileGizmos is null || snos.Count == 0) return [];
        List<(int Scene, Vector3 Wp, Quaternion Q)> placed;
        lock (_placements) placed = [.. _placements.SelectMany(kv => kv.Value.Select(p => (kv.Key, p.Wp, p.Q)))];
        return [.. placed.SelectMany(p => _tileGizmos(p.Scene).Where(g => snos.Contains(g.ActorSno))
            .Select(g => (g.ActorSno, p.Wp + Vector3.Transform(g.Local, p.Q))))];
    }

    public IReadOnlyList<TileState> ReadTilesViaFullScan() =>
        ToTileStates(new SceneScanner().Scan(_process, _candidates).Tiles);

    private List<TileState> ToTileStates(IReadOnlyList<CSceneHit> hits)
    {
        var result = new List<TileState>(hits.Count);
        foreach (var hit in hits)
        {
            bool known = _candidates.TryGet(hit.Sno, out var candidate);
            var size = known ? candidate.TileSize : [];
            float sizeX = size.Length > 0 ? size[0] : 0f;
            float sizeY = size.Length > 1 ? size[1] : 0f;
            float yaw = TileRotation.YawDegrees(hit.Q.Z, hit.Q.W);
            lock (_placements)
            {
                var at = _placements.TryGetValue(hit.Sno, out var list) ? list : _placements[hit.Sno] = [];
                if (!at.Any(p => Vector3.Distance(p.Wp, hit.Wp) < 1f)) at.Add((hit.Wp, hit.Q));
            }
            result.Add(new TileState(
                hit.Sno, hit.Name, hit.Wp.X, hit.Wp.Y, sizeX, sizeY, hit.ExitMask, hit.NodeId, hit.GroupId, yaw, known ? candidate.ExitMask : hit.ExitMask));
        }
        return result;
    }

    public void Dispose() => _process.Dispose();
}
