using D4Memory.SceneRoute;
using D4Memory.Pools;
using D4Memory.Scan;

namespace D4Memory.Actors;

/// <summary>
/// Reads the waypoints the local player has activated: <c>PlayerSavedData.arWaypointsActivated</c> in the local player's slot
/// of the game's player block (research/client-memory.md §4, activated waypoints).
/// </summary>
public static class ActivatedWaypointsReader
{
    // [G + GameObjectFields.PlayerBlock (0xA80)] → player block; four slots from +0x1F8, 0xF520 apart, each with its u32 index at +0 and its PlayerSavedData
    // at +0xE0 (live 2026-10-18, build 3.2.3.73883).
    private const int FirstSlotOffset = 0x1F8, SlotStride = 0xF520, SavedDataOffset = 0xE0;

    /// <summary>Player slots in a game.</summary>
    public const int SlotCount = 4;

    /// <summary>Bytes of one player slot (the distance between slots).</summary>
    public const int SlotBytes = SlotStride;

    // PlayerSavedData: tHotbarBtnAssignments (0x60 bytes) at +0, arWaypointsActivated (64 × u32 LevelArea SNO) at +0x78.
    private const int HotbarBytes = 0x60, WaypointsOffset = 0x78;

    /// <summary>Slots in arWaypointsActivated.</summary>
    public const int WaypointSlots = 64;

    private const uint Unassigned = uint.MaxValue;

    /// <summary>
    /// The LevelArea SNOs of the local player's activated waypoints, in activation order; null when the player block is
    /// unreadable or no slot is the local player's. The list ends at the first word that is no <paramref name="waypointLevelAreas"/>
    /// entry: the local slot held other data right after its last waypoint (live), so nothing else is ever read as one.
    /// </summary>
    public static IReadOnlyList<int>? Read(
        IMemoryReader memory, long moduleBase, long gameObjectPointerRva, IReadOnlySet<int> waypointLevelAreas, GameObjectFields? fields = null)
    {
        if (LocalSlot(memory, moduleBase, gameObjectPointerRva, fields) is not { } slot) return null;
        var bytes = new byte[SlotBytes];
        if (!memory.TryRead(slot, bytes, bytes.Length)) return null;
        int known = s_waypointsOffset;
        var activated = RunAt(bytes, known, waypointLevelAreas);
        if (activated.Count == 0 && known != KnownWaypointsOffset) activated = RunAt(bytes, KnownWaypointsOffset, waypointLevelAreas);
        if (activated.Count > 0) return activated;
        // Every character has activated a waypoint: none at the known place means an update moved the list in the slot.
        // The longest run of waypoint LevelArea SNOs in the slot is taken (at least two, a single word could be chance).
        (int Offset, int Length) best = (known, 0);
        for (int o = 0; o + sizeof(uint) <= bytes.Length; o += sizeof(uint))
        {
            int length = RunAt(bytes, o, waypointLevelAreas).Count;
            if (length > best.Length) best = (o, length);
        }
        if (best.Length < 2) return activated;
        s_waypointsOffset = best.Offset;
        return RunAt(bytes, best.Offset, waypointLevelAreas);
    }

    // Where the list starts in the slot: saved data + 0x78 in 3.2.3 and 3.3.0; moved by Read when an update moves it.
    private const int KnownWaypointsOffset = SavedDataOffset + WaypointsOffset;
    private static volatile int s_waypointsOffset = KnownWaypointsOffset;

    private static List<int> RunAt(byte[] slot, int offset, IReadOnlySet<int> waypointLevelAreas)
    {
        var activated = new List<int>();
        for (int w = 0; w < WaypointSlots && offset + (w + 1) * sizeof(uint) <= slot.Length; w++)
        {
            int levelArea = BitConverter.ToInt32(slot, offset + w * sizeof(uint));
            if (!waypointLevelAreas.Contains(levelArea)) break;
            activated.Add(levelArea);
        }
        return activated;
    }

    /// <summary>The address of the local player's slot in the player block; null when the block is unreadable or no slot is
    /// the local player's.</summary>
    public static long? LocalSlot(IMemoryReader memory, long moduleBase, long gameObjectPointerRva, GameObjectFields? fields = null)
    {
        if (!PoolContainer.TryReadU64(memory, moduleBase + gameObjectPointerRva, out ulong g) || g == 0) return null;
        if (!PoolContainer.TryReadU64(memory, (long)g + (fields ?? GameObjectFields.Known).PlayerBlock, out ulong block) || block == 0) return null;
        for (int i = 0; i < SlotCount; i++)
        {
            long slot = (long)block + FirstSlotOffset + (long)i * SlotStride;
            if (!PoolContainer.TryReadU32(memory, slot, out uint index)) return null;
            if (index != i)
            {
                if (index == 0) continue; // a slot zeroed when its player left
                return null; // not the player block
            }
            if (IsLocal(memory, slot + SavedDataOffset)) return slot;
        }
        return null;
    }

    /// <summary>True when <paramref name="block"/> is the player block (GameObjectFields' check): one of its slots carries its own
    /// index and the local player's hotbar; the slots before it carry their index or are zeroed (a player who left).</summary>
    public static bool IsPlayerBlock(IMemoryReader memory, long block)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            long slot = block + FirstSlotOffset + (long)i * SlotStride;
            if (!PoolContainer.TryReadU32(memory, slot, out uint index) || (index != i && index != 0)) return false;
            if (index == i && IsLocal(memory, slot + SavedDataOffset)) return true;
        }
        return false;
    }

    // Only the local player's slot carries its hotbar (power SNOs); the other players' slots read Unassigned there (live: two
    // other players in Temis, research/client-memory.md §4).
    private static bool IsLocal(IMemoryReader memory, long savedData)
    {
        var hotbar = new byte[HotbarBytes];
        if (!memory.TryRead(savedData, hotbar, hotbar.Length)) return false;
        for (int o = 0; o < HotbarBytes; o += sizeof(uint))
        {
            uint word = BitConverter.ToUInt32(hotbar, o);
            if (word != Unassigned && word != 0) return true;
        }
        return false;
    }
}
