using System.Buffers.Binary;
using D4Memory.Scan;

namespace D4Memory.Ui;

/// <summary>Where the conversation state lives in one build (research/client-memory.md §5, live 2026-09-29 and 2026-12-08).</summary>
/// <param name="DialogueMenuRva">The dialogue menu's option slots, inline in the module data; filled from the first, a free slot starts with <see cref="ConversationReader.FreeSlot"/>.</param>
/// <param name="OptionStride">Bytes per slot.</param>
/// <param name="OptionSnoOffset">Offset of a slot's ConversationDefinition SNO (0 for an option that is not a conversation, e.g. a quest).</param>
/// <param name="PlayingListRva">Head of the doubly linked list of playing conversations (next, prev); it points to itself when empty.</param>
/// <param name="NodeSnoOffset">Offset of a playing node's ConversationDefinition SNO.</param>
public sealed record ConversationOffsets(long DialogueMenuRva, int OptionStride, int OptionSnoOffset, long PlayingListRva, int NodeSnoOffset);

/// <summary>The dialogue menu's offered conversations (empty when the menu is closed) and the conversations playing now.</summary>
public sealed record ConversationSnapshot(IReadOnlyList<int> MenuOptions, IReadOnlyList<int> Playing);

/// <summary>Reads the dialogue menu and the playing-conversation list through static module addresses; a part whose RVA is
/// 0 (not found yet for the build) reads as empty.</summary>
public static class ConversationReader
{
    /// <summary>The first u32 of a free option slot.</summary>
    public const uint FreeSlot = 0xFFFFFFFF;
    /// <summary>Slots read at most: 13 were seen in a row (Bryce, Cerrigar, 2026-12-08), menus offer a handful.</summary>
    public const int MaxOptions = 12;
    /// <summary>A list walk stops after this many nodes, against a torn or foreign read.</summary>
    public const int MaxPlaying = 16;

    public static ConversationSnapshot? TryRead(IMemoryReader memory, long moduleBase, ConversationOffsets offsets)
    {
        var menu = new List<int>();
        var word = new byte[sizeof(long)];
        if (offsets.DialogueMenuRva != 0)
        {
            var slots = new byte[MaxOptions * offsets.OptionStride];
            if (!memory.TryRead(moduleBase + offsets.DialogueMenuRva, slots, slots.Length)) return null;
            for (int at = 0; at < slots.Length && BinaryPrimitives.ReadUInt32LittleEndian(slots.AsSpan(at)) != FreeSlot; at += offsets.OptionStride)
                menu.Add(BinaryPrimitives.ReadInt32LittleEndian(slots.AsSpan(at + offsets.OptionSnoOffset)));
        }

        var playing = new List<int>();
        long head = moduleBase + offsets.PlayingListRva, node = head;
        for (int i = 0; i < MaxPlaying && offsets.PlayingListRva != 0; i++)
        {
            if (!memory.TryRead(node, word, sizeof(long))) return null;
            node = BinaryPrimitives.ReadInt64LittleEndian(word);
            if (node == head) break;
            if (!memory.TryRead(node + offsets.NodeSnoOffset, word, sizeof(int))) return null;
            playing.Add(BinaryPrimitives.ReadInt32LittleEndian(word));
        }
        return new ConversationSnapshot(menu, playing);
    }
}
