using System.Buffers.Binary;
using System.Text.Json;
using D4Assist.Game;
using D4Memory.SceneRoute;
using D4Memory.Tests;

namespace D4Assist.Tests;

public class ConversationAddressesTests : IDisposable
{
    private const long ModuleBase = 0x7FF700000000, MenuRva = 0x100, OptionsRva = 0x400;
    private const uint Build = 0x6AFB6217;
    private const int Option = 843567;
    private static readonly int OptionSnoOffset = GameBuildOffsetsTable.ConversationLayout.OptionSnoOffset;

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"d4assist-addresses-{Guid.NewGuid():N}.json");
    private readonly byte[] _module = new byte[0x800];
    private readonly FakeMemoryReader _memory = new();
    private DateTime _now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    public ConversationAddressesTests()
    {
        BinaryPrimitives.WriteInt64LittleEndian(_module.AsSpan((int)MenuRva), ModuleBase + OptionsRva);
        BinaryPrimitives.WriteInt32LittleEndian(_module.AsSpan((int)OptionsRva + OptionSnoOffset), Option);
        _memory.AddRegion(ModuleBase, _module);
    }

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void MenuSavedByAnOlderVersion_MutesNothingUntilSeenEmpty()
    {
        File.WriteAllText(_file, $$"""{ "0x{{Build:X8}}": { "PlayingListRva": 0, "OptionsPointerRva": {{MenuRva}} } }""");
        var addresses = Addresses();
        SetMenuCount(1);

        Assert.Empty(addresses.Read(_memory, ModuleBase, Build)!.MenuOptions);
    }

    [Fact]
    public void MenuSeenEmpty_IsConfirmedAndSaved()
    {
        File.WriteAllText(_file, $$"""{ "0x{{Build:X8}}": { "PlayingListRva": 0, "OptionsPointerRva": {{MenuRva}} } }""");
        var addresses = Addresses();
        SetMenuCount(0);
        addresses.Read(_memory, ModuleBase, Build);
        SetMenuCount(1);

        Assert.Equal([Option], addresses.Read(_memory, ModuleBase, Build)!.MenuOptions);
        Assert.True(Saved().GetProperty("OptionsPointerConfirmed").GetBoolean());
        Assert.Equal([Option], Addresses().Read(_memory, ModuleBase, Build)!.MenuOptions);
    }

    [Fact]
    public void MenuNeverEmpty_IsDroppedAfterTheLimit()
    {
        File.WriteAllText(_file, $$"""{ "0x{{Build:X8}}": { "PlayingListRva": 0, "OptionsPointerRva": {{MenuRva}} } }""");
        var addresses = Addresses();
        SetMenuCount(1);
        addresses.Read(_memory, ModuleBase, Build);
        _now += TimeSpan.FromMinutes(11);
        addresses.Read(_memory, ModuleBase, Build);

        Assert.Null(addresses.Read(_memory, ModuleBase, Build));
        Assert.Equal(0, Saved().GetProperty("OptionsPointerRva").GetInt64());
    }

    [Fact]
    public void ConfirmedMenuOpenForAWhile_StillMutes()
    {
        File.WriteAllText(_file, $$"""{ "0x{{Build:X8}}": { "PlayingListRva": 0, "OptionsPointerRva": {{MenuRva}}, "OptionsPointerConfirmed": true } }""");
        var addresses = Addresses();
        SetMenuCount(1);
        addresses.Read(_memory, ModuleBase, Build);
        _now += TimeSpan.FromMinutes(5);

        Assert.Equal([Option], addresses.Read(_memory, ModuleBase, Build)!.MenuOptions);
    }

    private ConversationAddresses Addresses() => new(_file, sno => sno == Option, now: () => _now);

    private void SetMenuCount(uint count) => BinaryPrimitives.WriteUInt32LittleEndian(_module.AsSpan((int)MenuRva + sizeof(long)), count);

    private JsonElement Saved() => JsonDocument.Parse(File.ReadAllText(_file)).RootElement.GetProperty($"0x{Build:X8}");
}
