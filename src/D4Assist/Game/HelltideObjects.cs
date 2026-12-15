using D4Memory.Actors;

namespace D4Assist.Game;

/// <summary>
/// The map markers the helltide list offers (live 2026-10-25, the helltide in Hawezar's Hawe_Wetland): gizmos whose actor names
/// the helltide (Helltide_RewardChest_Random, "Tortured Gift of Mysteries", nine across the area), the accursed ritual's summoning
/// spot (S4_PROTOTYPE_SummonLocPin), the helltide's events, marked as monsters (SMP_Helltide_FallenAltar_Structure "Gefallener
/// Altar", SMP_Helltide_Structure_DemonicSpire "Spitze der Verderbnis"), and the doomsayer (NPC_QST_S04_*_Doomsayer_*).
/// Left out: Hell's prize (Warplan_Helltide_HellsPrize*, a reward marker the user found led nowhere), the helltide's monsters and
/// the season's ruptures.
/// In Torment the tortured gifts are usz_rewardGizmo_* (1H, 2H, Amulet, Rings, Boots, ChestArmor, Gloves, Helm, Legs, Uber; issue #14)
/// and their UIName is shared ("Tortured Gift of Protection" for all five armor gifts), so they are named by the first line of their
/// Name, which says the slot ("Tortured Gift of Light Weaponry", "Tortured Gift of Boots"; checked in the game data 2026-12-14).
/// </summary>
public static class HelltideObjects
{
    private const string AccursedRitual = "S4_PROTOTYPE_SummonLocPin", Events = "SMP_Helltide_", HellsPrize = "Warplan_Helltide_HellsPrize",
        TormentGift = "usz_rewardGizmo_";

    public static bool Is(int kind, string? actorName) => actorName is { } name && !name.StartsWith(HellsPrize, StringComparison.Ordinal) &&
        (kind == MapMarkerReader.KindGizmo && (name.Contains("Helltide", StringComparison.OrdinalIgnoreCase) || name == AccursedRitual || IsTormentGift(name))
         || name.StartsWith(Events, StringComparison.Ordinal) && !name.EndsWith("_spawner", StringComparison.OrdinalIgnoreCase)
         || name.StartsWith("NPC_QST_S04_", StringComparison.Ordinal) && name.Contains("_Doomsayer", StringComparison.Ordinal));

    /// <summary>Whether the actor is one of Torment's tortured gifts, whose UIName several gifts share.</summary>
    public static bool IsTormentGift(string actorName) => actorName.StartsWith(TormentGift, StringComparison.Ordinal);
}
