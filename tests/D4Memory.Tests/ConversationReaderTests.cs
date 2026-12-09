using System.Buffers.Binary;
using D4Memory.SceneRoute;
using D4Memory.Ui;

namespace D4Memory.Tests;

public class ConversationReaderTests
{
    private const long ModuleBase = 0x7FF700000000, Node = 0x1EC00001000;
    private static readonly ConversationOffsets Offsets =
        GameBuildOffsetsTable.ConversationLayout with { DialogueMenuRva = 0x3608C38, PlayingListRva = 0x309FE08 };

    [Fact]
    public void ClosedMenuAndEmptyList_ReadEmpty()
    {
        var memory = Module(options: [], playingSno: null);

        var snapshot = ConversationReader.TryRead(memory, ModuleBase, Offsets)!;

        Assert.Empty(snapshot.MenuOptions);
        Assert.Empty(snapshot.Playing);
    }

    [Fact]
    public void OpenMenuAndAPlayingNode_ReadTheirSnos()
    {
        // Bryce, Cerrigar (live 2026-12-08): a quest option (no conversation), then QST_Scos_Cerrigar_Fetch_03.
        var memory = Module(options: [0, 1243329], playingSno: 1243329);

        var snapshot = ConversationReader.TryRead(memory, ModuleBase, Offsets)!;

        Assert.Equal([0, 1243329], snapshot.MenuOptions);
        Assert.Equal([1243329], snapshot.Playing);
    }

    private static FakeMemoryReader Module(IReadOnlyList<int> options, int? playingSno)
    {
        long head = ModuleBase + Offsets.PlayingListRva;
        var data = new byte[0x3610000];
        ConversationFixtures.WriteMenu(data, Offsets.DialogueMenuRva, options, ModuleBase + 0x3387B50);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan((int)Offsets.PlayingListRva), playingSno is null ? head : Node);

        var memory = new FakeMemoryReader();
        memory.AddRegion(ModuleBase, data);
        if (playingSno is { } sno)
        {
            var node = new byte[0x40];
            BinaryPrimitives.WriteInt64LittleEndian(node, head); // next: back to the head
            BinaryPrimitives.WriteInt32LittleEndian(node.AsSpan(Offsets.NodeSnoOffset), sno);
            memory.AddRegion(Node, node);
        }
        return memory;
    }
}
