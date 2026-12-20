using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace MonitorMaintainer.Native.Interop;

[ExcludeFromCodeCoverage(Justification = "Reine extern-Signaturen.")]
internal static class UserNative
{
    public const uint ModNoRepeat = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
