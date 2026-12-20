using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using MonitorMaintainer.App.Services;

namespace MonitorMaintainer.App.Views;

/// <summary>Safety countdown after a switch: keep the new state or go back. Timeout, Esc and closing revert.</summary>
/// <remarks>
/// The window appears while Windows is still bringing the new displays up (monitors waking, the old one going away).
/// Every display change after that can leave it measured, placed or painted for the old layout, which hid the buttons.
/// So it measures, places and repaints itself again for a short while after each change.
/// </remarks>
public partial class CountdownWindow
{
    private static readonly TimeSpan RefitWindow = TimeSpan.FromSeconds(3);

    private readonly TaskCompletionSource<bool> _result = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly TimeSpan _duration;
    private readonly DateTime _deadline;
    private IntPtr _hwnd;
    private DateTime _refitUntil;

    public CountdownWindow(string profileName, IReadOnlyList<string> hints, TimeSpan duration, string? emergencyHotkey)
    {
        InitializeComponent();
        _duration = duration;
        _deadline = DateTime.UtcNow + duration;
        Heading.Text = $"„{profileName}“ behalten?";
        Hints.ItemsSource = hints;
        HotkeyHint.Text = emergencyHotkey is null ? string.Empty : $"Notfall: {emergencyHotkey}";
        _timer.Tick += (_, _) => Tick();
        Tick();
        _timer.Start();
        PreviewKeyDown += OnKey;
    }

    /// <summary>True when the user keeps the change.</summary>
    public Task<bool> Result => _result.Task;

    public void Revert() => Finish(false);

    /// <summary>Closes without a decision (used after a crash; the change was already reverted).</summary>
    public void Abandon() => Finish(false);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd)?.AddHook(OnMessage);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        ScheduleRefit();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ScheduleRefit();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _timer.Stop();
        _result.TrySetResult(false);
    }

    private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WindowNative.WmDisplayChange)
        {
            ScheduleRefit();
        }

        return IntPtr.Zero;
    }

    private void ScheduleRefit()
    {
        _refitUntil = DateTime.UtcNow + RefitWindow;
        Dispatcher.BeginInvoke(Refit, DispatcherPriority.Background);
    }

    /// <summary>Size to the content again, stay fully on the monitor, stay on top and paint everything.</summary>
    private void Refit()
    {
        if (_hwnd == IntPtr.Zero || !IsLoaded)
        {
            return;
        }

        SizeToContent = SizeToContent.Manual;
        SizeToContent = SizeToContent.Height;
        UpdateLayout();

        if (WindowNative.BoundsOf(_hwnd) is { } bounds && WindowNative.WorkAreaOf(_hwnd) is { } workArea)
        {
            var (x, y) = ScreenFit.Place(bounds, workArea);
            WindowNative.MoveTopmost(_hwnd, x, y);
        }

        WindowNative.Repaint(_hwnd);
    }

    private void Tick()
    {
        var now = DateTime.UtcNow;
        var left = _deadline - now;
        if (left <= TimeSpan.Zero)
        {
            Finish(false);
            return;
        }

        Progress.Value = left / _duration;
        Remaining.Text = string.Create(CultureInfo.CurrentCulture, $"Zurücksetzen in {Math.Ceiling(left.TotalSeconds):0} s");

        if (now < _refitUntil)
        {
            Refit();
        }
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Finish(false);
        }
    }

    private void OnKeep(object sender, RoutedEventArgs e) => Finish(true);

    private void OnRevert(object sender, RoutedEventArgs e) => Finish(false);

    private void Finish(bool keep)
    {
        _timer.Stop();
        _result.TrySetResult(keep);
        if (IsLoaded)
        {
            Close();
        }
    }
}
