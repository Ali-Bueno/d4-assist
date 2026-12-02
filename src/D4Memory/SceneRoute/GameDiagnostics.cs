using System.Text;
using D4Memory.Actors;
using D4Memory.Pools;
using D4Memory.Scan;
using D4Memory.Ui;

namespace D4Memory.SceneRoute;

/// <summary>
/// What the app can and cannot read in the live game, as text for the log: G's containers (named or with a pool header), each
/// pool the app uses, and every reader that starts at G. Written when a self-check fails after a game update, so a user's log
/// alone shows what moved (research/client-memory.md §6); D4MemScan gcheck prints the same.
/// </summary>
public static class GameDiagnostics
{
    public static IEnumerable<string> Describe(IMemoryReader memory, long moduleBase, GameBuildOffsets offsets)
    {
        var lines = new List<string>();
        void Try(string what, Func<string> read)
        {
            try { lines.Add($"{what}: {read()}"); }
            catch (Exception e) when (e is not OutOfMemoryException) { lines.Add($"{what}: error {e.GetType().Name}: {e.Message}"); }
        }

        long rva = offsets.GameObjectPointerRva;
        if (!PoolContainer.TryReadU64(memory, moduleBase + rva, out ulong g) || g == 0)
        {
            lines.Add($"G unreadable at RVA 0x{rva:X}");
            return lines;
        }
        lines.Add($"G 0x{g:X} at RVA 0x{rva:X}; containers {offsets.Actor.ContainerOffset:X}/{offsets.Scene.ContainerOffset:X}/" +
                  $"{offsets.Acd?.Pool.ContainerOffset:X}, fields {offsets.GameFields}, actor fields {offsets.ActorFields}, " +
                  $"ACD fields {offsets.Acd?.Fields}, scene record +0x{offsets.SceneRecordOffset:X}");
        Try("G containers", () => Containers(memory, (long)g, offsets.Pool));
        foreach (var (name, pool) in new[] { ("RActor", offsets.Actor), ("Scene", offsets.Scene), ("ACD", offsets.Acd?.Pool) })
            if (pool is not null)
                Try($"{name} pool", () => PoolContainer.TryOpen(memory, moduleBase, offsets, pool, out var p)
                    ? $"table {p.ChunkTableIndex}, stride 0x{p.Stride:X}, {p.OccupiedSlots().Count()} slots" : "unreadable");
        var f = offsets.GameFields;
        Try("Local slot", () => ActivatedWaypointsReader.LocalSlot(memory, moduleBase, rva, f) is { } s ? $"0x{s:X}" : "none");
        Try("Currencies", () => CurrencyReader.Read(memory, moduleBase, rva, f) is { } c ? $"{c.Count} entries, gold {c[0]}" : "unreadable");
        Try("World tier", () => WorldTierReader.Read(memory, moduleBase, rva, f)?.ToString() ?? "unreadable");
        Try("Completed quests", () => CompletedQuestsReader.Read(memory, moduleBase, rva, f)?.Count.ToString() ?? "unreadable");
        Try("Map view", () => MapViewReader.Read(memory, moduleBase, rva, f)?.ToString() ?? "unreadable");
        Try("World states", () => WorldStateReader.Read(memory, moduleBase, rva, null, f)?.Count.ToString() ?? "unreadable");
        return lines;
    }

    // Every pointer in G's first bytes (or one further) to a named container or to one with a pool header.
    private static string Containers(IMemoryReader memory, long g, PoolLayout header)
    {
        var sb = new StringBuilder();
        var words = new byte[GameObjectContainers.SearchSpan];
        if (!memory.TryRead(g, words, words.Length)) return "G unreadable";
        var head = new byte[0x2C0];
        for (int off = 0; off + 8 <= words.Length; off += 8)
            foreach (bool behind in new[] { false, true })
            {
                ulong p = BitConverter.ToUInt64(words, off);
                if (p is < 0x10000 or > 0x7FFF_FFFF_0000) continue;
                if (behind && (!PoolContainer.TryReadU64(memory, (long)p, out p) || p is < 0x10000 or > 0x7FFF_FFFF_0000)) continue;
                if (!memory.TryRead((long)p, head, head.Length)) continue;
                int length = Array.IndexOf(head, (byte)0);
                string name = length is >= 3 and < 40 && head.Take(length).All(b => b is >= 0x20 and < 0x7F) ? Encoding.ASCII.GetString(head, 0, length) : "";
                uint shift = BitConverter.ToUInt32(head, (int)header.ShiftOffset), mask = BitConverter.ToUInt32(head, (int)header.MaskOffset);
                bool pool = shift is > 0 and < 31 && mask == (1u << (int)shift) - 1;
                if (name.Length == 0 && !pool) continue;
                sb.Append($"{(behind ? "[" : "")}+0x{off:X}{(behind ? "]" : "")} {(name.Length > 0 ? name : "?")}{(pool ? $"/{shift}" : "")}; ");
            }
        return sb.Length == 0 ? "none" : sb.ToString();
    }
}
