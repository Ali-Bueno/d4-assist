using D4Memory.Safety;
using D4Memory.SceneRoute;

namespace D4MemScan.Commands;

/// <summary>`codescan`: the containers' offsets in G read from the game's code in the readable image view (CodeSignatures).</summary>
internal static class CodeScanCommand
{
    public static int Run(string[] args)
    {
        var reader = new ArgReader(args);
        var (store, _, install) = GameData.Open(reader);
        using (store)
        {
            string exePath = Path.Combine(install, GameData.MainModuleFileName);
            using var process = ProcessReader.OpenDiabloIv();
            var regions = process.ImageRegions();
            var modules = ModuleLocator.LocateAll(regions, process, exePath);
            var (offsets, live) = Offsets.DiscoverAny(process, exePath);
            if (offsets is null) return 1;
            var image = CodeSignatures.ReadImage(process, regions.Where(r => r.AllocationBase == live.Base), live.Base, live.SizeOfImage);
            if (reader.Get("--strings") is { } needle)
            {
                var text = System.Text.Encoding.ASCII.GetString(image);
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"[ -~]{6,200}"))
                    if (m.Value.Contains(needle, StringComparison.OrdinalIgnoreCase)) Console.WriteLine($"  0x{m.Index:X}: {m.Value}");
                return 0;
            }
            foreach (var module in modules)
            {
                var code = CodeSignatures.ReadImage(process, regions.Where(r => r.AllocationBase == module.Base), module.Base, module.SizeOfImage);
                int nonZero = code.Count(b => b != 0);
                Console.WriteLine($"Copy 0x{module.Base:X}: {nonZero / 1024} KB readable of {module.SizeOfImage / 1024} KB");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                foreach (var (pool, found) in CodeSignatures.ContainerOffsets(code, image, offsets.GameObjectPointerRva))
                    Console.WriteLine($"  {pool}: {(found.Count == 0 ? "none" : string.Join(", ", found.Select(f => $"G+0x{f.Offset:X} x{f.Count}")))}");
                Console.WriteLine($"  ({clock.ElapsedMilliseconds} ms)");
            }
            return 0;
        }
    }
}
