using D4Assist.Game;

namespace D4Assist.Tests;

public class DialogueMenuSyncTests
{
    private const long Real = 0x3100000, Junk = 0x342C7C0;
    private readonly DialogueMenuSync _sync = new();
    private DateTime _now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void OfTwoCandidates_OnlyTheOneInStepWithTheScreenIsConfirmed()
    {
        _sync.Add([Junk, Real]);

        Settle(screenOpen: true, (Real, true), (Junk, true));
        Settle(screenOpen: false, (Real, false), (Junk, true));

        Assert.Equal(Real, _sync.Confirmed);
        Assert.Contains(Junk, _sync.Rejected);
    }

    [Fact]
    public void CandidateNeverSeenWithTheScreenOpen_IsNotConfirmed()
    {
        _sync.Add([Real]);

        Settle(screenOpen: false, (Real, false));

        Assert.Equal(0, _sync.Confirmed);
        Assert.False(_sync.NeedsSearch);
    }

    [Fact]
    public void MismatchBeforeTheScreenSettled_IsTolerated()
    {
        _sync.Load(Real, confirmed: true);
        Observe(screenOpen: true, (Real, true));
        _now += DialogueMenuSync.Settle / 2;

        Observe(screenOpen: false, (Real, true));

        Assert.Equal(Real, _sync.Confirmed);
    }

    [Fact]
    public void SlotsEmptyingJustBeforeTheScreenCloses_StillConfirm()
    {
        _sync.Add([Real]);
        Settle(screenOpen: true, (Real, true));

        Observe(screenOpen: true, (Real, false)); // closed in game; the screen registry has not caught up yet
        _now += TimeSpan.FromMilliseconds(500);
        Settle(screenOpen: false, (Real, false));

        Assert.Equal(Real, _sync.Confirmed);
    }

    [Fact]
    public void ConfirmedMenuFullWithTheScreenClosed_IsDroppedAndSearchedAgain()
    {
        _sync.Load(Real, confirmed: true);

        Settle(screenOpen: false, (Real, true));

        Assert.Equal(0, _sync.Confirmed);
        Assert.True(_sync.NeedsSearch);
        Assert.Contains(Real, _sync.Rejected);
    }

    private void Settle(bool screenOpen, params (long Rva, bool HasOptions)[] reads)
    {
        Observe(screenOpen, reads);
        _now += DialogueMenuSync.Settle;
        Observe(screenOpen, reads);
    }

    private bool Observe(bool screenOpen, params (long Rva, bool HasOptions)[] reads) =>
        _sync.Observe(screenOpen, reads.ToDictionary(r => r.Rva, r => r.HasOptions), _now);
}
