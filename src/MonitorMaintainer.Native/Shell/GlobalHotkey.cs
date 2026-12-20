using System.Runtime.InteropServices;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Native.Interop;

namespace MonitorMaintainer.Native.Shell;

/// <summary>Registers a system-wide hotkey for a window; the window receives WM_HOTKEY (0x0312) with the id.</summary>
public sealed class GlobalHotkey : IDisposable
{
    public const int WmHotkey = 0x0312;

    private readonly IntPtr _window;
    private bool _registered;

    private GlobalHotkey(IntPtr window, int id)
    {
        _window = window;
        Id = id;
    }

    public int Id { get; }

    /// <summary>Registers the hotkey; returns <c>null</c> with an error code if another app already uses it.</summary>
    public static GlobalHotkey? TryRegister(IntPtr window, int id, HotkeyGesture gesture, out int errorCode)
    {
        ArgumentNullException.ThrowIfNull(gesture);
        var modifiers = (uint)gesture.Modifiers | UserNative.ModNoRepeat;
        if (!UserNative.RegisterHotKey(window, id, modifiers, (uint)gesture.VirtualKey))
        {
            errorCode = Marshal.GetLastPInvokeError();
            return null;
        }

        errorCode = 0;
        return new GlobalHotkey(window, id) { _registered = true };
    }

    public void Dispose()
    {
        if (_registered)
        {
            UserNative.UnregisterHotKey(_window, Id);
            _registered = false;
        }
    }
}
