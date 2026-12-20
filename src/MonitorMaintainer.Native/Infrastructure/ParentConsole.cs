using MonitorMaintainer.Native.Interop;

namespace MonitorMaintainer.Native.Infrastructure;

/// <summary>Lets the WinExe print to the console it was started from (e.g. for <c>--diag</c>).</summary>
public static class ParentConsole
{
    /// <summary>Attaches to the parent console; returns false when started without one (e.g. Explorer).</summary>
    public static bool TryAttach() => TryAttach(() => KernelNative.AttachConsole(KernelNative.AttachParentProcess));

    internal static bool TryAttach(Func<bool> attach)
    {
        var attached = attach();
        if (attached)
        {
            // Re-open the standard streams so Console.Out writes to the attached console.
            var stdout = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            var stderr = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
            Console.SetOut(stdout);
            Console.SetError(stderr);
            Console.WriteLine();
        }

        return attached;
    }
}
