using System.Buffers.Binary;
using System.Text.Json;
using D4Assist.Game;
using D4Memory.SceneRoute;
using D4Memory.Tests;

namespace D4Assist.Tests;

public class ConversationAddressesTests : IDisposable
{
    private const long ModuleBase = 0x7FF700000000, MenuRva = 0x100, PlayingRva = 0x600, FreePointerRva = 0x780, Node = 0x1EC00001000;
    private const uint Build = 0x6AFB6217;
    private const int Option = 843567;
    private static readonly TimeSpan Settled = DialogueMenuSync.Settle + TimeSpan.FromSeconds(1);

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"d4assist-addresses-{Guid.NewGuid():N}.json");
    private readonly byte[] _module = new byte[0x800];
    private readonly FakeMemoryReader _memory = new();
    private DateTime _now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    public ConversationAddressesTests()
    {
        SetMenu(open: false);
        _memory.AddRegion(ModuleBase, _module);
        var node = new byte[0x40];
        BinaryPrimitives.WriteInt64LittleEndian(node, ModuleBase + PlayingRva);
        BinaryPrimitives.WriteInt64LittleEndian(node.AsSpan(8), ModuleBase + PlayingRva);
        BinaryPrimitives.WriteInt32LittleEndian(node.AsSpan(GameBuildOffsetsTable.ConversationLayout.NodeSnoOffset), Option);
        _memory.AddRegion(Node, node);
        SetPlaying(false);
    }

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void UnconfirmedMenu_MutesNothingAndIsDroppedWhenFullWithTheScreenClosed()
    {
        SaveFile(menuRva: MenuRva);
        var addresses = Addresses();
        SetMenu(open: true);

        Assert.Empty(addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: false)!.MenuOptions);
        _now += Settled;
        addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: false);

        Assert.Null(addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: false));
    }

    [Fact]
    public void MenuInStepWithTheScreen_IsConfirmedAndSaved()
    {
        SaveFile(menuRva: MenuRva);
        var addresses = Addresses();
        SetMenu(open: true);
        Settle(addresses, screenOpen: true);
        SetMenu(open: false);
        Settle(addresses, screenOpen: false);
        SetMenu(open: true);

        Assert.Equal([Option], addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: true)!.MenuOptions);
        Assert.Equal(MenuRva, Saved().GetProperty("DialogueMenuRva").GetInt64());
        Assert.True(Saved().GetProperty("DialogueMenuConfirmed").GetBoolean());
    }

    [Fact]
    public void MenuOfTheOlderLayout_IsIgnored()
    {
        File.WriteAllText(_file, $$"""{ "0x{{Build:X8}}": { "PlayingListRva": 0, "OptionsPointerRva": {{MenuRva}} } }""");
        SetMenu(open: true);

        Assert.Null(Addresses().Read(_memory, ModuleBase, Build, npcScreenOpen: true));
    }

    [Fact]
    public void ScreenUnknown_LeavesTheMenuUnused()
    {
        SaveFile(menuRva: MenuRva, menuConfirmed: true);
        SetMenu(open: true);

        Assert.Null(Addresses().Read(_memory, ModuleBase, Build, npcScreenOpen: null));
    }

    [Fact]
    public void PlayingListSeenEmpty_IsConfirmedAndSaved()
    {
        SaveFile(playingRva: PlayingRva);
        var addresses = Addresses();
        addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: null);
        SetPlaying(true);

        Assert.Equal([Option], addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: null)!.Playing);
        Assert.True(Saved().GetProperty("PlayingListConfirmed").GetBoolean());
    }

    [Fact]
    public void PlayingListNeverEmpty_MutesNothingAndIsDroppedAfterTheLimit()
    {
        SaveFile(playingRva: PlayingRva);
        var addresses = Addresses();
        SetPlaying(true);

        Assert.Empty(addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: null)!.Playing);
        _now += TimeSpan.FromMinutes(11);
        addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: null);

        Assert.Null(addresses.Read(_memory, ModuleBase, Build, npcScreenOpen: null));
        Assert.Equal(0, Saved().GetProperty("PlayingListRva").GetInt64());
    }

    private ConversationAddresses Addresses() => new(_file, sno => sno == Option, now: () => _now);

    // Reads once when the screen changes and once more after it settled.
    private void Settle(ConversationAddresses addresses, bool screenOpen)
    {
        addresses.Read(_memory, ModuleBase, Build, screenOpen);
        _now += Settled;
        addresses.Read(_memory, ModuleBase, Build, screenOpen);
    }

    private void SaveFile(long playingRva = 0, long menuRva = 0, bool menuConfirmed = false) =>
        File.WriteAllText(_file, $$"""
            { "0x{{Build:X8}}": { "PlayingListRva": {{playingRva}}, "DialogueMenuRva": {{menuRva}}, "DialogueMenuConfirmed": {{(menuConfirmed ? "true" : "false")}} } }
            """);

    private void SetMenu(bool open) => ConversationFixtures.WriteMenu(_module, MenuRva, open ? [Option] : [], ModuleBase + FreePointerRva);

    private void SetPlaying(bool talking) => BinaryPrimitives.WriteInt64LittleEndian(_module.AsSpan((int)PlayingRva), talking ? Node : ModuleBase + PlayingRva);

    private JsonElement Saved() => JsonDocument.Parse(File.ReadAllText(_file)).RootElement.GetProperty($"0x{Build:X8}");
}
