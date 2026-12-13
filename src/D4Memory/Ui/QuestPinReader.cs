using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using D4Memory.Safety;
using D4Memory.Scan;

namespace D4Memory.Ui;

/// <summary>A quest of the journal and where the map pins it, in the open world's coordinates.</summary>
public sealed record QuestPin(int QuestSno, float X, float Y);

/// <summary>
/// Where the map pins the journal's quests (research/quest-journal-notes.md; live 2026-12-13, build 3.3.0.74415: all 10 quests
/// of a journal, map open or closed). Two kinds of record in the heap, no pointer path known to either, so the heap is scanned:
/// the map table's 808-byte record (research/map-points.md §4b: x, y at +0x04, the quest SNO at +0x80 and +0x9C, FLT_MAX at
/// +0x90), which held the campaign quests, and a 0x90-byte record (x, y at +0x04, 0x00080001 at +0x10, the quest SNO at +0x30,
/// 0x2B65D19D at +0x44), which held the side quests and the class quest. A record says no world: the positions are the open
/// world's. A freed record may still be read, so the caller drops the quests that are done.
/// </summary>
public sealed class QuestPinReader(IMemoryReader memory)
{
    private const int TableSnoWord = 0x80 / 4, TableMarkWords = 4, TableSecondSnoWords = 7, TablePositionWord = 1;
    private const int SideSnoWord = 0x30 / 4, SideFlagsWord = 0x10 / 4, SideTagWords = 5, SidePositionWord = 1;
    private const uint Mark = 0x7F7FFFFF, SideFlags = 0x00080001, SideTag = 0x2B65D19D;
    private const uint HeapProtection = NativeMethods.PageReadWrite, HeapType = NativeMethods.MemPrivate;
    private const float MaxCoordinate = 20000;

    /// <summary>The pins of <paramref name="quests"/>, a quest once per place. Slow: the whole heap is looked through, so off the
    /// poll threads and on a key press only.</summary>
    public IReadOnlyList<QuestPin> Read(IReadOnlySet<int> quests)
    {
        if (quests.Count == 0) return [];
        var hits = Scan(memory.Regions().Where(r => r.Type == HeapType && r.Protection == HeapProtection), quests);
        return [.. hits.Keys.OrderBy(p => p.QuestSno).ThenBy(p => p.X).ThenBy(p => p.Y)];
    }

    private ConcurrentDictionary<QuestPin, MemoryRegion> Scan(IEnumerable<MemoryRegion> regions, IReadOnlySet<int> quests)
    {
        var hits = new ConcurrentDictionary<QuestPin, MemoryRegion>();
        uint from = quests.Min(q => (uint)q), span = quests.Max(q => (uint)q) - from;
        BackgroundScan.ForEach(regions, (region, _, buffer) =>
        {
            foreach (var (address, data) in RegionWindows.ReadResident(memory, region, buffer))
            {
                int first = (int)((sizeof(int) - address % sizeof(int)) % sizeof(int));
                if (first >= data.Length) continue;
                var words = MemoryMarshal.Cast<byte, int>(data.Span[first..]);
                for (int i = SideSnoWord; i + TableSecondSnoWords < words.Length; i++)
                {
                    if ((uint)words[i] - from > span || !quests.Contains(words[i])) continue;
                    int start;
                    if ((uint)words[i + SideTagWords] == SideTag && (uint)words[i - SideSnoWord + SideFlagsWord] == SideFlags)
                        start = i - SideSnoWord + SidePositionWord;
                    else if (i >= TableSnoWord && (uint)words[i + TableMarkWords] == Mark && words[i + TableSecondSnoWords] == words[i])
                        start = i - TableSnoWord + TablePositionWord;
                    else continue;
                    float x = BitConverter.Int32BitsToSingle(words[start]), y = BitConverter.Int32BitsToSingle(words[start + 1]);
                    if (!float.IsFinite(x) || !float.IsFinite(y) || MathF.Abs(x) > MaxCoordinate || MathF.Abs(y) > MaxCoordinate) continue;
                    if (x == 0 && y == 0) continue; // a quest with no place on the map
                    hits.TryAdd(new QuestPin(words[i], x, y), region);
                }
            }
        });
        return hits;
    }
}
