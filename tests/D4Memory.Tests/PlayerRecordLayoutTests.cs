using System.Numerics;
using D4Memory.Scan;

namespace D4Memory.Tests;

public class PlayerRecordLayoutTests
{
    private const int World = 69068, Barbarian = 176832, Scene = 85357, Base = 0x1000;
    private static readonly HashSet<int> PlayerActors = [Barbarian, 2081670];
    private static readonly HashSet<int> Scenes = [Scene, 114641];
    private static readonly Vector3 Player = new(-1657.09f, -598.77f, 36.21f);

    [Fact]
    public void The_known_record_gives_the_known_layout()
    {
        var data = Record(position: 0x200, scene: -16, world: -12, actor: -8);

        var (at, layout) = Assert.Single(PlayerRecordLayout.Find(data, Base, World, PlayerActors, Scenes, [Player]));

        Assert.Equal(Base + 0x200, at);
        Assert.Equal(PlayerRecordLayout.Known, layout);
    }

    [Fact]
    public void A_rearranged_record_is_found_at_the_player_actors_position()
    {
        // An update put the world after the position and the scene and actor further away.
        var data = Record(position: 0x200, scene: -28, world: 16, actor: 24);

        var (at, layout) = Assert.Single(PlayerRecordLayout.Find(data, Base, World, PlayerActors, Scenes, [Player]));

        Assert.Equal(Base + 0x200, at);
        Assert.Equal(new PlayerRecordLayout(-28, 16, 24, PlayerRecordLayout.Known.TrailingWord), layout);
        var around = data.AsSpan(0x200 - PlayerRecordLayout.Reach, PlayerRecordLayout.WindowBytes);
        Assert.Equal((Scene, World, Barbarian, Player), layout.Parse(around));
    }

    [Fact]
    public void A_record_at_another_position_than_the_actors_is_not_taken()
    {
        // The stale copy in the game's second image view: same fields, an old position.
        var data = Record(position: 0x200, scene: -16, world: -12, actor: -8, position3: Player + new Vector3(30, 0, 0));

        Assert.Empty(PlayerRecordLayout.Find(data, Base, World, PlayerActors, Scenes, [Player]));
    }

    private static byte[] Record(int position, int scene, int world, int actor, Vector3? position3 = null)
    {
        var data = new byte[0x400];
        var p = position3 ?? Player;
        BitConverter.GetBytes(p.X).CopyTo(data, position);
        BitConverter.GetBytes(p.Y).CopyTo(data, position + 4);
        BitConverter.GetBytes(p.Z).CopyTo(data, position + 8);
        BitConverter.GetBytes(Scene).CopyTo(data, position + scene);
        BitConverter.GetBytes(World).CopyTo(data, position + world);
        BitConverter.GetBytes(Barbarian).CopyTo(data, position + actor);
        return data;
    }
}
