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
