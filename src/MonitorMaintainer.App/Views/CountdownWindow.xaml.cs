using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace MonitorMaintainer.App.Views;

/// <summary>Safety countdown after a switch: keep the new state or go back. Timeout, Esc and closing revert.</summary>
public partial class CountdownWindow
{
    private readonly TaskCompletionSource<bool> _result = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly TimeSpan _duration;
    private readonly DateTime _deadline;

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

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _timer.Stop();
        _result.TrySetResult(false);
    }

    private void Tick()
    {
        var left = _deadline - DateTime.UtcNow;
        if (left <= TimeSpan.Zero)
        {
            Finish(false);
            return;
        }

        Progress.Value = left / _duration;
        Remaining.Text = string.Create(CultureInfo.CurrentCulture, $"Zurücksetzen in {Math.Ceiling(left.TotalSeconds):0} s");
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
