using System.Text.Json;
using D4Memory.Scan;
using D4Memory.SceneRoute;
using D4Memory.Ui;

namespace D4Assist.Game;

/// <summary>
/// Where this game build keeps its conversation records (research/client-memory.md §5). Each part can only be found
/// while its state is live (the playing list while someone talks, the dialogue menu while it is open), so the search
/// runs in the background every few seconds until both are known. Found addresses are saved per build next to the exe,
/// so the search runs once per game update. A found part mutes nothing until it is seen empty once: a wrong match is
/// a table that never empties (issue #11).
/// </summary>
public sealed class ConversationAddresses
{
    // A search reads every pointer in the module's data (about half a second, live 2026-09-30).
    private static readonly TimeSpan SearchInterval = TimeSpan.FromSeconds(5);
    // A real menu closes and a real line ends well within this; a part never seen empty for this long is dropped.
    private static readonly TimeSpan StuckLimit = TimeSpan.FromMinutes(10);

    private readonly object _gate = new();
    private readonly string _filePath;
    private readonly Func<int, bool> _isConversation;
    private readonly Action<string>? _log;
    private readonly Func<DateTime> _now;
    private readonly Part _playing = new("playing list"), _menu = new("dialogue menu");
    private uint _build;
    private bool _searching;
    private DateTime _nextSearch = DateTime.MinValue;

    /// <param name="filePath">The address file (JSON, build → RVAs); created on the first find.</param>
    /// <param name="isConversation">True for a ConversationDefinition SNO; called from the search thread.</param>
    /// <param name="now">The clock (UTC); tests pass their own.</param>
    public ConversationAddresses(string filePath, Func<int, bool> isConversation, Action<string>? log = null, Func<DateTime>? now = null)
    {
        _filePath = filePath;
        _isConversation = isConversation;
        _log = log;
        _now = now ?? (() => DateTime.UtcNow);
    }

    /// <summary>Reads the conversation state through the known parts; a part not yet confirmed reads as empty.</summary>
    public ConversationSnapshot? Read(IMemoryReader memory, long moduleBase, uint build)
    {
        ConversationOffsets offsets;
        lock (_gate)
        {
            if (build != _build) Load(build);
            if (_playing.Rva == 0 && _menu.Rva == 0) return null;
            offsets = GameBuildOffsetsTable.ConversationLayout with { PlayingListRva = _playing.Rva, OptionsPointerRva = _menu.Rva };
        }
        if (ConversationReader.TryRead(memory, moduleBase, offsets) is not { } snapshot) return null;
        lock (_gate)
        {
            if (build != _build) return null;
            var now = _now();
            bool changed = Observe(_playing, offsets.PlayingListRva, snapshot.Playing.Count == 0, now)
                | Observe(_menu, offsets.OptionsPointerRva, snapshot.MenuOptions.Count == 0, now);
            if (changed) Save();
            return new ConversationSnapshot(_menu.Confirmed ? snapshot.MenuOptions : [], _playing.Confirmed ? snapshot.Playing : []);
        }
    }

    /// <summary>Starts a background search when a part is unknown and none ran within the interval; never blocks.</summary>
    public void SearchIfDue(IMemoryReader memory, IReadOnlyList<MemoryRegion> data, ModuleRange module, uint build)
    {
        bool needPlaying, needMenu;
        HashSet<long> skipPlaying, skipMenu;
        lock (_gate)
        {
            if (build != _build) Load(build);
            if (_searching || (_playing.Rva != 0 && _menu.Rva != 0) || _now() < _nextSearch) return;
            _searching = true;
            (needPlaying, needMenu) = (_playing.Rva == 0, _menu.Rva == 0);
            (skipPlaying, skipMenu) = (_playing.RejectedAddresses(module.Base), _menu.RejectedAddresses(module.Base));
        }
        Task.Run(() =>
        {
            var layout = GameBuildOffsetsTable.ConversationLayout;
            long? playing = needPlaying ? ConversationDiscovery.FindPlayingList(memory, data, module, layout, _isConversation, skipPlaying.Contains) : null;
            long? menu = needMenu ? ConversationDiscovery.FindMenuOptions(memory, data, module, layout, _isConversation, skipMenu.Contains) : null;
            lock (_gate)
            {
                _searching = false;
                _nextSearch = _now() + SearchInterval;
                if (build != _build) return;
                bool found = Found(_playing, playing, module.Base) | Found(_menu, menu, module.Base);
                if (found) Save();
            }
        });
    }

    private bool Found(Part part, long? address, long moduleBase)
    {
        if (address is not { } a || part.Rva != 0) return false;
        part.Set(a - moduleBase, confirmed: false);
        _log?.Invoke($"TALK {part.Name} found at RVA 0x{part.Rva:X}; used once seen empty");
        return true;
    }

    // True when the part's saved state changed.
    private bool Observe(Part part, long readRva, bool empty, DateTime now)
    {
        if (part.Rva == 0 || part.Rva != readRva) return false;
        if (empty)
        {
            part.FullSince = null;
            if (part.Confirmed) return false;
            part.Confirmed = true;
            _log?.Invoke($"TALK {part.Name} at RVA 0x{part.Rva:X} confirmed (seen empty)");
            return true;
        }
        part.FullSince ??= now;
        if (now - part.FullSince < StuckLimit) return false;
        _log?.Invoke($"TALK {part.Name} at RVA 0x{part.Rva:X} dropped: never empty for {StuckLimit.TotalMinutes:0} min");
        part.Reject();
        return true;
    }

    private void Load(uint build)
    {
        (_build, _nextSearch) = (build, DateTime.MinValue);
        _playing.Clear();
        _menu.Clear();
        if (!ReadFile().TryGetValue(Key(build), out var saved)) return;
        _playing.Set(saved.PlayingListRva, saved.PlayingListConfirmed);
        _menu.Set(saved.OptionsPointerRva, saved.OptionsPointerConfirmed);
    }

    private void Save()
    {
        var all = ReadFile();
        all[Key(_build)] = new Saved(_playing.Rva, _menu.Rva, _playing.Confirmed, _menu.Confirmed);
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

    // Files saved before 0.1.46 have no Confirmed fields: their parts start unconfirmed.
    private sealed record Saved(long PlayingListRva, long OptionsPointerRva, bool PlayingListConfirmed = false, bool OptionsPointerConfirmed = false);

    private sealed class Part(string name)
    {
        // RVAs dropped this session; the search skips them.
        private readonly HashSet<long> _rejected = [];

        public string Name { get; } = name;
        public long Rva { get; private set; }
        public bool Confirmed { get; set; }
        public DateTime? FullSince { get; set; }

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

        public HashSet<long> RejectedAddresses(long moduleBase) => _rejected.Select(rva => moduleBase + rva).ToHashSet();
    }
}
