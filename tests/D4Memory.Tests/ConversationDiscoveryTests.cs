using System.Buffers.Binary;
using D4Memory.Scan;
using D4Memory.SceneRoute;
using D4Memory.Ui;

namespace D4Memory.Tests;

public class ConversationDiscoveryTests
{
    private const long ModuleBase = 0x7FF700000000, HeadRva = 0x100, NodeA = 0x1EC00001000, NodeB = 0x1EC00002000;
    private const int Conversation = 843567, NotConversation = 12;
    private static readonly ConversationOffsets Layout = GameBuildOffsetsTable.ConversationLayout;
    private static readonly ModuleRange Module = new(ModuleBase, 0x1000);

    [Fact]
    public void ListOfConversations_IsFound()
    {
        var memory = List((NodeA, Conversation), (NodeB, Conversation));

        Assert.Equal(ModuleBase + HeadRva, Find(memory));
    }

    [Fact]
    public void ListWithAnotherRecordAfterTheFirst_IsNotFound()
    {
        var memory = List((NodeA, Conversation), (NodeB, NotConversation));

        Assert.Null(Find(memory));
    }

    [Fact]
    public void ListThatNeverReturnsToItsHead_IsNotFound()
    {
        var memory = List([(NodeA, Conversation)], lastNext: NodeB); // next leads away and never back

        Assert.Null(Find(memory));
    }

    [Fact]
    public void SkippedHead_IsNotFound()
    {
        var memory = List((NodeA, Conversation));

        Assert.Null(ConversationDiscovery.FindPlayingList(memory, Data(memory), Module, Layout, IsConversation, at => at == ModuleBase + HeadRva));
    }

    [Fact]
    public void OpenMenu_IsFoundAtItsFirstSlot()
    {
        var memory = Menu([0, Conversation]);

        Assert.Equal([ModuleBase + MenuRva], ConversationDiscovery.MenuOptionsCandidates(memory, Data(memory), Module, Layout, IsConversation));
    }

    [Fact]
    public void ClosedMenu_IsNotFound()
    {
        var memory = Menu([]);

        Assert.Empty(ConversationDiscovery.MenuOptionsCandidates(memory, Data(memory), Module, Layout, IsConversation));
    }

    [Fact]
    public void SlotsWithAnotherRecord_AreNotFound()
    {
        var memory = Menu([Conversation, NotConversation]);

        Assert.Empty(ConversationDiscovery.MenuOptionsCandidates(memory, Data(memory), Module, Layout, IsConversation));
    }

    private const long MenuRva = 0x400;

    private static FakeMemoryReader Menu(int[] options)
    {
        var data = new byte[0x1000];
        ConversationFixtures.WriteMenu(data, MenuRva, options, freePointer: ModuleBase + 0x800);
        var memory = new FakeMemoryReader();
        memory.AddRegion(ModuleBase, data);
        return memory;
    }

    private static long? Find(FakeMemoryReader memory) => ConversationDiscovery.FindPlayingList(memory, Data(memory), Module, Layout, IsConversation);

    // Only the module's data is searched; the nodes live on the heap.
    private static IReadOnlyList<MemoryRegion> Data(FakeMemoryReader memory) => memory.Regions().Take(1).ToList();

    private static bool IsConversation(int sno) => sno == Conversation;

    // A circular doubly linked list: head (in the module data) -> nodes -> head.
    private static FakeMemoryReader List(params (long Address, int Sno)[] nodes) => List(nodes, lastNext: null);

    private static FakeMemoryReader List((long Address, int Sno)[] nodes, long? lastNext)
    {
        long head = ModuleBase + HeadRva;
        var data = new byte[0x200];
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan((int)HeadRva), nodes[0].Address);
        var memory = new FakeMemoryReader();
        memory.AddRegion(ModuleBase, data);
        for (int i = 0; i < nodes.Length; i++)
        {
            var node = new byte[0x40];
            BinaryPrimitives.WriteInt64LittleEndian(node, i + 1 < nodes.Length ? nodes[i + 1].Address : lastNext ?? head);
            BinaryPrimitives.WriteInt64LittleEndian(node.AsSpan(8), i > 0 ? nodes[i - 1].Address : head);
            BinaryPrimitives.WriteInt32LittleEndian(node.AsSpan(Layout.NodeSnoOffset), nodes[i].Sno);
            memory.AddRegion(nodes[i].Address, node);
        }
        return memory;
    }
}
