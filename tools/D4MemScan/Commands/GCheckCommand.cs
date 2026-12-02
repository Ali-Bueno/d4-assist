using D4Memory.Actors;
using D4Memory.Safety;
using D4Memory.Ui;

namespace D4MemScan.Commands;

/// <summary>
/// `gcheck`: runs every reader that starts at the game object G once and prints what each returns (null = unreadable), so a
/// game update's broken readers show at a glance.
/// </summary>
internal static class GCheckCommand
{
    public static int Run(string[] args)
    {
        var reader = new ArgReader(args);
        var (store, schema, install) = GameData.Open(reader);
        using (store)
        {
            var types = new D4Data.Readers.CurrencyTypeReader(store, schema);
            Console.WriteLine($"Currency types: Helltide_Currency {types.TypeOf("Helltide_Currency")}, Helltide_BossSummon_Currency {types.TypeOf("Helltide_BossSummon_Currency")}");
            using var process = ProcessReader.OpenDiabloIv();
            var (offsets, module) = Offsets.DiscoverAny(process, Path.Combine(install, GameData.MainModuleFileName));
            if (offsets is null) return 1;
            long b = module.Base, rva = offsets.GameObjectPointerRva;
            var f = offsets.GameFields;
            foreach (var (name, pool) in new[] { ("RActor", offsets.Actor), ("Scene", offsets.Scene), ("ACD", offsets.Acd!.Pool) })
                Console.WriteLine(D4Memory.Pools.PoolContainer.TryOpen(process, b, offsets, pool, out var container)
                    ? $"{name} pool: table {container.ChunkTableIndex}, stride 0x{container.Stride:X}, {container.OccupiedSlots().Count()} slots"
                    : $"{name} pool: unreadable");
            // Each scene slot's CScene record (research/client-memory.md §1): its scene, rotation length, local AABB center and
            // DRLG flag, to see the record's fields still sit where CSceneRecordMatcher reads them.
            if (D4Memory.Pools.PoolContainer.TryOpen(process, b, offsets, offsets.Scene, out var scenes))
                foreach (var (slot, id) in scenes.OccupiedSlots())
                {
                    var r = new byte[0x400];
                    long at = slot + offsets.SceneRecordOffset;
                    if (!process.TryRead(at - 52, r, r.Length)) continue;
                    int o = 52;
                    int sno = BitConverter.ToInt32(r, o);
                    var q = new System.Numerics.Quaternion(BitConverter.ToSingle(r, o + 80), BitConverter.ToSingle(r, o + 84), BitConverter.ToSingle(r, o + 88), BitConverter.ToSingle(r, o + 92));
                    Console.WriteLine($"  scene slot {id:X}: {store.Name(sno) ?? sno.ToString()} |q| {q.Length():F3} pos ({BitConverter.ToSingle(r, o + 96):F0},{BitConverter.ToSingle(r, o + 100):F0}) drlg {BitConverter.ToInt32(r, o - 20)} exits {BitConverter.ToInt32(r, o - 44)}/{BitConverter.ToInt32(r, o + 420)}");
                }
            // The player record's fallback (PlayerRecordLayout.Find): from the player actors' positions in the RActor pool.
            if (D4Memory.Pools.PoolContainer.TryOpen(process, b, offsets, offsets.Actor, out var actorPool))
            {
                var playerSnos = Scan.PlayerRecordLocator.PlayerActorSnos(store, schema);
                var positions = new List<System.Numerics.Vector3>();
                var slotBytes = new byte[offsets.ActorFields.Position + 12];
                foreach (var (address, _) in actorPool.OccupiedSlots())
                    if (process.TryRead(address, slotBytes, slotBytes.Length) && playerSnos.Contains(BitConverter.ToInt32(slotBytes, offsets.ActorFields.ActorSno)))
                        positions.Add(new(BitConverter.ToSingle(slotBytes, offsets.ActorFields.Position), BitConverter.ToSingle(slotBytes, offsets.ActorFields.Position + 4),
                            BitConverter.ToSingle(slotBytes, offsets.ActorFields.Position + 8)));
                var (worldSno, _) = WorldResolver.Resolve(store, schema, install);
                var sceneSnos = Scan.PlayerRecordLocator.SceneSnos(store, schema);
                var buffer = new byte[D4Memory.Scan.RegionWindows.DefaultWindowBytes];
                var hits = new List<string>();
                foreach (var region in ModuleLocator.WritableRegionsAt(process.ImageRegions(), b))
                    foreach (var (address, data) in D4Memory.Scan.RegionWindows.ReadRegion(process, region, buffer))
                        foreach (var (at, layout) in D4Memory.Scan.PlayerRecordLayout.Find(data.Span, address, worldSno, playerSnos, sceneSnos, positions))
                            hits.Add($"0x{at:X} {layout}");
                Console.WriteLine($"Player record by actor position ({positions.Count} player actors): {(hits.Count == 0 ? "none" : string.Join("; ", hits.Distinct()))}");
            }
            var currencies = CurrencyReader.Read(process, b, rva, f);
            Console.WriteLine($"Currencies: {(currencies is null ? "null" : $"gold {currencies[0]}, cinders {currencies[CurrencyReader.Cinders]}, hearts {currencies[CurrencyReader.BanefulHearts]}")}");
            Console.WriteLine($"Local slot: {(ActivatedWaypointsReader.LocalSlot(process, b, rva, f) is { } s ? $"0x{s:X}" : "null")}");
            Console.WriteLine($"World tier: {WorldTierReader.Read(process, b, rva, f)?.ToString() ?? "null"}");
            Console.WriteLine($"Completed quests: {CompletedQuestsReader.Read(process, b, rva, f)?.Count.ToString() ?? "null"}");
            var map = MapViewReader.Read(process, b, rva, f);
            Console.WriteLine($"Map view: {(map is null ? "null" : map.ToString())}");
            Console.WriteLine($"World tier menu open: {WorldTierMenuReader.IsOpen(process, b, rva, f)?.ToString() ?? "null"}");
            Console.WriteLine($"World states: {WorldStateReader.Read(process, b, rva, null, f)?.Count.ToString() ?? "null"}");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var head = MapMarkerReader.Locate(process, b, rva);
            Console.WriteLine($"Map markers: {(head is { } h ? $"head 0x{h:X}, {MapMarkerReader.TryRead(process, h)?.Count} markers" : "not found")} ({clock.ElapsedMilliseconds} ms)");
            return 0;
        }
    }
}
