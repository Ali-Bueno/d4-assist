using System.Text.Json;
using D4Memory.Scan;
using D4Memory.SceneRoute;
using D4Memory.Ui;

namespace D4Assist.Game;

/// <summary>
/// Where this game build keeps its conversation records (research/client-memory.md §5). Each part can only be found
/// while its state is live (the playing list while someone talks, the dialogue menu while the NPC screen is open), so
/// the search runs in the background every few seconds until both are known. Confirmed addresses are saved per build
/// next to the exe, so the search runs once per game update. Wrong matches are weeded out before they mute anything
/// (issue #11, research/client-memory.md §6).
/// </summary>
public sealed class ConversationAddresses
{
    // A search reads every pointer in the module's data (about half a second, live 2026-09-30).
    private static readonly TimeSpan SearchInterval = TimeSpan.FromSeconds(5);
    // A real line ends well within this; a playing list never seen empty for this long is dropped.
    private static readonly TimeSpan StuckLimit = TimeSpan.FromMinutes(10);
    // Bounds the reads per poll; the next search skips the dropped ones and reaches further.
    private const int MaxMenuCandidates = 64;

    private readonly object _gate = new();
    private readonly string _filePath;
    private readonly Func<int, bool> _isConversation;
    private readonly Action<string>? _log;
    private readonly Func<DateTime> _now;
    private readonly PlayingList _playing = new();
    private readonly DialogueMenuSync _menu;
    private uint _build;
    private bool _searching;
    private DateTime _nextSearch = DateTime.MinValue;

    /// <param name="filePath">The address file (JSON, build → RVAs); created on the first confirmation.</param>
    /// <param name="isConversation">True for a ConversationDefinition SNO; called from the search thread.</param>
    /// <param name="now">The clock (UTC); tests pass their own.</param>
    public ConversationAddresses(string filePath, Func<int, bool> isConversation, Action<string>? log = null, Func<DateTime>? now = null)
    {
        _filePath = filePath;
        _isConversation = isConversation;
        _log = log;
        _now = now ?? (() => DateTime.UtcNow);
        _menu = new DialogueMenuSync(log);
    }

    /// <summary>Reads the conversation state through the confirmed parts; a part not confirmed reads as empty.</summary>
    /// <param name="npcScreenOpen">Whether the NPC interaction screen is open; null when unknown, which leaves the menu unused.</param>
    public ConversationSnapshot? Read(IMemoryReader memory, long moduleBase, uint build, bool? npcScreenOpen)
    {
        long playingRva;
        List<long> menuRvas;
        lock (_gate)
        {
            if (build != _build) Load(build);
            playingRva = _playing.Rva;
            menuRvas = npcScreenOpen is null ? [] : _menu.Watched.ToList();
        }
        if (playingRva == 0 && menuRvas.Count == 0) return null;

        IReadOnlyList<int>? playing = playingRva == 0 ? [] : ReadPart(memory, moduleBase, playingRva, 0)?.Playing;
        if (playing is null) return null;
        var menus = new Dictionary<long, IReadOnlyList<int>>();
        foreach (long rva in menuRvas)
            if (ReadPart(memory, moduleBase, 0, rva) is { } read) menus[rva] = read.MenuOptions;

        lock (_gate)
        {
            if (build != _build) return null;
            var now = _now();
            bool changed = ObservePlaying(playingRva, playing.Count == 0, now);
            if (npcScreenOpen is { } open)
                changed |= _menu.Observe(open, menus.ToDictionary(m => m.Key, m => m.Value.Count > 0), now);
            if (changed) Save();
            return new ConversationSnapshot(
                _menu.Confirmed != 0 && menus.TryGetValue(_menu.Confirmed, out var options) ? options : [],
                _playing.Confirmed && _playing.Rva == playingRva ? playing : []);
        }
    }

    /// <summary>Starts a background search when a part is wanted and none ran within the interval; never blocks.</summary>
    /// <param name="npcScreenOpen">The dialogue menu is only searched while the NPC interaction screen is open.</param>
    public void SearchIfDue(IMemoryReader memory, IReadOnlyList<MemoryRegion> data, ModuleRange module, uint build, bool? npcScreenOpen)
    {
        bool needPlaying, needMenu;
        HashSet<long> skipPlaying, skipMenu;
        lock (_gate)
        {
            if (build != _build) Load(build);
            (needPlaying, needMenu) = (_playing.Rva == 0, npcScreenOpen == true && _menu.NeedsSearch);
            if (_searching || !(needPlaying || needMenu) || _now() < _nextSearch) return;
            _searching = true;
            skipPlaying = _playing.Rejected.Select(rva => module.Base + rva).ToHashSet();
            skipMenu = _menu.Rejected.Select(rva => module.Base + rva).ToHashSet();
        }
        Task.Run(() =>
        {
            var layout = GameBuildOffsetsTable.ConversationLayout;
            long? playing = needPlaying ? ConversationDiscovery.FindPlayingList(memory, data, module, layout, _isConversation, skipPlaying.Contains) : null;
            var menus = needMenu
                ? ConversationDiscovery.MenuOptionsCandidates(memory, data, module, layout, _isConversation, skipMenu.Contains).Take(MaxMenuCandidates).ToList()
                : [];
            lock (_gate)
            {
                _searching = false;
                _nextSearch = _now() + SearchInterval;
                if (build != _build) return;
                if (playing is { } p && _playing.Rva == 0)
                {
                    _playing.Set(p - module.Base, confirmed: false);
                    _log?.Invoke($"TALK playing list found at RVA 0x{_playing.Rva:X}; used once seen empty");
                }
                if (menus.Count > 0)
                {
                    _menu.Add(menus.Select(m => m - module.Base));
                    _log?.Invoke($"TALK dialogue menu: {menus.Count} candidate(s) found; used once in step with the NPC screen");
                }
            }
        });
    }

    // Confirms the playing list once seen empty, drops it when never empty for StuckLimit; true when the file needs saving.
    private bool ObservePlaying(long readRva, bool empty, DateTime now)
    {
        if (_playing.Rva == 0 || _playing.Rva != readRva) return false;
        if (empty)
        {
            _playing.FullSince = null;
            if (_playing.Confirmed) return false;
            _playing.Confirmed = true;
            _log?.Invoke($"TALK playing list at RVA 0x{_playing.Rva:X} confirmed (seen empty)");
            return true;
        }
        _playing.FullSince ??= now;
        if (now - _playing.FullSince < StuckLimit) return false;
        _log?.Invoke($"TALK playing list at RVA 0x{_playing.Rva:X} dropped: never empty for {StuckLimit.TotalMinutes:0} min");
        _playing.Reject();
        return true;
    }

    private static ConversationSnapshot? ReadPart(IMemoryReader memory, long moduleBase, long playingRva, long menuRva) =>
        ConversationReader.TryRead(memory, moduleBase,
            GameBuildOffsetsTable.ConversationLayout with { PlayingListRva = playingRva, DialogueMenuRva = menuRva });

    private void Load(uint build)
    {
        (_build, _nextSearch) = (build, DateTime.MinValue);
        _playing.Clear();
        var saved = ReadFile().GetValueOrDefault(Key(build));
        _playing.Set(saved?.PlayingListRva ?? 0, saved?.PlayingListConfirmed ?? false);
        _menu.Load(saved?.DialogueMenuRva ?? 0, saved?.DialogueMenuConfirmed ?? false);
    }

    // Only confirmed parts are saved, so a wrong match never outlives the session.
    private void Save()
    {
        var all = ReadFile();
        all[Key(_build)] = new Saved(_playing.Confirmed ? _playing.Rva : 0, _menu.Confirmed, _playing.Confirmed, _menu.Confirmed != 0);
        try { File.WriteAllText(_filePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true })); }
        catch (IOException e) { _log?.Invoke($"TALK addresses not saved: {e.Message}"); }
        catch (UnauthorizedAccessException e) { _log?.Invoke($"TALK addresses not saved: {e.Message}"); }
    }

    private Dictionary<string, Saved> ReadFile()
    {
        try { return File.Exists(_filePath) ? JsonSerializer.Deserialize<Dictionary<string, Saved>>(File.ReadAllText(_filePath)) ?? [] : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    private static string Key(uint build) => $"0x{build:X8}";

    // Files saved before 0.1.46 have no Confirmed fields, so their playing list starts unconfirmed; their OptionsPointerRva
    // was the 3.2 menu layout and is ignored.
    private sealed record Saved(long PlayingListRva, long DialogueMenuRva, bool PlayingListConfirmed = false, bool DialogueMenuConfirmed = false);

    private sealed class PlayingList
    {
        private readonly HashSet<long> _rejected = [];

        public long Rva { get; private set; }
        public bool Confirmed { get; set; }
        public DateTime? FullSince { get; set; }

        /// <summary>RVAs dropped this session; the search skips them.</summary>
        public IReadOnlyCollection<long> Rejected => _rejected;

        public void Set(long rva, bool confirmed) => (Rva, Confirmed, FullSince) = (rva, rva != 0 && confirmed, null);

        public void Reject()
        {
            _rejected.Add(Rva);
            Set(0, confirmed: false);
        }

        public void Clear()
        {
            _rejected.Clear();
            Set(0, confirmed: false);
        }
    }
}
