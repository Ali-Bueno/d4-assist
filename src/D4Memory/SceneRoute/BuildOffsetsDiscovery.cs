using System.Buffers.Binary;
using System.Text;
using D4Memory.Pools;
using D4Memory.Safety;
using D4Memory.Scan;
using D4Memory.Ui;

namespace D4Memory.SceneRoute;

/// <summary>
/// Finds the build-specific addresses in the live process by what they hold, so a game update needs no new constants
/// (research/client-memory.md §6). The structure offsets come from <see cref="GameBuildOffsetsTable.Layout"/>; only the
/// addresses are searched:
/// - The game object G: a pointer in the module's data to the object that holds the named pool containers (§4, §6);
///   the containers' offsets in G are then found by their names (GameObjectContainers).
/// - The attribute name table: the descriptor that points to the "Gizmo_Has_Been_Operated" string (§4).
/// The pools' per-session seeds are not needed (PoolContainer validates the chunk table instead). Conversations are not
/// found here yet: <see cref="GameBuildOffsets.Conversation"/> stays null.
/// </summary>
public static class BuildOffsetsDiscovery
{
    private static readonly byte[] AcdContainerName = Encoding.ASCII.GetBytes("ActorCommonData\0");
    // Names the attribute table is anchored on: the first in every build so far, the others in case an update renamed it. Each is
    // an attribute the app reads (AcdFlagReader).
    private static readonly byte[][] KnownAttributeNames = new[]
    {
        "Gizmo_Has_Been_Operated", "Gizmo_Disabled_By_Script", "ManuallyTrackedQuestSNO", "NPC_Has_Interact_Options",
        "Conversation_Icon", "MinimapActive", "Invulnerable", "TeamID",
    }.Select(n => Encoding.ASCII.GetBytes(n + "\0")).ToArray();

    // Heap pointers on x64 Windows user space; anything else in the module's data is not a pointer to G.
    private const ulong MinPointer = 0x10000, MaxPointer = 0x7FFF_FFFF_0000;

    /// <summary>The build's addresses, or null (with the reason in <paramref name="report"/>) when G is not found.</summary>
    /// <param name="search">
    /// False: only the known offset of the ACD container in G is tried (milliseconds). True: when that fails, every data
    /// pointer is tried as G (seconds in the copy holding G, up to a minute in one that doesn't), so a caller with several
    /// copies of the image tries them all without it first.
    /// </param>
    public static GameBuildOffsets? Discover(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> imageRegions, ModuleRange module, out string report, bool search = true,
        Func<int, bool>? isActorSno = null)
    {
        var layout = GameBuildOffsetsTable.Layout;
        var data = ModuleLocator.WritableRegionsAt(imageRegions, module.Base);
        var pointers = DataPointers(memory, data, module);

        long? gWord = FindGameObjectPointer(memory, pointers, module, layout, search, out string misses);
        if (gWord is not { } g || !PoolContainer.TryReadU64(memory, g, out ulong gObject))
        {
            report = $"game object not found ({pointers.Count} data pointers checked; {misses})";
            return null;
        }

        long gRva = g - module.Base;
        var containers = GameObjectContainers.Resolve(memory, (long)gObject, layout, out string containerReport, isActorSno,
            () => CodeOffsets(memory, imageRegions, module, gRva));
        var fields = GameObjectFields.Resolve(memory, (long)gObject, containers, module.Contains, out string fieldReport);
        long? table = containers.Acd is { } acd ? FindAttributeTable(memory, imageRegions, module, acd) : null;
        report = $"game object at RVA 0x{g - module.Base:X}{misses}, {containerReport}, {fieldReport}, attribute names " +
                 (table is { } t ? $"at RVA 0x{t - module.Base:X}" : "not found");
        return containers with
        {
            GameObjectPointerRva = g - module.Base,
            GameFields = fields,
            Acd = table is { } found && containers.Acd is { } a ? a with { AttributeTableRva = found - module.Base } : null,
        };
    }

    // The containers' offsets the game's code reads (CodeSignatures), from every readable copy of the image: the running copy has
    // the messages, a mapped view much of the decrypted code. Only run when a container's name is missing (seconds).
    private static Dictionary<string, List<(long Offset, int Count)>> CodeOffsets(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> imageRegions, ModuleRange module, long gRva)
    {
        var image = CodeSignatures.ReadImage(memory, imageRegions.Where(r => r.AllocationBase == module.Base), module.Base, module.Size);
        var merged = new Dictionary<string, Dictionary<long, int>>();
        // Copies of the image: allocations spanning most of its size (not the DLLs' small images).
        var copies = imageRegions.GroupBy(r => r.AllocationBase)
            .Where(g => g.Max(r => r.Address + r.Size) - g.Key >= module.Size / 2 && g.Max(r => r.Address + r.Size) - g.Key <= module.Size * 2)
            .Select(g => g.Key);
        foreach (var copy in copies)
        {
            var code = CodeSignatures.ReadImage(memory, imageRegions.Where(r => r.AllocationBase == copy), copy, module.Size);
            foreach (var (pool, offsets) in CodeSignatures.ContainerOffsets(code, image, gRva))
                foreach (var (offset, count) in offsets)
                {
                    var counts = merged.TryGetValue(pool, out var c) ? c : merged[pool] = [];
                    counts[offset] = counts.GetValueOrDefault(offset) + count;
                }
        }
        return merged.ToDictionary(p => p.Key, p => p.Value.OrderByDescending(c => c.Value).Select(c => (c.Key, c.Value)).ToList());
    }

    /// <summary>Every heap-looking u64 in the module's writable data, by value, with the lowest address holding it.</summary>
    private static Dictionary<ulong, long> DataPointers(IMemoryReader memory, IReadOnlyList<MemoryRegion> data, ModuleRange module)
    {
        var pointers = new Dictionary<ulong, long>();
        var buffer = new byte[RegionWindows.DefaultWindowBytes];
        foreach (var region in data)
            foreach (var (address, window) in RegionWindows.ReadRegion(memory, region, buffer))
            {
                var span = window.Span;
                for (int i = (int)((8 - address % 8) % 8); i + 8 <= span.Length; i += 8)
                {
                    ulong value = BinaryPrimitives.ReadUInt64LittleEndian(span[i..]);
                    if (value is < MinPointer or > MaxPointer || module.Contains((long)value)) continue;
                    long at = address + i;
                    if (!pointers.TryGetValue(value, out long first) || at < first) pointers[value] = at;
                }
            }
        return pointers;
    }

    // G holds the game's named pool containers (research/client-memory.md §6): the ACD container behind a pointer at
    // G+0xAB0 in every build so far, which is tried first. When an update moved it, every data pointer is tried as G with
    // its named containers searched anywhere in G, the pointers nearest the last known RVA first, so the search usually
    // ends at once. <paramref name="note"/> tells the log when the slow search was needed.
    private static long? FindGameObjectPointer(
        IMemoryReader memory, Dictionary<ulong, long> pointers, ModuleRange module, GameBuildOffsets layout, bool search, out string note)
    {
        note = "";
        if (layout.Acd is not { } acd) { note = " (no ACD layout)"; return null; }
        var name = new byte[AcdContainerName.Length];
        long? best = null, unnamed = null;
        foreach (var (g, at) in pointers)
        {
            if (!PoolContainer.TryReadU64(memory, (long)g + acd.Pool.ContainerOffset, out ulong cell) || cell == 0) continue;
            if (!PoolContainer.TryReadU64(memory, (long)cell, out ulong container) || container == 0) continue;
            if (!memory.TryRead((long)container, name, name.Length) || !name.AsSpan().SequenceEqual(AcdContainerName)) continue;
            if (GameObjectContainers.HoldsPools(memory, (long)g)) { if (best is null || at < best) best = at; }
            // The other containers renamed: G still, read with the known offsets (as before names were used).
            else if (unnamed is null || at < unnamed) unnamed = at;
        }
        if (best is not null) return best;
        if (unnamed is not null) { note = " (RActors or Scenes not found by name)"; return unnamed; }
        if (!search) { note = " (not at the known offset; not searched)"; return null; }

        long hint = module.Base + GameBuildOffsetsTable.GameObjectRvaHint;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int tried = 0;
        // By the containers' names first; then, should an update have stripped them, by how many pool containers G holds.
        foreach (bool withoutNames in new[] { false, true })
            foreach (var (g, at) in pointers.OrderBy(p => Math.Abs(p.Value - hint)))
            {
                tried++;
                if (!GameObjectContainers.HoldsPools(memory, (long)g, withoutNames)) continue;
                note = $" (searched{(withoutNames ? " without names" : "")}: {tried} pointers, {clock.ElapsedMilliseconds} ms)";
                return at;
            }
        note = $" (no pointer leads to the named pools; {tried} tried)";
        return null;
    }

    // The descriptor array: entry i is attribute id i (u32 at +0), with a pointer to its name at AttributeNameOffset.
    private static long? FindAttributeTable(
        IMemoryReader memory, IReadOnlyList<MemoryRegion> imageRegions, ModuleRange module, AcdOffsets acd)
    {
        var buffer = new byte[RegionWindows.DefaultWindowBytes];
        foreach (var region in imageRegions.Where(r => r.AllocationBase == module.Base))
            foreach (var (address, window) in RegionWindows.ReadRegion(memory, region, buffer))
            {
                var span = window.Span;
                foreach (var knownName in KnownAttributeNames)
                for (int from = 0, hit; (hit = span[from..].IndexOf(knownName)) >= 0; from += hit + 1)
                {
                    int at = from + hit;
                    if (at > 0 && span[at - 1] != 0) continue; // a longer name that ends with this one
                    if (FindPointerTo(memory, imageRegions, module, address + at) is not { } nameField) continue;
                    long descriptor = nameField - acd.AttributeNameOffset;
                    if (!PoolContainer.TryReadU32(memory, descriptor, out uint id)) continue;
                    long table = descriptor - (long)id * acd.AttributeStride;
                    if (IsDescriptorTable(memory, table, acd)) return table;
                }
            }
        return null;
    }

    private static long? FindPointerTo(IMemoryReader memory, IReadOnlyList<MemoryRegion> imageRegions, ModuleRange module, long target)
    {
        var buffer = new byte[RegionWindows.DefaultWindowBytes];
        foreach (var region in ModuleLocator.WritableRegionsAt(imageRegions, module.Base))
            foreach (var (address, window) in RegionWindows.ReadRegion(memory, region, buffer))
            {
                var span = window.Span;
                for (int i = (int)((8 - address % 8) % 8); i + 8 <= span.Length; i += 8)
                    if (BinaryPrimitives.ReadInt64LittleEndian(span[i..]) == target) return address + i;
            }
        return null;
    }

    private static bool IsDescriptorTable(IMemoryReader memory, long table, AcdOffsets acd)
    {
        for (uint id = 0; id < 3; id++)
            if (!PoolContainer.TryReadU32(memory, table + id * acd.AttributeStride, out uint stored) || stored != id) return false;
        return true;
    }
}
