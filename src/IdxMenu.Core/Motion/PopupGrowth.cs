using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Motion;

/// <summary>One picture of a growing window, in the measures of the finished one.</summary>
/// <param name="Area">What is seen of it.</param>
/// <param name="ContentX">Where the content begins; it may be larger than the area and is cut off by it.</param>
/// <param name="Picture">Opacity of the live pictures in it: they come into a frame that is already there, and go before it does.</param>
public readonly record struct GrowthFrame(LayoutRect Area, double ScaleX, double ScaleY, double ContentX, double ContentY, double Opacity, double Picture);

/// <summary>
/// A window that grows out of the button it belongs to and closes back into it. It begins right beside the button as a
/// small copy of itself, as wide as the button. While its proportions differ from the finished ones, half of the
/// difference is squeezed and the other half cut off on the side away from the button.
/// </summary>
/// <param name="Edge">The screen edge with the bar.</param>
/// <param name="Center">The middle of the button along the bar, seen from the beginning of the window.</param>
/// <param name="Length">The length of the button along the bar.</param>
public readonly record struct PopupGrowth(BarEdge Edge, double Width, double Height, double Center, double Length)
{
    /// <summary>The part of the way on which the live pictures fade in.</summary>
    private const double PictureFrom = 0.25, PictureTo = 0.8;

    private bool IsUpright => Edge is BarEdge.Left or BarEdge.Right;

    /// <summary>The small copy at the beginning.</summary>
    public LayoutRect Start
    {
        get
        {
            var along = IsUpright ? Height : Width;
            var scale = along <= 0 ? 0 : Math.Min(1, Length / along);
            var (w, h) = (Width * scale, Height * scale);
            return Edge switch
            {
                BarEdge.Left => new(0, Beside(h, Height), w, h),
                BarEdge.Right => new(Width - w, Beside(h, Height), w, h),
                BarEdge.Top => new(Beside(w, Width), 0, w, h),
                _ => new(Beside(w, Width), Height - h, w, h),
            };
        }
    }

    private double Beside(double size, double whole) => Math.Clamp(Center - size / 2, 0, Math.Max(0, whole - size));

    /// <summary>The way it grows.</summary>
    public double Distance => Math.Max(Width - Start.Width, Height - Start.Height);

    /// <summary>
    /// Whether the width goes first. Away from an upright bar it does, away from the others the height; on the way back
    /// it is the other way round.
    /// </summary>
    public bool WidthLeads(bool closing) => IsUpright != closing;

    /// <param name="x">0: as at the beginning, 1: finished. Width and height do not go at the same time.</param>
    public GrowthFrame At(double x, double y)
    {
        var from = Start;
        var area = new LayoutRect(from.X * (1 - x), from.Y * (1 - y), from.Width + (Width - from.Width) * x, from.Height + (Height - from.Height) * y);
        if (Width <= 0 || Height <= 0) return new GrowthFrame(area, 1, 1, 0, 0, 0, 0);

        var (scaleX, scaleY) = (area.Width / Width, area.Height / Height);
        var middle = Math.Sqrt(scaleX * scaleY);
        (scaleX, scaleY) = (Math.Max(scaleX, middle), Math.Max(scaleY, middle));
        // Cut off away from the button: the side of the bar stays, along the bar the place of the button.
        var along = Math.Clamp(Center / (IsUpright ? Height : Width), 0, 1);
        var (left, top) = Edge switch
        {
            BarEdge.Left => (0.0, along),
            BarEdge.Right => (1.0, along),
            BarEdge.Top => (along, 0.0),
            _ => (along, 1.0),
        };
        return new GrowthFrame(area, scaleX, scaleY,
            area.X + (area.Width - Width * scaleX) * left, area.Y + (area.Height - Height * scaleY) * top,
            Math.Clamp(x + y, 0, 1), Math.Clamp((Math.Min(x, y) - PictureFrom) / (PictureTo - PictureFrom), 0, 1));
    }
}
