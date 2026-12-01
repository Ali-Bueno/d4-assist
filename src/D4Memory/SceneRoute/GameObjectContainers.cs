using System.Buffers.Binary;
using System.Text;
using D4Memory.Pools;
using D4Memory.Scan;

namespace D4Memory.SceneRoute;

/// <summary>
/// Finds the pool containers inside the game object G by their names (research/client-memory.md §6). Every container
/// starts with its ASCII name ("RActors", "Scenes", "ActorCommonData", "Lights", …), and G holds a pointer to each,
/// directly or behind one more pointer. Build 3.3.0.74415 moved "RActors" and "Scenes" 8 bytes up in G (0xB78 → 0xB70,
/// 0xC18 → 0xC10) while "ActorCommonData" stayed at 0xAB0, so no offset in G is trusted: each is read from its name.
/// The pool header's offsets are checked on the three containers and searched when an update moved them.
/// </summary>
public static class GameObjectContainers
{
    /// <summary>Bytes of G searched for container pointers; build 3.2/3.3 G holds them up to +0xE10.</summary>
    public const int SearchSpan = 0x2000;

    // Read in pieces so a G smaller than the span (or ending at a region edge) still reads up to its end.
    private const int ReadPiece = 0x200;

    // Bytes of a container header searched when the known shift/mask offsets fail.
    private const int HeaderSearchBytes = 0x400;

    private const ulong MinPointer = 0x10000, MaxPointer = 0x7FFF_FFFF_0000;

    public static readonly string ActorPoolName = "RActors", ScenePoolName = "Scenes", AcdPoolName = "ActorCommonData";

    /// <summary>A named container G points to.</summary>
    /// <param name="Offset">The offset in G of the pointer.</param>
    /// <param name="BehindPointer">True when G+Offset points to a pointer to the container.</param>
    public readonly record struct Found(long Offset, bool BehindPointer, long Container);

    /// <summary>True when G points to the RActor, scene and ACD containers (by name) anywhere in its first bytes.</summary>
    public static bool HoldsPools(IMemoryReader memory, long g)
    {
        var words = ReadWords(memory, g);
        if (words.Length == 0) return false;
        // The RActor container is held directly in every build so far: one read per pointer word rules most candidates out.
        if (Find(memory, words, ActorPoolName, behindPointer: false) is null
            && Find(memory, words, ActorPoolName, behindPointer: true) is null) return false;
        return FindAny(memory, words, ScenePoolName) is not null && FindAny(memory, words, AcdPoolName) is not null;
    }

    /// <summary>
    /// The layout with the containers' offsets in G and the pool header offsets as the live game has them. A container not
    /// found keeps its known offset; the report names each one.
    /// </summary>
    public static GameBuildOffsets Resolve(IMemoryReader memory, long g, GameBuildOffsets known, out string report)
    {
        var words = ReadWords(memory, g);
        var lines = new List<string>();
        var actor = Apply(FindAny(memory, words, ActorPoolName), known.Actor, ActorPoolName, lines, out long? actorContainer);
        var scene = Apply(FindAny(memory, words, ScenePoolName), known.Scene, ScenePoolName, lines, out long? sceneContainer);
        AcdOffsets? acd = known.Acd;
        long? acdContainer = null;
        if (acd is not null)
            acd = acd with { Pool = Apply(FindAny(memory, words, AcdPoolName), acd.Pool, AcdPoolName, lines, out acdContainer) };

        var containers = new[] { actorContainer, sceneContainer, acdContainer }.OfType<long>().ToList();
        var pool = CheckHeader(memory, containers, known.Pool, out string header);
        lines.Add(header);
        report = string.Join(", ", lines);
        return known with { Actor = actor, Scene = scene, Acd = acd, Pool = pool };
    }

    private static PoolParameters Apply(Found? found, PoolParameters known, string name, List<string> lines, out long? container)
    {
        container = found?.Container;
        if (found is not { } f)
        {
            lines.Add($"{name} not found, kept at G+0x{known.ContainerOffset:X}");
            return known;
        }
        bool same = f.Offset == known.ContainerOffset && f.BehindPointer == known.ContainerBehindPointer;
        string where = $"G+0x{f.Offset:X}{(f.BehindPointer ? " (behind a pointer)" : "")}";
        lines.Add(same ? $"{name} at {where} as known" : $"{name} MOVED G+0x{known.ContainerOffset:X} -> {where}");
        return known with { ContainerOffset = f.Offset, ContainerBehindPointer = f.BehindPointer };
    }

    /// <summary>
    /// The pool header offsets: the known ones when every container holds a chunk shift with its mask (mask = 2^shift − 1)
    /// there and its capacity (a whole number of 2^shift chunks; one chunk in every pool seen); else the offsets where all of
    /// them do, with the max index and the chunk table at their known distance from the capacity.
    /// </summary>
    public static PoolLayout CheckHeader(IMemoryReader memory, IReadOnlyList<long> containers, PoolLayout known, out string report)
    {
        var headers = new List<byte[]>();
        foreach (long c in containers)
        {
            var bytes = new byte[HeaderSearchBytes];
            if (memory.TryRead(c, bytes, bytes.Length)) headers.Add(bytes);
        }
        if (headers.Count == 0) { report = "pool header not checked"; return known; }

        bool Fits(long shiftAt, long capacityAt) => headers.All(h => HeaderFits(h, shiftAt, capacityAt));
        if (Fits(known.ShiftOffset, known.CapacityOffset)) { report = "pool header as known"; return known; }

        for (long shiftAt = 0; shiftAt + 8 <= HeaderSearchBytes; shiftAt += 4)
        {
            if (!headers.All(h => ShiftMaskAt(h, shiftAt) is not null)) continue;
            for (long capacityAt = 0; capacityAt + 4 <= HeaderSearchBytes; capacityAt += 4)
            {
                if (capacityAt == shiftAt || !Fits(shiftAt, capacityAt)) continue;
                var moved = known with
                {
                    ShiftOffset = shiftAt, MaskOffset = shiftAt + 4, CapacityOffset = capacityAt,
                    MaxIndexOffset = capacityAt + (known.MaxIndexOffset - known.CapacityOffset),
                    ChunkTableOffset = capacityAt + (known.ChunkTableOffset - known.CapacityOffset),
                };
                report = $"pool header MOVED: shift 0x{known.ShiftOffset:X} -> 0x{shiftAt:X}, capacity 0x{known.CapacityOffset:X} -> 0x{capacityAt:X}";
                return moved;
            }
        }
        report = "pool header not recognized, kept as known";
        return known;
    }

    private static bool HeaderFits(byte[] header, long shiftAt, long capacityAt)
    {
        if (ShiftMaskAt(header, shiftAt) is not { } shift || capacityAt < 0 || capacityAt + 4 > header.Length) return false;
        uint capacity = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan((int)capacityAt));
        return capacity >= 1u << shift && capacity % (1u << shift) == 0 && capacity <= MaxCapacity;
    }

    // Far above any pool seen (8192 decals): a word this large is no capacity.
    private const uint MaxCapacity = 1 << 24;

    // A chunk shift (1..30) followed by its in-chunk index mask.
    private static int? ShiftMaskAt(byte[] header, long at)
    {
        if (at < 0 || at + 8 > header.Length) return null;
        uint shift = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan((int)at));
        uint mask = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan((int)at + 4));
        return shift is >= 1 and <= 30 && mask == (1u << (int)shift) - 1 ? (int)shift : null;
    }

    private static Found? FindAny(IMemoryReader memory, ulong[] words, string name) =>
        Find(memory, words, name, behindPointer: false) ?? Find(memory, words, name, behindPointer: true);

    // The lowest offset in G whose pointer (or the pointer it points to) leads to a container with this exact name.
    private static Found? Find(IMemoryReader memory, ulong[] words, string name, bool behindPointer)
    {
        var expected = Encoding.ASCII.GetBytes(name + "\0");
        var bytes = new byte[expected.Length];
        for (int i = 0; i < words.Length; i++)
        {
            ulong p = words[i];
            if (p is < MinPointer or > MaxPointer) continue;
            if (behindPointer && (!PoolContainer.TryReadU64(memory, (long)p, out p) || p is < MinPointer or > MaxPointer)) continue;
            if (memory.TryRead((long)p, bytes, bytes.Length) && bytes.AsSpan().SequenceEqual(expected))
                return new Found(i * 8L, behindPointer, (long)p);
        }
        return null;
    }

    private static ulong[] ReadWords(IMemoryReader memory, long g)
    {
        var piece = new byte[ReadPiece];
        var words = new List<ulong>(SearchSpan / 8);
        for (int at = 0; at < SearchSpan; at += ReadPiece)
        {
            if (!memory.TryRead(g + at, piece, piece.Length)) break;
            for (int i = 0; i < ReadPiece; i += 8) words.Add(BinaryPrimitives.ReadUInt64LittleEndian(piece.AsSpan(i)));
        }
        return [.. words];
    }
}
