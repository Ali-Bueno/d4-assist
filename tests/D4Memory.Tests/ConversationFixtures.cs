using System.Buffers.Binary;
using D4Memory.SceneRoute;
using D4Memory.Ui;

namespace D4Memory.Tests;

/// <summary>Writes conversation records the way build 3.3.0 lays them out (research/client-memory.md §5).</summary>
public static class ConversationFixtures
{
    /// <summary>The dialogue menu's slots at <paramref name="rva"/>: the options filled from the first, then free slots.</summary>
    public static void WriteMenu(byte[] module, long rva, IReadOnlyList<int> options, long freePointer)
    {
        int stride = GameBuildOffsetsTable.ConversationLayout.OptionStride;
        for (int i = 0; i < ConversationReader.MaxOptions + 1; i++)
        {
            var slot = module.AsSpan((int)rva + i * stride, stride);
            slot.Clear();
            bool filled = i < options.Count;
            BinaryPrimitives.WriteUInt32LittleEndian(slot, filled ? 0x372266C6 : ConversationReader.FreeSlot);
            BinaryPrimitives.WriteUInt32LittleEndian(slot[4..], filled ? 0x9E78E7AB : 0x7FFFFFFF);
            BinaryPrimitives.WriteInt64LittleEndian(slot[0x10..], filled ? 0x230EAF4F170 : freePointer);
            BinaryPrimitives.WriteUInt32LittleEndian(slot[0x1C..], 0xFFFFFFFF);
            if (filled) BinaryPrimitives.WriteInt32LittleEndian(slot[GameBuildOffsetsTable.ConversationLayout.OptionSnoOffset..], options[i]);
        }
    }
}
