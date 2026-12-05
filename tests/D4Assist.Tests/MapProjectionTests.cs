using D4Assist.Game;
using D4Memory.Ui;

namespace D4Assist.Tests;

public class MapProjectionTests
{
    // Live 2026-10-18, 1920×1080, map centered on the player in Gea Kul (681.64, -410.26): the waypoint icons' pixels on three
    // screenshots (research/client-memory.md §4, world map view).
    private static readonly MapView FarOut = new(681.64f, -410.26f, 1877.56f), Near = new(681.64f, -410.26f, 417.62f);

    [Theory]
    [InlineData(680, -418, 918, 538)]   // Gea Kul
    [InlineData(-236, 386, 1590, 494)]  // Zarbinzet
    [InlineData(1038, 152, 999, 900)]   // Kurast Bazaar
    public void Waypoints_land_on_their_icons_far_out(double x, double y, int iconX, int iconY)
    {
        var pixel = MapProjection.ToClient(FarOut, x, y, 1920, 1080);

        Assert.NotNull(pixel);
        Assert.InRange(pixel.Value.X, iconX - 8, iconX + 8);
        Assert.InRange(pixel.Value.Y, iconY - 8, iconY + 8);
    }

    [Fact]
    public void Gea_Kul_lands_on_its_icon_zoomed_in()
    {
        var pixel = MapProjection.ToClient(Near, 680, -418, 1920, 1080);

        Assert.NotNull(pixel);
        Assert.InRange(pixel.Value.X, 909 - 5, 909 + 5);
        Assert.InRange(pixel.Value.Y, 524 - 5, 524 + 5);
    }

    [Fact]
    public void A_point_off_the_map_area_has_no_pixel()
    {
        Assert.Null(MapProjection.ToClient(Near, -236, 386, 1920, 1080)); // Zarbinzet, far right of a near view
    }

    [Fact]
    public void The_projection_scales_with_the_client_height()
    {
        var pixel = MapProjection.ToClient(FarOut, -236, 386, 3840, 2160);

        Assert.NotNull(pixel);
        Assert.InRange(pixel.Value.X, 2 * 1590 - 16, 2 * 1590 + 16);
        Assert.InRange(pixel.Value.Y, 2 * 494 - 16, 2 * 494 + 16);
    }

    // Live 2026-12-05, windowed, the map at one zoom step centered in Cerrigar: the game reported 920.8 in a 1600x1100 client
    // (drawn 16:10, bars above and below), 1192.1 in 2400x1100, 1001.6 at 16:9; Tirmair's waypoint icon on screenshots.
    [Theory]
    [InlineData(1600, 1100, 920.8f, 1232, 577)]
    [InlineData(2400, 1100, 1192.1f, 1675, 581)]
    public void Waypoints_land_on_their_icons_in_other_window_shapes(int width, int height, float zoom, int iconX, int iconY)
    {
        var view = MapProjection.Normalized(new MapView(-1684.5f, -592.9f, zoom), width, height);

        var pixel = MapProjection.ToClient(view, -2010, -227, width, height);

        Assert.NotNull(pixel);
        Assert.InRange(pixel.Value.X, iconX - 5, iconX + 5);
        Assert.InRange(pixel.Value.Y, iconY - 5, iconY + 5);
    }

    [Theory]
    [InlineData(1920, 1080, 1001.6f)]
    [InlineData(1280, 720, 1001.6f)]
    [InlineData(1920, 1200, 920.6f)]
    [InlineData(1600, 1300, 920.8f)]  // narrower than 16:10: drawn 16:10
    [InlineData(2200, 1100, 1105.4f)]
    [InlineData(2560, 1080, 1283.1f)]
    [InlineData(2400, 900, 1428.0f)]
    [InlineData(2400, 700, 1593.2f)]  // wider than 3:1: drawn 3:1
    public void One_zoom_step_normalizes_to_its_16_9_zoom_in_every_window_shape(int width, int height, float zoom) =>
        Assert.InRange(MapProjection.Normalized(new MapView(0, 0, zoom), width, height).Zoom, 1001.6f * 0.995f, 1001.6f * 1.005f);
}
