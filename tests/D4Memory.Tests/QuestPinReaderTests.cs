using D4Memory.Ui;

namespace D4Memory.Tests;

public class QuestPinReaderTests
{
    private const int Wayward = 540109, SealedDoor = 1058157, Braega = 1057014;
    private const uint HeapType = 0x20000, HeapProtection = 0x04; // MEM_PRIVATE, PAGE_READWRITE

    private static void WriteTablePin(byte[] bytes, int record, int quest, float x, float y)
    {
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x04), x);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x08), y);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x80), quest);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x90), 0x7F7FFFFFu);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x9C), quest);
    }

    private static void WriteSidePin(byte[] bytes, int record, int quest, float x, float y)
    {
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x04), x);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x08), y);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x10), 0x00080001u);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x30), quest);
        BitConverter.TryWriteBytes(bytes.AsSpan(record + 0x44), 0x2B65D19Du);
    }

    private static readonly HashSet<int> Quests = [Wayward, SealedDoor, Braega];

    [Fact]
    public void It_reads_both_kinds_of_pin_with_their_places()
    {
        var bytes = new byte[0x2000];
        WriteTablePin(bytes, 0x100, Wayward, -1428.5f, 471.1f);
        WriteSidePin(bytes, 0x800, SealedDoor, -1738.5f, 68.4f);
        BitConverter.TryWriteBytes(bytes.AsSpan(0x1000), Braega); // only named
        var memory = new FakeMemoryReader();
        memory.AddRegion(0x10000, bytes, HeapType, HeapProtection);

        var pins = new QuestPinReader(memory).Read(Quests);

        Assert.Equal([new QuestPin(Wayward, -1428.5f, 471.1f), new QuestPin(SealedDoor, -1738.5f, 68.4f)], pins);
    }

    [Fact]
    public void A_pin_at_zero_or_of_a_quest_not_asked_for_is_left_out()
    {
        var bytes = new byte[0x2000];
        WriteSidePin(bytes, 0x100, SealedDoor, 0, 0);
        WriteSidePin(bytes, 0x400, 999999, 10, 20);
        var memory = new FakeMemoryReader();
        memory.AddRegion(0x10000, bytes, HeapType, HeapProtection);

        Assert.Empty(new QuestPinReader(memory).Read(Quests));
    }
}
