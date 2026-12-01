using D4Memory.Actors;
using D4Memory.Pools;
using D4Memory.Scan;
using D4Memory.Ui;

namespace D4Memory.SceneRoute;

/// <summary>
/// Offsets of the plain fields the readers take from the game object G (research/client-memory.md §6). They are not
/// trusted from one build to the next: each sits at a fixed distance from a named pool container (GameObjectContainers),
/// so a field moves with its neighbours when an update inserts or removes something before them (3.3.0.74415 moved the
/// map object 0xC78 → 0xC70 along with "Scenes", while the fields before "ActorCommonData" stayed). A field whose shape
/// can be checked is then checked, and searched near that place when the check fails.
/// </summary>
/// <param name="WorldTier">u32 eWorldTier (WorldTierReader).</param>
/// <param name="WorldStates">Pointer to the world-state node pool (WorldStateReader).</param>
/// <param name="PlayerBlock">Pointer to the player block: waypoints, completed quests, currencies (ActivatedWaypointsReader).</param>
/// <param name="MapObject">Pointer to the map object: map view and the world-tier menu (MapViewReader, WorldTierMenuReader).</param>
public sealed record GameObjectFields(long WorldTier, long WorldStates, long PlayerBlock, long MapObject)
{
    /// <summary>Build 3.3.0.74415 (live 2026-12-01).</summary>
    public static readonly GameObjectFields Known = new(WorldTier: 0x990, WorldStates: 0xA58, PlayerBlock: 0xA80, MapObject: 0xC70);

    // The container each field keeps its distance to, and that container's offset in the build Known is from.
    private const long AcdAnchor = 0xAB0, SceneAnchor = 0xC10;

    // How far from its expected place a field that fails its check is searched (nearest first), in bytes.
    private const int SearchRadius = 0x100;

    /// <summary>
    /// The fields for a G whose containers sit at <paramref name="containers"/>' offsets. <paramref name="g"/> is G's address,
    /// used to check the fields with a shape; 0 skips the checks. <paramref name="isModulePointer"/> tells a pointer into the
    /// game's image (a vtable) from anything else.
    /// </summary>
    public static GameObjectFields Resolve(
        IMemoryReader memory, long g, GameBuildOffsets containers, Func<long, bool> isModulePointer, out string report)
    {
        long acdShift = (containers.Acd?.Pool.ContainerOffset ?? AcdAnchor) - AcdAnchor;
        long sceneShift = containers.Scene.ContainerOffset - SceneAnchor;
        var lines = new List<string>();

        long tier = Known.WorldTier + acdShift;
        if (acdShift != 0) lines.Add($"world tier MOVED 0x{Known.WorldTier:X} -> 0x{tier:X} (with ActorCommonData)");
        long states = Check(memory, g, "world states", Known.WorldStates, acdShift, p => WorldStateReader.IsStatePool(memory, p), lines);
        long block = Check(memory, g, "player block", Known.PlayerBlock, acdShift, p => ActivatedWaypointsReader.IsPlayerBlock(memory, p), lines);
        // The map object is a C++ object (a vtable in the image first) with a zoom and center, but those only mean something
        // once the map was opened: a failed check is no evidence, and a search could land on the neighbour that 3.2's 0xC78
        // pointed to (the statue menu read as always open, issue #9). It follows its container only, checked for the log.
        long map = Check(memory, g, "map object", Known.MapObject, sceneShift,
            p => PoolContainer.TryReadU64(memory, p, out ulong vtable) && isModulePointer((long)vtable) && MapViewReader.IsMapObject(memory, p),
            lines, search: false);

        report = lines.Count == 0 ? "G fields as known" : string.Join(", ", lines);
        return new GameObjectFields(tier, states, block, map);
    }

    // The known offset moved with its container when the pointer there passes the check (or nothing can be checked), else the
    // nearest offset that passes.
    private static long Check(
        IMemoryReader memory, long g, string name, long known, long shift, Func<long, bool> holds, List<string> lines, bool search = true)
    {
        bool Passes(long offset) => offset >= 0 && PoolContainer.TryReadU64(memory, g + offset, out ulong p) && p != 0 && holds((long)p);
        long expected = known + shift;
        if (g == 0 || Passes(expected))
        {
            if (shift != 0) lines.Add($"{name} MOVED 0x{known:X} -> 0x{expected:X} (with its neighbours)");
            return expected;
        }
        if (!search)
        {
            lines.Add($"{name} unchecked at G+0x{expected:X}");
            return expected;
        }
        for (long d = 8; d <= SearchRadius; d += 8)
            foreach (long offset in new[] { expected - d, expected + d })
                if (Passes(offset))
                {
                    lines.Add($"{name} MOVED 0x{known:X} -> 0x{offset:X} (searched)");
                    return offset;
                }
        lines.Add($"{name} not recognized near G+0x{expected:X}, kept there");
        return expected;
    }
}
