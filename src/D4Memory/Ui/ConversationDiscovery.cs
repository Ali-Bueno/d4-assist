using System.Buffers.Binary;
using D4Memory.Scan;

namespace D4Memory.Ui;

/// <summary>
/// Finds the conversation addresses (research/client-memory.md §5) in the module's writable data by what they hold, so a
/// game update needs no new constants. Each search only succeeds while its state is live: the playing list while a
/// conversation plays, the dialogue menu while it is open. A search reads every pointer in the data once (about a second).
/// </summary>
public static class ConversationDiscovery
{
    private const ulong MinPointer = 0x10000, MaxPointer = 0x7FFF_FFFF_0000;
    private const int PrevOffset = 8; // a node: next, prev
    // The dialogue menu's slots (research/client-memory.md §5, live 2026-12-08, build 3.3.0): free slots start
    // FFFFFFFF 7FFFFFFF and share one module pointer at +0x10; every slot holds FFFFFFFF at +0x1C.
    private const int SlotPointerOffset = 0x10, SlotEndMarkerOffset = 0x1C, MinFreeSlots = 2;
    private const uint SlotEndMarker = 0xFFFFFFFF, FreeSlotSecondWord = 0x7FFFFFFF;

    /// <summary>The list head H: a data word whose nodes link back to H in both directions, each holding a conversation SNO.</summary>
    /// <param name="skip">Data addresses already ruled out.</param>
    public static long? FindPlayingList(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> data, ModuleRange module, ConversationOffsets layout, Func<int, bool> isConversation,
        Func<long, bool>? skip = null)
    {
        var node = new byte[layout.NodeSnoOffset + sizeof(int)];
        foreach (var (head, first, _) in Words(memory, data, module))
            if (first != (ulong)head && skip?.Invoke(head) != true && IsConversationList(memory, head, (long)first, node, layout, isConversation))
                return head;
        return null;
    }

    // Walks next links from the first node until they return to the head; every prev link and SNO must fit.
    private static bool IsConversationList(
        IMemoryReader memory, long head, long first, byte[] node, ConversationOffsets layout, Func<int, bool> isConversation)
    {
        long previous = head, current = first;
        for (int i = 0; i < ConversationReader.MaxPlaying; i++)
        {
            if (!memory.TryRead(current, node, node.Length)) return false;
            if (BinaryPrimitives.ReadInt64LittleEndian(node.AsSpan(PrevOffset)) != previous) return false;
            if (!isConversation(BinaryPrimitives.ReadInt32LittleEndian(node.AsSpan(layout.NodeSnoOffset)))) return false;
            (previous, current) = (current, BinaryPrimitives.ReadInt64LittleEndian(node));
            if (current == head) return true;
        }
        return false;
    }

    /// <summary>The dialogue menu's slot array (see <see cref="MenuOptionsCandidates"/>), the first match.</summary>
    /// <param name="skip">Data addresses already ruled out.</param>
    public static long? FindMenuOptions(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> data, ModuleRange module, ConversationOffsets layout, Func<int, bool> isConversation,
        Func<long, bool>? skip = null) =>
        MenuOptionsCandidates(memory, data, module, layout, isConversation, skip).Cast<long?>().FirstOrDefault();

    /// <summary>
    /// Every data address shaped like the open dialogue menu, in address order: filled slots from the first (each a
    /// conversation SNO or 0, at least one conversation) followed by free slots that all hold the same module pointer.
    /// </summary>
    /// <param name="skip">Data addresses already ruled out.</param>
    public static IEnumerable<long> MenuOptionsCandidates(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> data, ModuleRange module, ConversationOffsets layout, Func<int, bool> isConversation,
        Func<long, bool>? skip = null)
    {
        int stride = layout.OptionStride;
        foreach (var region in data)
        {
            var bytes = new byte[checked((int)region.Size)];
            if (!memory.TryRead(region.Address, bytes, bytes.Length)) continue;
            for (int at = 0; at + stride <= bytes.Length; at += sizeof(long))
            {
                if (!IsFilledSlot(bytes, at, module) || at >= stride && IsFilledSlot(bytes, at - stride, module)) continue;
                if (IsMenuAt(bytes, at, layout, module, isConversation) && skip?.Invoke(region.Address + at) != true) yield return region.Address + at;
            }
        }
    }

    // Filled slots from `start`, then at least MinFreeSlots free ones with one shared module pointer.
    private static bool IsMenuAt(byte[] bytes, int start, ConversationOffsets layout, ModuleRange module, Func<int, bool> isConversation)
    {
        int stride = layout.OptionStride, at = start, conversations = 0;
        for (int n = 0; n < ConversationReader.MaxOptions && at + stride <= bytes.Length && IsFilledSlot(bytes, at, module); n++, at += stride)
        {
            int sno = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at + layout.OptionSnoOffset));
            if (sno != 0 && !isConversation(sno)) return false;
            if (sno != 0) conversations++;
        }
        if (conversations == 0 || at + MinFreeSlots * stride > bytes.Length) return false;
        long shared = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(at + SlotPointerOffset));
        for (int n = 0; n < MinFreeSlots; n++, at += stride)
            if (!IsFreeSlot(bytes, at) || BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(at + SlotPointerOffset)) != shared) return false;
        return module.Contains(shared);
    }

    // A filled slot: not free, a heap pointer at +0x10 and the -1 at +0x1C that every slot has.
    private static bool IsFilledSlot(byte[] bytes, int at, ModuleRange module)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at)) == ConversationReader.FreeSlot) return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + SlotEndMarkerOffset)) != SlotEndMarker) return false;
        ulong pointer = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(at + SlotPointerOffset));
        return pointer is >= MinPointer and <= MaxPointer && !module.Contains((long)pointer);
    }

    // A free slot: FFFFFFFF 7FFFFFFF, then the module pointer at +0x10 and the -1 at +0x1C.
    private static bool IsFreeSlot(byte[] bytes, int at) =>
        BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at)) == ConversationReader.FreeSlot
        && BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + sizeof(uint))) == FreeSlotSecondWord
        && BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + SlotEndMarkerOffset)) == SlotEndMarker;

    // Every 8-aligned heap-looking u64 in the data, with the u32 after it.
    private static IEnumerable<(long At, ulong Value, uint Next)> Words(IMemoryReader memory, IReadOnlyList<MemoryRegion> data, ModuleRange module)
    {
        var buffer = new byte[RegionWindows.DefaultWindowBytes];
        foreach (var region in data)
            foreach (var (address, window) in RegionWindows.ReadRegion(memory, region, buffer))
            {
                // The window's bytes are copied per hit: the buffer is reused once this window is done.
                var bytes = window.ToArray();
                for (int i = (int)((8 - address % 8) % 8); i + 12 <= bytes.Length; i += 8)
                {
                    ulong value = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(i));
                    if (value is < MinPointer or > MaxPointer || module.Contains((long)value)) continue;
                    yield return (address + i, value, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i + 8)));
                }
            }
    }
}
