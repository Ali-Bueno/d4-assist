using D4Memory.SceneRoute;
using D4Memory.Pools;
using D4Memory.Scan;

namespace D4Memory.Actors;

/// <summary>
/// Reads the quests the local character has completed: a hash set of quest SNOs behind the game's player block
/// (research/client-memory.md §4, completed quests). The game hides a freed stronghold's map icon by it.
/// </summary>
public static class CompletedQuestsReader
{
    // [[[G + GameObjectFields.PlayerBlock (0xA80)] + 0xA8] + 0] → the set's buffer: capacity (u32) at +0x10, entry size (u32, 16) at +0x14, entries from +0x50,
    // each a chain pointer (or 0) and the quest SNO at +8 (live 2026-11-13, build 3.2.3: 335 entries of 512 on a character that
    // had freed six strongholds, all six among them and no other of the 21; a second character's set, at another buffer, held
    // 296 quests and no stronghold; the stronghold the user then freed was absent before and present after).
    private const int ContainerOffset = 0xA8, CapacityOffset = 0x10, EntrySizeOffset = 0x14,
        EntriesOffset = 0x50, EntrySize = 16, SnoInEntry = 8;

    /// <summary>A larger capacity is no quest set.</summary>
    public const int MaxCapacity = 1 << 16;

    /// <summary>The quest SNOs of the local character's completed quests; null when the set is unreadable or has no set's shape.</summary>
    public static IReadOnlySet<int>? Read(IMemoryReader memory, long moduleBase, long gameObjectPointerRva, GameObjectFields? fields = null)
    {
        if (!PoolContainer.TryReadU64(memory, moduleBase + gameObjectPointerRva, out ulong g) || g == 0) return null;
        if (!PoolContainer.TryReadU64(memory, (long)g + (fields ?? GameObjectFields.Known).PlayerBlock, out ulong block) || block == 0) return null;
        int known = s_containerOffset;
        if (ReadSet(memory, (long)block + known) is { } set) return set;
        if (known != ContainerOffset && ReadSet(memory, (long)block + ContainerOffset) is { } atKnown) return atKnown;
        // An update that moved the set's pointer in the block: the nearest pointer in the block's first bytes that leads to a
        // buffer of the set's shape (capacity, 16-byte entries) is taken and kept.
        for (int d = 8; d <= SearchBytes; d += 8)
            foreach (int o in new[] { known - d, known + d })
                if (o >= 0 && ReadSet(memory, (long)block + o) is { } moved)
                {
                    s_containerOffset = o;
                    return moved;
                }
        return null;
    }

    // The set's pointer in the player block: 0xA8 in 3.2.3 and 3.3.0; searched this far around it when it reads no set.
    private static volatile int s_containerOffset = ContainerOffset;
    private const int SearchBytes = 0x200;

    private static IReadOnlySet<int>? ReadSet(IMemoryReader memory, long containerField)
    {
        if (!PoolContainer.TryReadU64(memory, containerField, out ulong container) || container is 0 or < 0x10000 or > 0x7FFF_FFFF_0000) return null;
        if (!PoolContainer.TryReadU64(memory, (long)container, out ulong buffer) || buffer == 0) return null;
        if (!PoolContainer.TryReadU32(memory, (long)buffer + CapacityOffset, out uint capacity) || capacity is 0 or > MaxCapacity) return null;
        if (!PoolContainer.TryReadU32(memory, (long)buffer + EntrySizeOffset, out uint entrySize) || entrySize != EntrySize) return null;
        var entries = new byte[capacity * EntrySize];
        if (!memory.TryRead((long)buffer + EntriesOffset, entries, entries.Length)) return null;
        var quests = new HashSet<int>();
        for (int i = 0; i < capacity; i++)
        {
            int sno = BitConverter.ToInt32(entries, i * EntrySize + SnoInEntry);
            if (sno is not (0 or -1)) quests.Add(sno);
        }
        return quests;
    }
}
