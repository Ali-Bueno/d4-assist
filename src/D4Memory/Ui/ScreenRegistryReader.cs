using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using D4Memory.Safety;
using D4Memory.Scan;

namespace D4Memory.Ui;

/// <summary>Where the module image lies; a screen record's +0x58 pointer must fall inside it.</summary>
public readonly record struct ModuleRange(long Base, long Size)
{
    public bool Contains(long address) => address >= Base && address < Base + Size;
}

/// <summary>Names of the game screens that mute the cues (research/client-memory.md §5); build-independent.</summary>
public static class MenuScreens
{
    /// <summary>Character panel (inventory, skills).</summary>
    public const string CharacterPanel = "screen_MenuPanel_Default";

    /// <summary>Map and pause menu.</summary>
    public const string MainMenu = "screen_MainInGameMenu";

    /// <summary>The world map alone, open together with <see cref="MainMenu"/> (live 2026-10-18).</summary>
    public const string Map = "screen_Map";

    /// <summary>A readable sign's text (warning signs, notice boards; live 2026-09-30).</summary>
    public const string Sign = "screen_Signs";

    /// <summary>Horadric shipments, the mailbox of unclaimed items (live 2026-09-30).</summary>
    public const string Mailbox = "screen_Mailbox_Default";

    /// <summary>Vendor (buy and sell; live 2026-09-30).</summary>
    public const string Vendor = "screen_Shop_default";

    /// <summary>Artisans: one generic screen (live 2026-09-30 with the blacksmith and the occultist).</summary>
    public const string Crafting = "screen_crafting_default";

    /// <summary>Stash (live 2026-09-30).</summary>
    public const string Stash = "screen_Stash_default";

    /// <summary>Assigning a skill to a button, a submenu of the skills panel that closes the panel (live 2026-09-30, pad).</summary>
    public const string SkillAssignment = "screen_ActionBar_Left";

    /// <summary>The skills panel's wide view, where a skill is put on a button: the right stick on the skills panel closes
    /// <see cref="CharacterPanel"/> and <c>screen_Abilities_Default</c> and opens this one alone (live 2026-12-13, pad, a
    /// player's report: D-pad left there, moving between the buttons, started the quest guide; 20 presses got through in 34 s).</summary>
    public const string SkillsExpanded = "screen_Abilities_Expanded";

    /// <summary>An NPC's interaction options (talk, trade…), open while the player picks one (live 2026-09-30).</summary>
    public const string NpcInteraction = "screen_InteractPopup";

    // The other side panels, not yet opened live. The game lays out each panel as a "<name>_Default" screen plus Left/Right
    // variants; this is every such screen in the registry (292 screens, 2026-09-30), plus WarPlans (no _Default variant).
    // The ActionBar family is the skill assignment, not the HUD bar: its screens stay closed in play. `--debug` names each
    // screen as it opens.
    private static readonly string[] OtherPanels =
    [
        "screen_Abilities_Default", "screen_ActionBar_Default", "screen_ActionBar_Right", "screen_Armory_Default", "screen_Board_Select_Default", "screen_deathmenu_default",
        "screen_deathmenu_hardcore_default", "screen_DruidSkills_Default", "screen_DruidSpirit_Panel_Default",
        "screen_Glyph_Upgrade_V2_Default", "screen_Inventory_default", "screen_Mercenary_Default",
        "screen_NecromancerMechanic_Default", "screen_PaladinMechanic_Default", "screen_PlayerProfile2_Default",
        "screen_PlayerProfile2_InGame_Default", "screen_PlayerProfile_Abilities_Default",
        "screen_PlayerProfile_Abilities_InGame_Default", "screen_PlayerProfile_Accomplishments_Default",
        "screen_PlayerProfile_Accomplishments_InGame_Default", "screen_PlayerProfile_Clan_Default",
        "screen_PlayerProfile_Clan_InGame_Default", "screen_PlayerProfile_Overview_Default",
        "screen_PlayerProfile_Overview_InGame_Default", "screen_Quest_MultiReward_default", "screen_RogueSpecializations_Default",
        "screen_RulerRealm_Select_Default", "screen_Seasonal_ReputationDefault", "screen_seasonalinv_default",
        "screen_SocialWheel_Customization_Default", "screen_SpiritbornMechanic_Default", "screen_Summon_Boss_default",
        "screen_Trading_Default", "screen_Trading_Local_Default", "screen_WarlockMechanic_Default",
        "screen_WarPlanActivities_Default", "screen_WarPlans", "screen_WeaponExpertise_Default",
        // Every other "_Expanded" screen of the registry (329 names, 2026-12-13): the profile's wide views, as the skills panel's.
        "screen_PlayerProfile2_Expanded", "screen_PlayerProfile_Abilities_Expanded", "screen_PlayerProfile_Accomplishments_Expanded",
        "screen_PlayerProfile_Clan_Expanded", "screen_PlayerProfile_Overview_Expanded",
    ];

    // Full screens the player opens on purpose, not yet opened live either. Left out: screens seen open during normal play
    // (Chat, SocialNotifications, ConversationSubtitle, GenericSkillTreeTest, StoreDetails_v2, Mailbox_Right, InGameLogout,
    // FollowerSwap, ModalRenameLoadout, 2026-09-30), and HUD, tooltips, tutorials, popups, front end and debug.
    // WorldTiers, the difficulty statue's menu (Gizmo_World_Tier_Select; tester 2026-11-01: D-pad left there switched the guide),
    // read open only after a character switch, a stale record (§5) that never mutes before it reads closed.
    private static readonly string[] OtherMenus =
    [
        "screen_WorldTiers",
        "screen_Achievements", "screen_BrightnessDialog", "screen_BugReport", "screen_BuildViewer", "screen_CampaignProgress",
        "screen_ChallengeRift", "screen_ChallengeRiftLeaderboards", "screen_Clan", "screen_ClanProfile",
        "screen_ClanProfileWithApplication", "screen_ClanProfileWithInvite", "screen_ClanProfileWithPendingApplication",
        "screen_ClanSettingsMember", "screen_ClanSettingsOfficer", "screen_CodexOfPower", "screen_Collections",
        "screen_ContentReport", "screen_Credits", "screen_Customization", "screen_GameGuide", "screen_GameOptions",
        "screen_HallOfFame", "screen_Hall_Of_Fallen_Heroes", "screen_Hireling", "screen_HirelingDetailsContainer",
        "screen_Inspect", "screen_LootFilter", "screen_Mail", "screen_PartyFinder", "screen_PlayerChoiceUI",
        "screen_PlayerReport", "screen_RaidDifficulty", "screen_Reliquaries", "screen_Reliquary", "screen_SeasonObjectives_V2",
        "screen_SeasonUpgrades", "screen_SocialScreen", "screen_StableMaster", "screen_Store", "screen_StoreDetails",
        "screen_Store_AddOnDetails", "screen_Wardrobe",
    ];

    public static readonly IReadOnlyList<string> Watched =
        [CharacterPanel, MainMenu, Map, Sign, Mailbox, Vendor, Crafting, Stash, SkillAssignment, SkillsExpanded, NpcInteraction, .. OtherPanels, .. OtherMenus];
}

/// <summary>Finds the heap screen registry by scan and reads each screen's open flag (research/client-memory.md §5).</summary>
/// <summary>A scan's finds: name to record address, the allocations whose registry entries held them, and whether those of an
/// earlier scan held them all.</summary>
public sealed record LocateResult(Dictionary<string, long> Records, IReadOnlySet<long> Homes, bool FromHomes);

public static class ScreenRegistryReader
{
    // Registry entry {u64 next, u32 key, u32 padding, u64 value}: the key is the name hash, the value points to the screen
    // record. The padding holds leftover heap bytes (zero in one session, 0x258 in the next), so only the u32 is matched.
    private const int KeyOffsetInEntry = 8, ValueOffsetInEntry = 16, EntryAlignment = 8;

    // Screen record: a bool at +0x10 (open; the next bytes belong to other fields, only this byte toggles) and a u64 at
    // +0x58 that points into the module image on a real record.
    private const int OpenFlagOffset = 0x10, ModulePointerOffset = 0x58;

    // Name hash: h = h * 33 + c over the lowercased ASCII name (u32).
    private const uint HashMultiplier = 33;

    // The registry sits in private read-write heap memory.
    private const uint HeapProtection = NativeMethods.PageReadWrite, HeapType = NativeMethods.MemPrivate;

    private static readonly int RecordReadBytes = ModulePointerOffset + sizeof(long);

    // A scan looks for tens of keys: a table indexed by a key's low 16 bits rejects almost every heap word before the
    // dictionary lookup.
    private const int FilterBits = 16;
    private const uint FilterMask = (1u << FilterBits) - 1;

    public static uint Hash(string name)
    {
        uint h = 0;
        foreach (char c in name) h = unchecked(h * HashMultiplier + char.ToLowerInvariant(c));
        return h;
    }

    /// <summary>Scans heap regions in parallel and returns name to record address, stopping once every name is found.</summary>
    /// <remarks>A name usually has one record that validates, but a stale one can too after a character switch
    /// (research/client-memory.md §5); the first found wins, so the caller passes the records it already distrusts.</remarks>
    /// <param name="exclude">Record addresses never returned.</param>
    public static Dictionary<string, long> Locate(
        IMemoryReader memory, IReadOnlyCollection<string> names, ModuleRange module, IReadOnlySet<long>? exclude = null) =>
        Locate(memory, names, module, exclude, homes: null, CancellationToken.None).Records;

    /// <summary>Like <see cref="Locate(IMemoryReader, IReadOnlyCollection{string}, ModuleRange, IReadOnlySet{long}?)"/>, looking
    /// first in the allocations a registry was found in before, and the rest of the heap only for the names still missing.</summary>
    /// <param name="homes">Allocation bases of earlier finds (<see cref="LocateResult.Homes"/>); null to scan the whole heap.</param>
    /// <param name="cancel">Ends the scan early with what it found so far.</param>
    public static LocateResult Locate(IMemoryReader memory, IReadOnlyCollection<string> names, ModuleRange module,
        IReadOnlySet<long>? exclude, IReadOnlySet<long>? homes, CancellationToken cancel)
    {
        var found = new ConcurrentDictionary<string, long>();
        var foundIn = new ConcurrentDictionary<long, byte>();
        var keys = names.ToDictionary(Hash);
        var filter = new bool[1 << FilterBits];
        foreach (uint key in keys.Keys) filter[key & FilterMask] = true;
        var regions = memory.Regions().Where(r => r.Type == HeapType && r.Protection == HeapProtection).ToList();
        bool fromHomes = false;
        if (homes is { Count: > 0 })
        {
            ScanRegions(regions.Where(r => homes.Contains(r.AllocationBase)));
            fromHomes = found.Count == keys.Count;
            regions.RemoveAll(r => homes.Contains(r.AllocationBase));
        }
        if (!fromHomes) ScanRegions(regions);
        return new LocateResult(new Dictionary<string, long>(found), foundIn.Keys.ToHashSet(), fromHomes);

        void ScanRegions(IEnumerable<MemoryRegion> scanned)
        {
            if (found.Count == keys.Count || cancel.IsCancellationRequested) return;
            BackgroundScan.ForEach(scanned, (region, loop, buffer) =>
            {
                foreach (var (address, data) in RegionWindows.ReadResident(memory, region, buffer))
                {
                    if (loop.IsStopped || cancel.IsCancellationRequested) { loop.Stop(); break; }
                    if (FindInWindow(memory, module, keys, filter, exclude, found, address, data.Span)) foundIn.TryAdd(region.AllocationBase, 0);
                    if (found.Count == keys.Count) { loop.Stop(); break; }
                }
            });
        }
    }

    // True when the window held a record found now.
    private static bool FindInWindow(
        IMemoryReader memory, ModuleRange module, Dictionary<uint, string> keys, bool[] filter, IReadOnlySet<long>? exclude,
        ConcurrentDictionary<string, long> found, long address, ReadOnlySpan<byte> data)
    {
        int first = (int)((EntryAlignment - address % EntryAlignment) % EntryAlignment);
        if (first >= data.Length) return false;
        var slots = MemoryMarshal.Cast<byte, ulong>(data[first..][..((data.Length - first) & ~(EntryAlignment - 1))]);
        var word = new byte[sizeof(long)];
        bool any = false;
        for (int i = 0; i < slots.Length; i++)
        {
            uint key = (uint)slots[i]; // entries are 8-aligned, so a key is the low (little-endian) half of an aligned slot
            if (!filter[key & FilterMask] || !keys.TryGetValue(key, out var name) || found.ContainsKey(name)) continue;
            long entry = address + first + (long)i * EntryAlignment - KeyOffsetInEntry;
            if (!memory.TryRead(entry + ValueOffsetInEntry, word, sizeof(long))) continue;
            long record = BinaryPrimitives.ReadInt64LittleEndian(word);
            if (exclude?.Contains(record) != true && TryReadOpen(memory, record, module) is not null) any |= found.TryAdd(name, record);
        }
        return any;
    }

    /// <summary>Open (true) or closed (false); null when the record is unreadable or no longer looks like a screen record.</summary>
    public static bool? TryReadOpen(IMemoryReader memory, long record, ModuleRange module)
    {
        var bytes = new byte[RecordReadBytes];
        if (record <= 0 || !memory.TryRead(record, bytes, bytes.Length)) return null;
        if (!module.Contains(BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(ModulePointerOffset)))) return null;
        return bytes[OpenFlagOffset] switch { 0 => false, 1 => true, _ => null }; // other values: freed memory (character switch)
    }
}
