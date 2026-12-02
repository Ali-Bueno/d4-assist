using System.Buffers.Binary;
using System.Text;
using D4Memory.Scan;

namespace D4Memory.SceneRoute;

/// <summary>
/// A third way to the containers' offsets in G, from the game's own code (research/client-memory.md §6): the executable is
/// encrypted on disk, but the game maps a second, readable view of its image in which much of the code is already decrypted
/// (§1, "static route"). A function that reports a missing pool entry names it ("RActor with ID %d was not found!"); near the
/// instruction that loads that message (lea reg, [rip+msg]) the function loads G (mov reg, [rip+G]) and then the container
/// (mov reg, [reg+disp32]). The disp32 is the container's offset in G. Read only from readable memory, like everything else.
/// </summary>
public static class CodeSignatures
{
    /// <summary>Messages of functions that reach a pool through G, by the pool they name.</summary>
    public static readonly (string Pool, string Message)[] PoolMessages =
    [
        ("RActors", "RActor with ID %d was not found!"),
        ("Scenes", "<CScene: NOT FOUND>"),
        ("Scenes", "INVALID SCENE"),
        ("Scenes", "Invalid Scene Info, unable to raycast ground height."),
        ("ActorCommonData", "Missing Player ACD"),
    ];

    // How far around the message's lea the G load is looked for, and how far after the G load the container load.
    private const int Before = 0x400, After = 0x100, ContainerAfterG = 0x40;

    /// <summary>
    /// For each message found, the offsets in G its functions read right after loading G (most frequent first).
    /// <paramref name="code"/> is the readable view of the image (its bytes from the image base on, RVA = index); messages are
    /// searched in <paramref name="image"/> (the running copy's bytes, same RVAs).
    /// </summary>
    public static Dictionary<string, List<(long Offset, int Count)>> ContainerOffsets(
        ReadOnlySpan<byte> code, ReadOnlySpan<byte> image, long gameObjectPointerRva)
    {
        var result = new Dictionary<string, List<(long, int)>>();
        foreach (var poolMessages in PoolMessages.GroupBy(m => m.Pool))
        {
            string pool = poolMessages.Key;
            var counts = new Dictionary<long, int>();
            foreach (var (_, message) in poolMessages)
            {
            var bytes = Encoding.ASCII.GetBytes(message + "\0");
            for (int from = 0, hit; (hit = image[from..].IndexOf(bytes)) >= 0; from += hit + 1)
            {
                long messageRva = from + hit;
                foreach (int lea in RipRelative(code, 0x8D, messageRva))
                    foreach (long offset in GLoads(code, Math.Max(0, lea - Before), Math.Min(code.Length, lea + After), gameObjectPointerRva))
                        counts[offset] = counts.GetValueOrDefault(offset) + 1;
            }
            }
            result[pool] = counts.OrderByDescending(c => c.Value).Select(c => (c.Key, c.Value)).ToList();
        }
        return result;
    }

    // Every instruction REX.W <opcode> modrm(rip-relative) rel32 whose target is targetRva; returns the instruction's index.
    private static List<int> RipRelative(ReadOnlySpan<byte> code, byte opcode, long targetRva)
    {
        var found = new List<int>();
        for (int i = 0; i + 7 <= code.Length; i++)
        {
            if ((code[i] & 0xF0) != 0x40 || (code[i] & 0x08) == 0 || code[i + 1] != opcode || (code[i + 2] & 0xC7) != 0x05) continue;
            long target = i + 7 + BinaryPrimitives.ReadInt32LittleEndian(code.Slice(i + 3, 4));
            if (target == targetRva) found.Add(i);
        }
        return found;
    }

    // In [from, to): each mov r64, [rip+G] followed within ContainerAfterG bytes by mov r64, [r64+disp32] (or lea): the disp32s.
    private static IEnumerable<long> GLoads(ReadOnlySpan<byte> code, int from, int to, long gRva)
    {
        var offsets = new List<long>();
        for (int i = from; i + 7 <= to; i++)
        {
            if ((code[i] & 0xF8) != 0x48 || code[i + 1] != 0x8B || (code[i + 2] & 0xC7) != 0x05) continue;
            if (i + 7 + BinaryPrimitives.ReadInt32LittleEndian(code.Slice(i + 3, 4)) != gRva) continue;
            int gReg = ((code[i + 2] >> 3) & 7) | ((code[i] & 0x04) << 1);
            for (int j = i + 7; j + 7 <= Math.Min(to, i + 7 + ContainerAfterG); j++)
            {
                if ((code[j] & 0xF0) != 0x40 || (code[j] & 0x08) == 0 || code[j + 1] is not (0x8B or 0x8D)) continue;
                byte modrm = code[j + 2];
                if (modrm >> 6 != 2 || (modrm & 7) == 4) continue; // [reg+disp32], no SIB
                int baseReg = (modrm & 7) | ((code[j] & 0x01) << 3);
                if (baseReg != gReg) continue;
                long disp = BinaryPrimitives.ReadInt32LittleEndian(code.Slice(j + 3, 4));
                if (disp is > 0 and < GameObjectContainers.SearchSpan) offsets.Add(disp);
                break;
            }
        }
        return offsets;
    }

    /// <summary>The image's bytes from <paramref name="imageBase"/> on, copied only from <paramref name="safeRegions"/> (the
    /// committed read-only/read-write pages the process reader allows; executable pages are never read), the rest left zero.</summary>
    public static byte[] ReadImage(IMemoryReader memory, IEnumerable<MemoryRegion> safeRegions, long imageBase, long size)
    {
        var bytes = new byte[size];
        foreach (var region in safeRegions)
        {
            long start = Math.Max(region.Address, imageBase), end = Math.Min(region.Address + region.Size, imageBase + size);
            for (long at = start; at < end; at += 0x10000)
            {
                int count = (int)Math.Min(0x10000, end - at);
                var chunk = new byte[count];
                if (memory.TryRead(at, chunk, count)) chunk.CopyTo(bytes, at - imageBase);
            }
        }
        return bytes;
    }
}
