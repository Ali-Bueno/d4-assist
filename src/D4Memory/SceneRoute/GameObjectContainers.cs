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

    /// <summary>True when G points to the RActor, scene and ACD containers (by name) anywhere in its first bytes; or, should an update
    /// strip the names, to at least <see cref="MinUnnamedPools"/> containers with a pool header (G holds about 25).</summary>
    public static bool HoldsPools(IMemoryReader memory, long g, bool unnamed = false, PoolLayout? header = null)
    {
        var words = ReadWords(memory, g);
        if (words.Length == 0) return false;
        // The RActor container is held directly in every build so far: one read per pointer word rules most candidates out.
        bool named = (Find(memory, words, ActorPoolName, behindPointer: false) ?? Find(memory, words, ActorPoolName, behindPointer: true)) is not null
            && FindAny(memory, words, ScenePoolName) is not null && FindAny(memory, words, AcdPoolName) is not null;
        return named || unnamed && PoolHeaders(memory, words, header ?? GameBuildOffsetsTable.Layout.Pool).Count >= MinUnnamedPools;
    }

    /// <summary>Pool containers G must hold to count as G without names.</summary>
    public const int MinUnnamedPools = 10;

    // Every pointer in G (or one pointer further) to a container whose header holds a chunk shift with its mask and capacity.
    private static List<Found> PoolHeaders(IMemoryReader memory, ulong[] words, PoolLayout header)
    {
        var found = new List<Found>();
        var bytes = new byte[HeaderSearchBytes];
        for (int i = 0; i < words.Length; i++)
            foreach (bool behind in new[] { false, true })
            {
                ulong p = words[i];
                if (p is < MinPointer or > MaxPointer) continue;
                if (behind && (!PoolContainer.TryReadU64(memory, (long)p, out p) || p is < MinPointer or > MaxPointer)) continue;
                if (!memory.TryRead((long)p, bytes, bytes.Length) || !HeaderFits(bytes, header.ShiftOffset, header.CapacityOffset)) continue;
                found.Add(new Found(i * 8L, behind, (long)p));
            }
        return found;
    }

    /// <summary>
    /// Should an update strip the containers' names: which header-shaped container is which pool, by what its slots hold. The
    /// RActor and ACD slots hold actor SNOs at their known offsets (≥ 80 % of the first slots), the scene slots a unit rotation
    /// in their CScene record. Null for a pool no container shows.
    /// </summary>
    public static (Found? Actor, Found? Scene, Found? Acd) ByContent(
        IMemoryReader memory, long g, GameBuildOffsets known, Func<int, bool> isActorSno)
    {
        var words = ReadWords(memory, g);
        Found? actor = null, scene = null, acd = null;
        double bestActor = 0, bestScene = 0, bestAcd = 0;
        foreach (var candidate in PoolHeaders(memory, words, known.Pool))
        {
            var slots = FirstSlots(memory, candidate.Container, known.Pool);
            if (slots.Count < MinSlotsToJudge) continue;
            double Share(Func<byte[], bool> holds) => slots.Count(holds) / (double)slots.Count;
            double a = Share(b => Fits(b, known.ActorFields.ActorSno, 4) && isActorSno(BitConverter.ToInt32(b, known.ActorFields.ActorSno)));
            double c = Share(b => Fits(b, AcdFields.Known.ActorSno, 4) && isActorSno(BitConverter.ToInt32(b, AcdFields.Known.ActorSno)));
            double r = Share(b => IsUnitRotation(b, known.SceneRecordOffset + SceneRotationInRecord));
            if (a >= ContentAgreement && a > bestActor) (actor, bestActor) = (candidate, a);
            if (c >= ContentAgreement && c > bestAcd && !(a > c)) (acd, bestAcd) = (candidate, c);
            if (r >= ContentAgreement && r > bestScene) (scene, bestScene) = (candidate, r);
        }
        return (actor, scene, acd);
    }

    private const double ContentAgreement = 0.8;
    private const int MinSlotsToJudge = 2, SlotsToJudge = 32, SlotBytes = 0x800;
    private const int SceneRotationInRecord = 80; // CSceneRecordMatcher: the quaternion 80 bytes into the record

    private static List<byte[]> FirstSlots(IMemoryReader memory, long container, PoolLayout header)
    {
        var slots = new List<byte[]>();
        // The stride is not known for an unnamed pool: PoolContainer finds it by the slots' ids.
        if (!PoolContainer.TryOpenAt(memory, container, header, strideBase: 0x100, out var pool)) return slots;
        foreach (var (address, _) in pool.OccupiedSlots())
        {
            var bytes = new byte[(int)Math.Min(pool.Stride, SlotBytes)];
            if (memory.TryRead(address, bytes, bytes.Length)) slots.Add(bytes);
            if (slots.Count >= SlotsToJudge) break;
        }
        return slots;
    }

    private static bool Fits(byte[] b, int offset, int width) => offset >= 0 && offset + width <= b.Length;

    private static bool IsUnitRotation(byte[] b, int at)
    {
        if (!Fits(b, at, 16)) return false;
        float x = BitConverter.ToSingle(b, at), y = BitConverter.ToSingle(b, at + 4), z = BitConverter.ToSingle(b, at + 8), w = BitConverter.ToSingle(b, at + 12);
        float length = MathF.Sqrt(x * x + y * y + z * z + w * w);
        return float.IsFinite(length) && MathF.Abs(length - 1) < 0.01f;
    }

    /// <summary>
    /// The layout with the containers' offsets in G and the pool header offsets as the live game has them. A container not
    /// found keeps its known offset; the report names each one.
    /// </summary>
    public static GameBuildOffsets Resolve(
        IMemoryReader memory, long g, GameBuildOffsets known, out string report, Func<int, bool>? isActorSno = null,
        Func<IReadOnlyDictionary<string, List<(long Offset, int Count)>>>? codeOffsets = null)
    {
        var words = ReadWords(memory, g);
        var lines = new List<string>();
        Found? actorFound = FindAny(memory, words, ActorPoolName), sceneFound = FindAny(memory, words, ScenePoolName);
        Found? acdFound = FindAny(memory, words, AcdPoolName);
        // A name an update removed: the offset the game's own code reads (CodeSignatures), when a pool container sits there.
        if ((actorFound is null || sceneFound is null) && codeOffsets?.Invoke() is { } code)
        {
            var headers = PoolHeaders(memory, words, known.Pool);
            var taken = new HashSet<long>(new[] { actorFound, sceneFound, acdFound }.OfType<Found>().Select(f => f.Offset));
            Found? FromCode(string pool)
            {
                if (!code.TryGetValue(pool, out var offsets)) return null;
                foreach (var (offset, _) in offsets)
                    if (!taken.Contains(offset) && headers.FirstOrDefault(h => h.Offset == offset) is { Container: > 0 } header)
                    {
                        taken.Add(offset);
                        lines.Add($"{pool} read from the game's code");
                        return header;
                    }
                return null;
            }
            actorFound ??= FromCode(ActorPoolName);
            sceneFound ??= FromCode(ScenePoolName);
        }
        // A name an update removed: the pool is told by its slots (ByContent).
        if ((actorFound is null || sceneFound is null || acdFound is null) && isActorSno is not null)
        {
            var (a, s, c) = ByContent(memory, g, known, isActorSno);
            if (actorFound is null && a is not null) { actorFound = a; lines.Add("RActors told by content"); }
            if (sceneFound is null && s is not null) { sceneFound = s; lines.Add("Scenes told by content"); }
            if (acdFound is null && c is not null) { acdFound = c; lines.Add("ActorCommonData told by content"); }
        }
        var actor = Apply(actorFound, known.Actor, ActorPoolName, lines, out long? actorContainer);
        var scene = Apply(sceneFound, known.Scene, ScenePoolName, lines, out long? sceneContainer);
        AcdOffsets? acd = known.Acd;
        long? acdContainer = null;
        if (acd is not null)
            acd = acd with { Pool = Apply(acdFound, acd.Pool, AcdPoolName, lines, out acdContainer) };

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
