using D4Assist.Navigation;
using D4Memory.Ui;

namespace D4Assist.Game;

/// <summary>
/// Where a world point shows on the open world map, in the game window's client pixels (research/client-memory.md §4, world
/// map view). The map uses the play camera's axes (<see cref="ScreenDirections"/>) and a scale of <see cref="ScaleAtReference"/> /
/// zoom pixels per unit at a 1080-px-high 16:9 client; other window shapes go through <see cref="Normalized"/> first.
/// </summary>
public static class MapProjection
{
    private const double ReferenceHeight = 1080, ReferenceAspect = 16.0 / 9;

    /// <summary>Pixels per world unit along a screen axis, times the zoom, at a 1080-px-high client (≈ ⅔ of the height).</summary>
    public const double ScaleAtReference = 732;

    /// <summary>The map's zoom all the way out (live 2026-10-18/19, 1920x1080): it then shows ~1400 units above and below its center.</summary>
    public const float MaxZoom = 3046f;

    // The map area at 1080 px: the whole width but the side bar on the right, below the tab bar, above the button hints.
    private const double SideBarWidth = 80, AreaTop = 70, AreaBottom = 1015;

    // The game draws within these width/height ratios and bars the rest of the window (live 2026-12-05, windowed).
    private const double MinAspect = 1.6, MaxAspect = 3.0;

    // The zoom the game reports grows with the drawn area's diagonal, its height counted at this share squared: fitted to one
    // zoom step at nine window shapes from 16:10 to 3:1, within 0.1 % (live 2026-12-05).
    private const double ZoomHeightShareSquared = 0.6726;

    /// <summary>The view with its zoom as a 16:9 client reports it at the same step, which <see cref="ToClient"/>, <see cref="MaxZoom"/>
    /// and every zoom threshold take.</summary>
    public static MapView Normalized(MapView view, int clientWidth, int clientHeight)
    {
        if (clientWidth <= 0 || clientHeight <= 0) return view;
        double aspect = Content(clientWidth, clientHeight).Width / Content(clientWidth, clientHeight).Height;
        return view with { Zoom = (float)(view.Zoom / ZoomFactor(aspect)) };
    }

    /// <summary>The client pixel of world point (<paramref name="worldX"/>, <paramref name="worldY"/>) on a <see cref="Normalized"/> view;
    /// null when it falls outside the map area (zoom out or pan to bring it in), or within <paramref name="inset"/> pixels (at
    /// 1080 px) of its edge.</summary>
    public static (int X, int Y)? ToClient(MapView view, double worldX, double worldY, int clientWidth, int clientHeight, double inset = 0)
    {
        if (clientWidth <= 0 || clientHeight <= 0) return null;
        var (left, top, width, height) = Content(clientWidth, clientHeight);
        double unit = height / ReferenceHeight;
        double pixelsPerAxisUnit = ScaleAtReference * unit / view.Zoom * Math.Sqrt(2); // ToScreen scales the diagonals by 1/√2
        var (right, up) = ScreenDirections.ToScreen(worldX - view.CenterX, worldY - view.CenterY);
        double areaWidth = width - SideBarWidth * unit;
        double x = areaWidth / 2 + right * pixelsPerAxisUnit, y = height / 2 - up * pixelsPerAxisUnit;
        double edge = inset * unit;
        if (x < edge || x >= areaWidth - edge || y < (AreaTop + inset) * unit || y >= (AreaBottom - inset) * unit) return null;
        return ((int)Math.Round(left + x), (int)Math.Round(top + y));
    }

    // The part of the client the game draws in, centered, with bars above and below or at the sides beyond its ratios.
    private static (double Left, double Top, double Width, double Height) Content(int clientWidth, int clientHeight)
    {
        double aspect = (double)clientWidth / clientHeight;
        if (aspect < MinAspect) return (0, (clientHeight - clientWidth / MinAspect) / 2, clientWidth, clientWidth / MinAspect);
        if (aspect > MaxAspect) return ((clientWidth - clientHeight * MaxAspect) / 2, 0, clientHeight * MaxAspect, clientHeight);
        return (0, 0, clientWidth, clientHeight);
    }

    private static double ZoomFactor(double aspect) =>
        Math.Sqrt((aspect * aspect + ZoomHeightShareSquared) / (ReferenceAspect * ReferenceAspect + ZoomHeightShareSquared));
}
