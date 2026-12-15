using D4Assist.Game;
using D4Memory.Actors;

namespace D4Assist.Tests;

public class HelltideObjectsTests
{
    // Issue #14: in Torment the tortured gifts are usz_rewardGizmo_*, without "Helltide" in the name (game data 2026-12-14).
    [Theory]
    [InlineData("usz_rewardGizmo_1H")]
    [InlineData("usz_rewardGizmo_Gloves")]
    [InlineData("usz_rewardGizmo_Uber")]
    [InlineData("Helltide_RewardChest_Random")]
    public void Tortured_gifts_are_listed(string actor) => Assert.True(HelltideObjects.Is(MapMarkerReader.KindGizmo, actor));

    [Fact]
    public void Hells_prize_is_left_out() =>
        Assert.False(HelltideObjects.Is(MapMarkerReader.KindGizmo, "Warplan_Helltide_HellsPrize_Chest"));

    [Theory]
    [InlineData("usz_rewardGizmo_Legs", true)]
    [InlineData("Helltide_RewardChest_Random", false)]
    public void Only_torment_gifts_are_named_by_slot(string actor, bool bySlot) =>
        Assert.Equal(bySlot, HelltideObjects.IsTormentGift(actor));
}
