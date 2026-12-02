using System.Text;
using D4Memory.SceneRoute;

namespace D4Memory.Tests;

public class GameObjectContainersTests
{
    // research/client-memory.md §6: G points to named pool containers; build 3.3.0.74415 has "ActorCommonData" behind a pointer
    // at G+0xAB0, "RActors" at G+0xB70 and "Scenes" at G+0xC10 (3.2.x: 0xB78 and 0xC18). Pool header: capacity 2^shift at
    // +0x100, shift and mask at +0x2B0.
    private const long G = 0x10000, Acd = 0x20000, AcdCell = 0x21000, Actors = 0x22000, Scenes = 0x23000, Lights = 0x24000;
    private static readonly GameBuildOffsets Known = GameBuildOffsetsTable.Layout;

    [Fact]
    public void Containers_are_found_by_their_names_where_the_build_put_them()
    {
        var memory = Game(actorAt: 0xB78, sceneAt: 0xC18, acdAt: 0xAB0);

        var found = GameObjectContainers.Resolve(memory, G, Known, out string report);

        Assert.Equal(0xB78, found.Actor.ContainerOffset);
        Assert.False(found.Actor.ContainerBehindPointer);
        Assert.Equal(0xC18, found.Scene.ContainerOffset);
        Assert.Equal(0xAB0, found.Acd!.Pool.ContainerOffset);
        Assert.True(found.Acd.Pool.ContainerBehindPointer);
        Assert.Contains("RActors MOVED G+0xB70 -> G+0xB78", report);
        Assert.Contains("pool header as known", report);
        Assert.True(GameObjectContainers.HoldsPools(memory, G));
    }

    [Fact]
    public void A_G_without_the_actor_pool_is_no_game_object()
    {
        var memory = Game(actorAt: null, sceneAt: 0xC10, acdAt: 0xAB0);

        Assert.False(GameObjectContainers.HoldsPools(memory, G));
    }

    [Fact]
    public void A_moved_pool_header_is_found_on_all_containers()
    {
        var memory = Game(actorAt: 0xB70, sceneAt: 0xC10, acdAt: 0xAB0, capacityAt: 0x110, shiftAt: 0x2C0);

        var found = GameObjectContainers.Resolve(memory, G, Known, out string report);

        Assert.Equal(0x2C0, found.Pool.ShiftOffset);
        Assert.Equal(0x2C4, found.Pool.MaskOffset);
        Assert.Equal(0x110, found.Pool.CapacityOffset);
        Assert.Equal(0x118, found.Pool.MaxIndexOffset);
        Assert.Equal(0x130, found.Pool.ChunkTableOffset);
        Assert.Contains("pool header MOVED", report);
    }

    [Fact]
    public void A_pool_of_several_chunks_keeps_the_known_header()
    {
        // A crowded town: the RActor pool grown to two chunks of 1024.
        var memory = Game(actorAt: 0xB70, sceneAt: 0xC10, acdAt: 0xAB0, actorCapacity: 2048);

        var found = GameObjectContainers.Resolve(memory, G, Known, out string report);

        Assert.Equal(Known.Pool, found.Pool);
        Assert.Contains("pool header as known", report);
    }

    [Fact]
    public void Fields_move_with_the_container_they_follow()
    {
        // Something inserted before "Scenes" moves the map object with it; the fields before "ActorCommonData" stay.
        var memory = Game(actorAt: 0xB78, sceneAt: 0xC18, acdAt: 0xAB0);
        var containers = GameObjectContainers.Resolve(memory, G, Known, out _);

        var fields = GameObjectFields.Resolve(memory, 0, containers, _ => false, out _);

        Assert.Equal(GameObjectFields.Known.MapObject + 8, fields.MapObject);
        Assert.Equal(GameObjectFields.Known.PlayerBlock, fields.PlayerBlock);
        Assert.Equal(GameObjectFields.Known.WorldTier, fields.WorldTier);
    }

    private static FakeMemoryReader Game(
        long? actorAt, long sceneAt, long acdAt, long capacityAt = 0x100, long shiftAt = 0x2B0, uint? actorCapacity = null)
    {
        var g = new byte[GameObjectContainers.SearchSpan];
        if (actorAt is { } a) BitConverter.GetBytes(Actors).CopyTo(g, a);
        BitConverter.GetBytes(Scenes).CopyTo(g, sceneAt);
        BitConverter.GetBytes(AcdCell).CopyTo(g, acdAt);
        BitConverter.GetBytes(Lights).CopyTo(g, 0xB60); // another named container, never taken for one of the three
        var memory = new FakeMemoryReader();
        memory.AddRegion(G, g);
        memory.AddRegion(AcdCell, BitConverter.GetBytes(Acd));
        memory.AddRegion(Acd, Container("ActorCommonData", 9, capacityAt, shiftAt));
        var actors = Container("RActors", 10, capacityAt, shiftAt);
        if (actorCapacity is { } c) BitConverter.GetBytes(c).CopyTo(actors, capacityAt);
        memory.AddRegion(Actors, actors);
        memory.AddRegion(Scenes, Container("Scenes", 8, capacityAt, shiftAt));
        memory.AddRegion(Lights, Container("Lights", 8, capacityAt, shiftAt));
        return memory;
    }

    private static byte[] Container(string name, int shift, long capacityAt, long shiftAt)
    {
        var bytes = new byte[0x400];
        Encoding.ASCII.GetBytes(name + "\0").CopyTo(bytes, 0);
        BitConverter.GetBytes(1u << shift).CopyTo(bytes, capacityAt);
        BitConverter.GetBytes((uint)shift).CopyTo(bytes, shiftAt);
        BitConverter.GetBytes((1u << shift) - 1).CopyTo(bytes, shiftAt + 4);
        return bytes;
    }
}

public class GameObjectContainersByContentTests
{
    // Should an update strip the containers' names, the pools are told apart by their slots: actor SNOs at the RActor's +0x5B8
    // or the ACD's +0x50, a unit rotation 80 bytes into the scene slot's CScene record.
    private const long G = 0x10000;
    private const int ActorSno = 176832;
    private static readonly GameBuildOffsets Known = GameBuildOffsetsTable.Layout;

    [Fact]
    public void Unnamed_pools_are_told_apart_by_what_their_slots_hold()
    {
        var memory = new FakeMemoryReader();
        var g = new byte[GameObjectContainers.SearchSpan];
        long next = 0x100000;
        // Eight unrelated pools (their slots hold nothing the checks look for), then the three the app reads.
        for (int i = 0; i < 8; i++) Pool(memory, g, 0x900 + i * 8, ref next, stride: 0x100, fill: (_, _) => { });
        Pool(memory, g, 0xA40, ref next, stride: 0x600, fill: (slot, _) => BitConverter.GetBytes(ActorSno).CopyTo(slot, 0x5B8));
        Pool(memory, g, 0xA48, ref next, stride: 0x100, fill: (slot, _) => BitConverter.GetBytes(ActorSno).CopyTo(slot, 0x50));
        Pool(memory, g, 0xA50, ref next, stride: 0x400, fill: (slot, _) => BitConverter.GetBytes(1f).CopyTo(slot, Known.SceneRecordOffset + 80 + 12));
        memory.AddRegion(G, g);

        Assert.True(GameObjectContainers.HoldsPools(memory, G, unnamed: true));
        Assert.False(GameObjectContainers.HoldsPools(memory, G));
        var (actor, scene, acd) = GameObjectContainers.ByContent(memory, G, Known, sno => sno == ActorSno);

        Assert.Equal(0xA40, actor?.Offset);
        Assert.Equal(0xA48, acd?.Offset);
        Assert.Equal(0xA50, scene?.Offset);
    }

    [Fact]
    public void Without_names_the_game_codes_offsets_come_before_the_slots_content()
    {
        var memory = new FakeMemoryReader();
        var g = new byte[GameObjectContainers.SearchSpan];
        long next = 0x100000;
        Pool(memory, g, 0xA40, ref next, stride: 0x100, fill: (_, _) => { });
        Pool(memory, g, 0xA50, ref next, stride: 0x100, fill: (_, _) => { });
        memory.AddRegion(G, g);
        // The scene function's code reads both G+0xA40 and G+0xA50 once; the RActor one is taken first, so scenes get 0xA50.
        var code = new Dictionary<string, List<(long Offset, int Count)>>
        {
            ["RActors"] = [(0xA40, 3)], ["Scenes"] = [(0xA40, 1), (0xA50, 1)],
        };

        var found = GameObjectContainers.Resolve(memory, G, Known, out string report, codeOffsets: () => code);

        Assert.Equal(0xA40, found.Actor.ContainerOffset);
        Assert.Equal(0xA50, found.Scene.ContainerOffset);
        Assert.Contains("RActors read from the game's code", report);
    }

    // A pool container (header: capacity 1024 at +0x100, max index at +0x108, chunk table at +0x120, shift 10 and mask at +0x2B0)
    // with four occupied slots in chunk 0 of table 0, each holding its own id at +8.
    private static void Pool(FakeMemoryReader memory, byte[] g, int offsetInG, ref long next, int stride, Action<byte[], int> fill)
    {
        long container = next, chunks = next + 0x400, slots = next + 0x500;
        next += 0x500 + 4L * 0x2000 + 0x1000;
        var header = new byte[0x400];
        BitConverter.GetBytes(1024u).CopyTo(header, 0x100);
        BitConverter.GetBytes(3u).CopyTo(header, 0x108);
        BitConverter.GetBytes(chunks).CopyTo(header, 0x120);
        BitConverter.GetBytes(10u).CopyTo(header, 0x2B0);
        BitConverter.GetBytes(0x3FFu).CopyTo(header, 0x2B4);
        memory.AddRegion(container, header);
        memory.AddRegion(chunks, BitConverter.GetBytes(slots));
        var data = new byte[4 * 0x2000]; // PoolContainer reads the first slots at the largest stride it tries
        for (int i = 0; i < 4; i++)
        {
            var slot = new byte[stride];
            BitConverter.GetBytes((uint)i).CopyTo(slot, 8);
            fill(slot, i);
            slot.CopyTo(data, i * stride);
        }
        memory.AddRegion(slots, data);
        BitConverter.GetBytes(container).CopyTo(g, offsetInG);
    }
}
