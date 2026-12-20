using D4MemScan.Commands;

namespace D4MemScan;

/// <summary>Read-only diagnostic memory scanner for locating a revealed dungeon layout and the player's pose.</summary>
/// <remarks>Never opens the game process for anything but bounded, read-only memory queries — see
/// D4Memory.Safety.ProcessReader for the exact safety policy. This tool is build/test only; it is not run
/// against the game as part of building it.</remarks>
internal static class Program
{
    private const string Usage =
        "usage: D4MemScan world [--install <dir>] --defs <definitions.json>\n" +
        "       D4MemScan scenes --defs <definitions.json> [--install <dir>] [--tiles-only] [--focus <name-regex>] [--replay <capture.focus.json>] [--dump-module <file.focus.json>] [--out <file.json>]\n" +
        "       D4MemScan scene-route --defs <definitions.json> [--install <dir>] [--compare]\n" +
        "       D4MemScan player --defs <definitions.json> [--install <dir>] [--samples N] [--interval-ms M] [--dump-module <file.focus.json>] [--replay-module <file.focus.json>]\n" +
        "       D4MemScan actors --defs <definitions.json> [--install <dir>] [--range <units>] [--watch <seconds>] [--match <name-regex>] [--interval-ms <ms>]\n" +
        "       D4MemScan effects --defs <definitions.json> [--install <dir>] [--range <units>] [--watch <seconds>] [--interval-ms <ms>] [--match <name-regex>] [--out <file.csv>]\n" +
        "       D4MemScan acd --defs <definitions.json> [--install <dir>] [--range <units>] [--match <name-regex>] [--watch <seconds>] [--interval-ms <ms>] [--names <attribute-regex>] [--slot-words <hex,hex>]\n" +
        "       D4MemScan pose-snapshot --scenes <report.json> --defs <definitions.json> [--install <dir>] [--out <file.json>]\n" +
        "       D4MemScan pose-filter --in <file.json> --mode changed|unchanged [--out <file.json>]\n" +
        "       D4MemScan pose-context --in <file.json> [--out <file.focus.json>]\n" +
        "       D4MemScan peek --address <hex>[,<hex>...] [--seconds N] [--interval-ms M]\n" +
        "       D4MemScan screens [--install <dir>] [--watch <seconds>] [--interval-ms M]\n" +
        "       D4MemScan layout --defs <definitions.json> [--install <dir>] [--shift <hex>]\n" +
        "       D4MemScan waypoints --defs <definitions.json> [--install <dir>] [--locale deDE] [--scan] [--min N] [--watch <seconds>]\n" +
        "       D4MemScan markers --defs <definitions.json> [--install <dir>] [--locale deDE] [--match <regex>] [--watch <seconds>]\n" +
        "       D4MemScan sno-scan --snos <file: one 'id name' per line> [--show N]\n" +
        "       D4MemScan words --address <hex>[,<hex>...] [--install <dir>] [--before B] [--after A]";

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0) throw new ArgumentException("Missing command.");
            var rest = args[1..];
            int code = args[0] switch
            {
                "world" => WorldCommand.Run(rest),
                "scenes" => ScenesCommand.Run(rest),
                "scene-route" => SceneRouteCommand.Run(rest),
                "player" => PlayerCommand.Run(rest),
                "actors" => ActorsCommand.Run(rest),
                "effects" => EffectsCommand.Run(rest),
                "acd" => AcdCommand.Run(rest),
                "layout" => LayoutCommand.Run(rest),
                "containers" => ContainersCommand.Run(rest),
                "gcheck" => GCheckCommand.Run(rest),
                "codescan" => CodeScanCommand.Run(rest),
                "pose-snapshot" => PoseSnapshotCommand.Run(rest),
                "pose-filter" => PoseFilterCommand.Run(rest),
                "pose-context" => PoseContextCommand.Run(rest),
                "peek" => PeekCommand.Run(rest),
                "screens" => ScreensCommand.Run(rest),
                "pins" => PinsCommand.Run(rest),
                "conversations" => ConversationsCommand.Run(rest),
                "quest" => QuestCommand.Run(rest),
                "gizmos" => GizmosCommand.Run(rest),
                "waypoints" => WaypointsCommand.Run(rest),
                "markers" => MarkersCommand.Run(rest),
                "sno-scan" => SnoScanCommand.Run(rest),
                "words" => WordsCommand.Run(rest),
                _ => throw new ArgumentException($"Unknown command '{args[0]}'."),
            };
            return code;
        }
        catch (Exception e) when (e is ArgumentException or InvalidDataException or IOException or InvalidOperationException)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(Usage);
            return 1;
        }
    }
}
