using System.Buffers.Binary;
using System.Text;
using D4Memory.Pools;
using D4Memory.Safety;

namespace D4MemScan.Commands;

/// <summary>
/// `containers`: lists every pointer in the game object G (and one pointer further) whose target looks like a pool
/// container: its ASCII name at +0, the header words at the known layout offsets, and whether PoolContainer opens it.
/// After a game update this shows where the RActor, scene and ACD containers went (research/client-memory.md §6).
/// </summary>
internal static class ContainersCommand
{
    public static int Run(string[] args)
    {
        var reader = new ArgReader(args);
        int span = reader.Get("--span") is { } s ? Convert.ToInt32(s.Replace("0x", "", StringComparison.OrdinalIgnoreCase), 16) : 0x2000;
        var (store, _, install) = GameData.Open(reader);
        using (store)
        {
            string exePath = Path.Combine(install, GameData.MainModuleFileName);
            using var process = ProcessReader.OpenDiabloIv();
            var (offsets, module) = Offsets.DiscoverAny(process, exePath);
            if (offsets is null) { Console.WriteLine("G not found."); return 1; }
            PoolContainer.TryReadU64(process, module.Base + offsets.GameObjectPointerRva, out ulong g);
            Console.WriteLine($"G = 0x{g:X} (RVA 0x{offsets.GameObjectPointerRva:X})");
            var layout = offsets.Pool;
            for (int off = 0; off < span; off += 8)
            {
                if (!PoolContainer.TryReadU64(process, (long)g + off, out ulong p) || p < 0x10000 || p > 0x7FFF_FFFF_0000) continue;
                Describe($"G+0x{off:X}", p);
                if (PoolContainer.TryReadU64(process, (long)p, out ulong pp) && pp is > 0x10000 and < 0x7FFF_FFFF_0000)
                    Describe($"[G+0x{off:X}]", pp);
            }
            return 0;

            void Describe(string where, ulong p)
            {
                var name = new byte[32];
                if (!process.TryRead((long)p, name, name.Length)) return;
                int len = Array.IndexOf(name, (byte)0);
                bool ascii = len >= 3 && name.Take(len).All(b => b is >= 0x20 and < 0x7F);
                PoolContainer.TryReadU32(process, (long)p + layout.CapacityOffset, out uint cap);
                PoolContainer.TryReadU32(process, (long)p + layout.MaxIndexOffset, out uint max);
                PoolContainer.TryReadU32(process, (long)p + layout.ShiftOffset, out uint shift);
                PoolContainer.TryReadU32(process, (long)p + layout.MaskOffset, out uint mask);
                bool header = shift is > 0 and < 32 && mask == (1u << (int)shift) - 1;
                if (!ascii && !header) return;
                Console.WriteLine($"{where,-14} -> 0x{p:X} name '{(ascii ? Encoding.ASCII.GetString(name, 0, len) : "")}' cap {cap} max {max} shift {shift} mask 0x{mask:X}{(header ? " HEADER" : "")}");
                if (ascii && !header)
                {
                    // Look for the shift/mask pair elsewhere in the first 0x400 bytes.
                    var buf = new byte[0x400];
                    if (process.TryRead((long)p, buf, buf.Length))
                        for (int o = 0; o + 8 <= buf.Length; o += 4)
                        {
                            uint sh = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(o));
                            uint mk = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(o + 4));
                            if (sh is > 2 and < 24 && mk == (1u << (int)sh) - 1) Console.WriteLine($"    shift/mask pair at +0x{o:X}: {sh}/0x{mk:X}");
                        }
                }
            }
        }
    }
}
