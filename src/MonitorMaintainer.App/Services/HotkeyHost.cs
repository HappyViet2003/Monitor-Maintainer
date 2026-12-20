using System.Windows.Interop;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Native.Shell;

namespace MonitorMaintainer.App.Services;

/// <summary>Invisible message window that receives the global emergency hotkey.</summary>
internal sealed class HotkeyHost : IDisposable
{
    private const int HotkeyId = 0x4D4D;
    private static readonly IntPtr MessageOnlyParent = new(-3);

    private readonly HwndSource _source;
    private GlobalHotkey? _hotkey;

    public HotkeyHost()
    {
        _source = new HwndSource(new HwndSourceParameters("Monitor-Maintainer-Hotkey") { ParentWindow = MessageOnlyParent, WindowStyle = 0 });
        _source.AddHook(WndProc);
    }

    public event EventHandler? Pressed;

    /// <summary>Registers the hotkey text (e.g. Ctrl+Alt+Shift+R); returns an error text or <c>null</c>.</summary>
    public string? Register(string text)
    {
        _hotkey?.Dispose();
        _hotkey = null;

        if (!HotkeyGesture.TryParse(text, out var gesture))
        {
            return $"\"{text}\" ist kein gültiger Hotkey (Beispiel: Strg+Alt+Umschalt+R).";
        }

        _hotkey = GlobalHotkey.TryRegister(_source.Handle, HotkeyId, gesture!, out var error);
        return _hotkey is null ? $"{gesture} wird schon von einem anderen Programm verwendet (Fehler {error})." : null;
    }

    public void Dispose()
    {
        _hotkey?.Dispose();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == GlobalHotkey.WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }
}
