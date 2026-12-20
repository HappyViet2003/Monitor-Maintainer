using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace MonitorMaintainer.Native.Interop;

[ExcludeFromCodeCoverage(Justification = "Reine extern-Signaturen.")]
internal static class KernelNative
{
    public const int AttachParentProcess = -1;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AttachConsole(int processId);
}
