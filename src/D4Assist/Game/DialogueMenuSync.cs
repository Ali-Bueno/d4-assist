namespace D4Assist.Game;

/// <summary>
/// Picks the dialogue menu's address among search matches: the real one holds options while the NPC interaction screen
/// is open and none once it closes; a match out of step with the screen is dropped (issue #11, research/client-memory.md §6).
/// </summary>
public sealed class DialogueMenuSync(Action<string>? log = null)
{
    // The slots and the screen registry need not change in the same poll: a disagreement must last this long to drop an
    // RVA, and a confirmation waits this long after the screen changed.
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(2);

    private readonly Dictionary<long, bool> _candidates = []; // RVA → seen holding options while the screen was open
    private readonly HashSet<long> _rejected = [];
    private readonly Dictionary<long, DateTime> _outOfStep = []; // RVA → since when it disagrees with the screen
    private bool? _screenOpen;
    private DateTime _screenChanged;

    /// <summary>The confirmed RVA, 0 while none.</summary>
    public long Confirmed { get; private set; }

    /// <summary>The RVAs to read each poll: the confirmed one and the candidates.</summary>
    public IEnumerable<long> Watched => Confirmed != 0 ? _candidates.Keys.Prepend(Confirmed) : _candidates.Keys;

    /// <summary>True while a search could add candidates: nothing confirmed and nothing left to check.</summary>
    public bool NeedsSearch => Confirmed == 0 && _candidates.Count == 0;

    /// <summary>RVAs dropped this session; the search skips them.</summary>
    public IReadOnlyCollection<long> Rejected => _rejected;

    /// <summary>Forgets everything (new game build) and starts from a saved RVA, if any.</summary>
    public void Load(long rva, bool confirmed)
    {
        _candidates.Clear();
        _rejected.Clear();
        _outOfStep.Clear();
        (Confirmed, _screenOpen) = (0, null);
        if (rva == 0) return;
        if (confirmed) Confirmed = rva;
        else _candidates[rva] = false;
    }

    public void Add(IEnumerable<long> rvas)
    {
        foreach (long rva in rvas)
            if (rva != Confirmed && !_rejected.Contains(rva)) _candidates.TryAdd(rva, false);
    }

    /// <summary>Checks every watched RVA against the screen; true when <see cref="Confirmed"/> changed.</summary>
    /// <param name="hasOptions">Per watched RVA: the option count is above 0; a missing RVA was unreadable.</param>
    public bool Observe(bool screenOpen, IReadOnlyDictionary<long, bool> hasOptions, DateTime now)
    {
        if (_screenOpen != screenOpen) (_screenOpen, _screenChanged) = (screenOpen, now);
        bool settled = now - _screenChanged >= Settle;

        long before = Confirmed;
        foreach (long rva in Watched.ToList())
        {
            if (!hasOptions.TryGetValue(rva, out bool full)) continue;
            if (full != screenOpen)
            {
                // The slots empty at once on close, the screen registry follows a poll or more later (live 2026-12-08).
                if (!_outOfStep.TryGetValue(rva, out var since)) _outOfStep[rva] = since = now;
                if (now - since >= Settle) Reject(rva, screenOpen ? "no options while the NPC screen is open" : "options while the NPC screen is closed");
                continue;
            }
            _outOfStep.Remove(rva);
            if (!settled) continue;
            if (screenOpen && _candidates.ContainsKey(rva)) _candidates[rva] = true;
            else if (!screenOpen && Confirmed == 0 && _candidates.GetValueOrDefault(rva))
            {
                Confirmed = rva;
                _candidates.Clear();
                log?.Invoke($"TALK dialogue menu at RVA 0x{rva:X} confirmed (in step with the NPC screen)");
            }
        }
        return Confirmed != before;
    }

    private void Reject(long rva, string why)
    {
        _rejected.Add(rva);
        _candidates.Remove(rva);
        _outOfStep.Remove(rva);
        if (rva == Confirmed) Confirmed = 0;
        log?.Invoke($"TALK dialogue menu at RVA 0x{rva:X} dropped: {why}");
    }
}
