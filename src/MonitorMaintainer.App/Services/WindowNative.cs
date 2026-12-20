using System.Runtime.InteropServices;

namespace MonitorMaintainer.App.Services;

/// <summary>The few user32 calls the countdown needs to stay visible while Windows rearranges the displays.</summary>
internal static class WindowNative
{
    public const int WmDisplayChange = 0x007E;

    private const uint MonitorDefaultToNearest = 2;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoActivate = 0x0010;
    private static readonly IntPtr HwndTopmost = new(-1);

    /// <summary>Work area (without taskbar) of the monitor nearest to the window, in physical pixels.</summary>
    public static PixelRect? WorkAreaOf(IntPtr hwnd)
    {
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info) ? info.Work.ToPixelRect() : null;
    }

    public static PixelRect? BoundsOf(IntPtr hwnd) =>
        GetWindowRect(hwnd, out var rect) ? rect.ToPixelRect() : null;

    /// <summary>Moves the window (size unchanged) and puts it back on top of other topmost windows.</summary>
    public static void MoveTopmost(IntPtr hwnd, int x, int y) =>
        SetWindowPos(hwnd, HwndTopmost, x, y, 0, 0, SwpNoSize | SwpNoActivate);

    /// <summary>Asks for a full repaint; WPF renders the whole window again on WM_PAINT.</summary>
    public static void Repaint(IntPtr hwnd) => InvalidateRect(hwnd, IntPtr.Zero, false);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, [MarshalAs(UnmanagedType.Bool)] bool erase);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly PixelRect ToPixelRect() => new(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }
}
