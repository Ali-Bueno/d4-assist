using System.Buffers.Binary;
using D4Memory.SceneRoute;
using D4Memory.Scan;

namespace D4Memory.Actors;

/// <summary>
/// Reads the local player's currencies: an array of one entry per eCurrencyType in the local player's slot of the player block
/// (research/client-memory.md §4, currencies). The array is found in the slot by its shape, not at a fixed offset: build
/// 3.3.0.74415 moved it from slot + 0x7688 to + 0x7788 and grew it from 98 to 99 entries.
/// </summary>
public static class CurrencyReader
{
    // Each entry: an i64 amount, then a u32 0 and a u32 tag that every entry shares (0x7FF7 in 3.2.3 and 3.3.0). The entry
    // before the first holds 0xFFFFFFFF where an amount would be. Live 2026-10-28 (3.2.3.73883): gold at 0 (93,051,377 →
    // 93,217,242), the helltide's cinders at 25, the Baneful Hearts at 66; 2026-12-01 (3.3.0.74415): the same types at the
    // same indexes, 99 entries from slot + 0x7788. No field of the schema names it.
    private const int EntryStride = 16;

    /// <summary>Where the array was in the last build checked; tried first.</summary>
    public const int KnownArrayOffset = 0x7788;

    /// <summary>Entries in the array in build 3.3.0.74415 (GlobalData.arCurrencyCaps' length).</summary>
    public const int Count = 99;

    // Fewer entries than any build had (98, 99): a run this short is no currency array.
    private const int MinEntries = 80;

    /// <summary>ItemDefinition.eCurrencyType of Helltide_Currency ("Glut", the cinders) and Helltide_BossSummon_Currency
    /// ("Unheilsherz", the Baneful Heart) in build 3.3.0.74415; the app reads them from the game files (CurrencyTypeReader)
    /// and falls back to these.</summary>
    public const int Cinders = 25, BanefulHearts = 66;

    // Larger than any cap (gold's is 999,999,999,999): a word that isn't an amount.
    private const long MaxAmount = 1_000_000_000_000;

    // The array's offset per slot address, so the slot is searched once per session.
    private static readonly Dictionary<long, int> FoundAt = [];

    /// <summary>The amount of each currency type, indexed by eCurrencyType; null when the player block is unreadable, no slot is
    /// the local player's or its slot holds no currency array.</summary>
    public static IReadOnlyList<long>? Read(IMemoryReader memory, long moduleBase, long gameObjectPointerRva, GameObjectFields? fields = null)
    {
        if (ActivatedWaypointsReader.LocalSlot(memory, moduleBase, gameObjectPointerRva, fields) is not { } slot) return null;
        var bytes = new byte[ActivatedWaypointsReader.SlotBytes];
        if (!memory.TryRead(slot, bytes, bytes.Length)) return null;

        int? known;
        lock (FoundAt) known = FoundAt.TryGetValue(slot, out int at) ? at : null;
        foreach (int start in new[] { known ?? -1, KnownArrayOffset })
            if (start >= 0 && Entries(bytes, start) is { } entries) return entries;

        if (Find(bytes) is not { } found) return null;
        lock (FoundAt) FoundAt[slot] = found;
        return Entries(bytes, found);
    }

    /// <summary>The start of the longest run of currency entries in a slot's bytes; null when none is long enough.</summary>
    public static int? Find(byte[] slot)
    {
        (int Start, int Length) best = (-1, 0);
        for (int start = EntryStride; start + EntryStride <= slot.Length; start += 8)
        {
            int length = RunLength(slot, start);
            if (length > best.Length) best = (start, length);
            if (length > 0) start += (length - 1) * EntryStride; // the rest of this run starts no longer run
        }
        return best.Length >= MinEntries ? best.Start : null;
    }

    private static long[]? Entries(byte[] slot, int start)
    {
        int length = RunLength(slot, start);
        if (length < MinEntries) return null;
        var amounts = new long[length];
        for (int i = 0; i < length; i++) amounts[i] = BinaryPrimitives.ReadInt64LittleEndian(slot.AsSpan(start + i * EntryStride));
        return amounts;
    }

    // Entries from start that hold an amount and the tag of the first one, right after the 0xFFFFFFFF entry; 0 when start
    // begins no such run.
    private static int RunLength(byte[] slot, int start)
    {
        if (start < EntryStride || start + EntryStride > slot.Length) return 0;
        if (BinaryPrimitives.ReadUInt32LittleEndian(slot.AsSpan(start - EntryStride)) != uint.MaxValue) return 0;
        ulong tag = BinaryPrimitives.ReadUInt64LittleEndian(slot.AsSpan(start + 8));
        if (tag == 0 || (uint)tag != 0) return 0;
        int n = 0;
        for (int at = start; at + EntryStride <= slot.Length; at += EntryStride, n++)
        {
            long amount = BinaryPrimitives.ReadInt64LittleEndian(slot.AsSpan(at));
            if (amount is < 0 or >= MaxAmount || BinaryPrimitives.ReadUInt64LittleEndian(slot.AsSpan(at + 8)) != tag) break;
        }
        return n;
    }
}
