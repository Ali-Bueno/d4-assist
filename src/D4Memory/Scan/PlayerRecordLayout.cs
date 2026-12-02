using System.Buffers.Binary;
using System.Numerics;

namespace D4Memory.Scan;

/// <summary>
/// Where the player record's fields sit relative to its position `p` (research/client-memory.md §3). The known layout is the one
/// PlayerRecordMatcher checks; <see cref="Find"/> derives another when an update rearranged the record.
/// </summary>
public sealed record PlayerRecordLayout(int SceneSno, int WorldSno, int ActorSno, int TrailingWord)
{
    /// <summary>Build 3.2.x and 3.3.0: scene p−16, world p−12, actor p−8, player number p+12.</summary>
    public static readonly PlayerRecordLayout Known = new(SceneSno: -16, WorldSno: -12, ActorSno: -8, TrailingWord: 12);

    /// <summary>How far from `p` Find looks for the fields.</summary>
    public const int Reach = 64;

    /// <summary>The buffer Parse reads: [p − Reach, p + WindowBytes − Reach), which covers every field of any layout Find returns.</summary>
    public const int WindowBytes = 2 * Reach + 16;

    /// <summary>The world, scene, actor and position read with this layout from a buffer of <see cref="WindowBytes"/> starting at p − Reach.</summary>
    public (int SceneSno, int WorldSno, int ActorSno, Vector3 Position) Parse(ReadOnlySpan<byte> around) =>
        (I32(around, SceneSno), I32(around, WorldSno), I32(around, ActorSno),
            new Vector3(F(around, Reach), F(around, Reach + 4), F(around, Reach + 8)));

    private static int I32(ReadOnlySpan<byte> around, int offset) => BinaryPrimitives.ReadInt32LittleEndian(around.Slice(Reach + offset, 4));

    /// <summary>
    /// The player record when its fields moved: the position equals one of <paramref name="playerPositions"/> (the player actors'
    /// positions from the RActor pool, which needs no player record), and the current world, a player actor and a known scene
    /// lie within <see cref="Reach"/> bytes of it. Anchored on the world SNO, a rare value, so a module's data is searched fast.
    /// </summary>
    /// <returns>Every match: the position's address and the layout found there.</returns>
    public static List<(long PositionAddress, PlayerRecordLayout Layout)> Find(
        ReadOnlySpan<byte> data, long baseAddress, int worldSno, IReadOnlySet<int> playerActorSnos, IReadOnlySet<int> sceneSnos,
        IReadOnlyList<Vector3> playerPositions, float tolerance = 1f)
    {
        var found = new List<(long, PlayerRecordLayout)>();
        for (int w = (int)((4 - baseAddress % 4) % 4); w + 4 <= data.Length; w += 4)
        {
            if (BinaryPrimitives.ReadInt32LittleEndian(data.Slice(w, 4)) != worldSno) continue;
            // The position: 12 bytes within reach of the world word, at one of the player actors' positions.
            for (int p = Math.Max(0, w - Reach); p + 12 <= data.Length && p <= w + Reach; p += 4)
            {
                if (p <= w && w < p + 12) continue;
                var position = new Vector3(F(data, p), F(data, p + 4), F(data, p + 8));
                if (!playerPositions.Any(a => Vector3.Distance(a, position) <= tolerance) || position == Vector3.Zero) continue;
                int? actor = Nearest(data, p, w, playerActorSnos);
                int? scene = Nearest(data, p, w, sceneSnos);
                if (actor is not { } a || scene is not { } s) continue;
                found.Add((baseAddress + p, new PlayerRecordLayout(s - p, w - p, a - p, Known.TrailingWord)));
            }
        }
        return found;
    }

    // The offset nearest the position (outside it and the world word) holding one of the values, within reach.
    private static int? Nearest(ReadOnlySpan<byte> data, int p, int world, IReadOnlySet<int> values)
    {
        for (int d = 4; d <= Reach; d += 4)
            foreach (int o in new[] { p - d, p + 8 + d })
                if (o >= 0 && o + 4 <= data.Length && o != world && !(o >= p && o < p + 12)
                    && values.Contains(BinaryPrimitives.ReadInt32LittleEndian(data.Slice(o, 4)))) return o;
        return null;
    }

    private static float F(ReadOnlySpan<byte> data, int o) => BinaryPrimitives.ReadSingleLittleEndian(data.Slice(o, 4));
}
