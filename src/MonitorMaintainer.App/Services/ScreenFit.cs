namespace MonitorMaintainer.App.Services;

/// <summary>A rectangle in physical screen pixels (right and bottom exclusive).</summary>
internal readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public bool Contains(PixelRect other) =>
        other.Left >= Left && other.Top >= Top && other.Right <= Right && other.Bottom <= Bottom;
}

/// <summary>Keeps a window fully inside a monitor's work area after the display layout changed.</summary>
internal static class ScreenFit
{
    /// <summary>
    /// Top-left position for <paramref name="window"/>: unchanged while it lies fully inside <paramref name="workArea"/>,
    /// otherwise centred there. A window bigger than the work area is pinned to its top-left corner so the title stays reachable.
    /// </summary>
    public static (int X, int Y) Place(PixelRect window, PixelRect workArea)
    {
        if (workArea.Contains(window))
        {
            return (window.Left, window.Top);
        }

        var x = workArea.Left + Math.Max(0, (workArea.Width - window.Width) / 2);
        var y = workArea.Top + Math.Max(0, (workArea.Height - window.Height) / 2);
        return (x, y);
    }
}
