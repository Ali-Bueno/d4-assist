using System.Diagnostics;
using D4Memory.Safety;
using D4Memory.Ui;

namespace D4MemScan.Commands;

/// <summary>
/// `pins [--watch S]`: where the live game's map pins the journal's quests (QuestPinReader), each with its English title and
/// how long the read took; with --watch, read again for S seconds, printing the pins that came or went.
/// </summary>
internal static class PinsCommand
{
    public static int Run(string[] args)
    {
        var reader = new ArgReader(args);
        int seconds = int.Parse(reader.Get("--watch") ?? "0");
        var (store, schema, _) = GameData.Open(reader);
        var titles = new Dictionary<int, string>();
        using (store)
            foreach (var (id, name) in store.AllEntries(schema.SnoGroup("QuestDefinition")))
                if (!name.StartsWith("Bounty", StringComparison.OrdinalIgnoreCase) && store.Text("enUS", "Quest_" + name, "Name") is { Length: > 0 } title)
                    titles[id] = title;
        using var process = ProcessReader.OpenDiabloIv();
        var pins = new QuestPinReader(process);
        var quests = titles.Keys.ToHashSet();
        var clock = Stopwatch.StartNew();
        var last = new HashSet<QuestPin>();
        do
        {
            var pass = Stopwatch.StartNew();
            var now = pins.Read(quests).ToHashSet();
            foreach (var pin in now.Except(last).OrderBy(p => p.QuestSno))
                Console.WriteLine($"{DateTime.Now:HH:mm:ss} + {pin.QuestSno,8} ({pin.X:F1},{pin.Y:F1}) {titles[pin.QuestSno]}");
            foreach (var pin in last.Except(now).OrderBy(p => p.QuestSno))
                Console.WriteLine($"{DateTime.Now:HH:mm:ss} - {pin.QuestSno,8} ({pin.X:F1},{pin.Y:F1}) {titles[pin.QuestSno]}");
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} pass: {now.Count} pin(s) in {pass.ElapsedMilliseconds} ms.");
            last = now;
        } while (clock.Elapsed.TotalSeconds < seconds);
        return 0;
    }
}
