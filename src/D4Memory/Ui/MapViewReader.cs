using D4Memory.SceneRoute;
using D4Memory.Pools;
using D4Memory.Scan;

namespace D4Memory.Ui;

/// <summary>What the world map shows: its center in world units and its zoom (larger is farther out).</summary>
public readonly record struct MapView(float CenterX, float CenterY, float Zoom);

/// <summary>Reads the world map's view (research/client-memory.md §4, world map view); meaningful while screen_Map is open.</summary>
public static class MapViewReader
{
    // [G + GameObjectFields.MapObject (0xC78 in 3.2, 0xC70 since 3.3.0)] → the map object: f32 zoom at +0x2F4, f32 center X, Y at
    // +0x2FC (live 2026-10-18, build 3.2.3.73883; the same in 3.3.0.74415). The zoom sits 8 bytes before the center.
    public const int KnownCenterOffset = 0x2FC;
    private const int ZoomBeforeCenter = 8;

    // The center's offset in use: the known one until Relocate finds it elsewhere after an update.
    private static volatile int s_centerOffset = KnownCenterOffset;

    // Zoom steps seen live: 125.6, 417.6, 1001.6, 1877.6. Anything far outside is not the map object. The world spans a few
    // thousand units: a center far beyond is no map view.
    private const float MinZoom = 10, MaxZoom = 100_000, MaxCoordinate = 20_000;

    // Bytes of the map object searched by Relocate; how close the center must be to the player when the map opens on him.
    private const int SearchBytes = 0x1000;
    private const float OnPlayer = 3f;

    /// <summary>The center's offset in the map object in use.</summary>
    public static int CenterOffset => s_centerOffset;

    /// <summary>Null when the map object is unreadable or its values are no map view.</summary>
    public static MapView? Read(IMemoryReader memory, long moduleBase, long gameObjectPointerRva, GameObjectFields? fields = null) =>
        MapObject(memory, moduleBase, gameObjectPointerRva, fields) is { } map
            ? ReadAt(memory, map, s_centerOffset) ?? ReadAt(memory, map, KnownCenterOffset) : null;

    /// <summary>True when the object at <paramref name="map"/> holds a plausible map view (GameObjectFields' check).</summary>
    public static bool IsMapObject(IMemoryReader memory, long map) =>
        (ReadAt(memory, map, s_centerOffset) ?? ReadAt(memory, map, KnownCenterOffset)) is not null;

    /// <summary>
    /// After an update moved the view inside the map object: the map opens centered on the player, so the center is the pair
    /// of floats at the player's position with a plausible zoom 8 bytes before it. Call it while the map is open and the
    /// known place reads nothing; returns the new offset (kept for later reads) or null.
    /// </summary>
    public static int? Relocate(IMemoryReader memory, long moduleBase, long gameObjectPointerRva, float playerX, float playerY,
        GameObjectFields? fields = null)
    {
        if (MapObject(memory, moduleBase, gameObjectPointerRva, fields) is not { } map) return null;
        var bytes = new byte[SearchBytes];
        if (!memory.TryRead(map, bytes, bytes.Length)) return null;
        int? best = null;
        for (int o = ZoomBeforeCenter; o + 8 <= bytes.Length; o += 4)
        {
            float x = BitConverter.ToSingle(bytes, o), y = BitConverter.ToSingle(bytes, o + 4);
            if (!float.IsFinite(x) || !float.IsFinite(y) || Math.Abs(x - playerX) > OnPlayer || Math.Abs(y - playerY) > OnPlayer) continue;
            float zoom = BitConverter.ToSingle(bytes, o - ZoomBeforeCenter);
            if (!float.IsFinite(zoom) || zoom is < MinZoom or > MaxZoom) continue;
            if (best is null || Math.Abs(o - KnownCenterOffset) < Math.Abs(best.Value - KnownCenterOffset)) best = o;
        }
        if (best is { } found) s_centerOffset = found;
        return best;
    }

    private static long? MapObject(IMemoryReader memory, long moduleBase, long gameObjectPointerRva, GameObjectFields? fields)
    {
        if (!PoolContainer.TryReadU64(memory, moduleBase + gameObjectPointerRva, out ulong g) || g == 0) return null;
        if (!PoolContainer.TryReadU64(memory, (long)g + (fields ?? GameObjectFields.Known).MapObject, out ulong map) || map == 0) return null;
        return (long)map;
    }

    private static MapView? ReadAt(IMemoryReader memory, long map, int centerOffset)
    {
        var bytes = new byte[ZoomBeforeCenter + 2 * sizeof(float)];
        if (!memory.TryRead(map + centerOffset - ZoomBeforeCenter, bytes, bytes.Length)) return null;
        float zoom = BitConverter.ToSingle(bytes, 0);
        float x = BitConverter.ToSingle(bytes, ZoomBeforeCenter), y = BitConverter.ToSingle(bytes, ZoomBeforeCenter + sizeof(float));
        if (!float.IsFinite(zoom) || zoom is < MinZoom or > MaxZoom) return null;
        if (!float.IsFinite(x) || !float.IsFinite(y) || Math.Abs(x) > MaxCoordinate || Math.Abs(y) > MaxCoordinate) return null;
        return new MapView(x, y, zoom);
    }
}
