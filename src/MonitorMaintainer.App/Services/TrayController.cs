using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Power;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Services;

/// <summary>The tray icon: left click opens the profile tiles, right click the menu.</summary>
internal sealed class TrayController : INotifier, IDisposable
{
    private const string AppName = "Monitor Maintainer";

    private readonly TaskbarIcon _icon;
    private AppServices? _services;
    private AppController? _controller;
    private Action? _showMainWindow;
    private Action? _saveCurrent;
    private Action? _exit;
    private QuickSwitchWindow? _quickSwitch;
    private UpdateService? _updates;
    private Action? _notificationClick;

    public TrayController()
    {
        _icon = new TaskbarIcon
        {
            ToolTipText = AppName,
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/app.ico")),
            ContextMenu = new ContextMenu(),
            NoLeftClickDelay = true,
        };
        _icon.TrayLeftMouseUp += (_, _) => ShowQuickSwitch();
        _icon.TrayRightMouseDown += (_, _) => BuildMenu();
        _icon.TrayBalloonTipClicked += (_, _) =>
        {
            var click = _notificationClick;
            _notificationClick = null;
            click?.Invoke();
        };
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void Attach(AppServices services, AppController controller, Action showMainWindow, Action saveCurrent, Action exit)
    {
        _services = services;
        _controller = controller;
        _showMainWindow = showMainWindow;
        _saveCurrent = saveCurrent;
        _exit = exit;
        services.KeepAwake.Changed += (_, e) => _icon.Dispatcher.BeginInvoke(() => OnKeepAwakeChanged(e.Expired));
        BuildMenu();
    }

    /// <summary>Adds "Update auf vX installieren…" to the menu while an update is offered.</summary>
    public void AttachUpdates(UpdateService updates) => _updates = updates;

    public void Info(string title, string message) => Notify(title, message, NotificationIcon.Info, onClick: null);

    /// <summary>A notification that runs <paramref name="onClick"/> when the user clicks it.</summary>
    public void Info(string title, string message, Action onClick) => Notify(title, message, NotificationIcon.Info, onClick);

    public void Error(string title, string message) => Notify(title, message, NotificationIcon.Error, onClick: null);

    public void Dispose() => _icon.Dispose();

    private void Notify(string title, string message, NotificationIcon kind, Action? onClick)
    {
        AppLog.Info($"Hinweis: {title} – {message.Replace(Environment.NewLine, " | ", StringComparison.Ordinal)}");
        _notificationClick = onClick;
        try
        {
            _icon.ShowNotification(title, message, kind);
        }
        catch (InvalidOperationException)
        {
            // Notifications are a convenience; the log has the details.
        }
    }

    private void ShowQuickSwitch()
    {
        if (_services is null || _controller is null)
        {
            return;
        }

        _quickSwitch?.Close();
        _quickSwitch = new QuickSwitchWindow(
            _services.Library.Profiles,
            _services.FindActiveProfile(),
            profile => _ = _controller.ApplyAsync(profile),
            () => _saveCurrent?.Invoke(),
            () => _showMainWindow?.Invoke());
        _quickSwitch.Closed += (_, _) => _quickSwitch = null;
        _quickSwitch.Show();
    }

    private void BuildMenu()
    {
        if (_services is null || _controller is null || _icon.ContextMenu is not { } menu)
        {
            return;
        }

        menu.Items.Clear();
        var active = _services.FindActiveProfile();
        var profiles = _services.Library.Profiles;
        if (profiles.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "Noch keine Profile", IsEnabled = false });
        }

        foreach (var profile in profiles)
        {
            var item = new MenuItem
            {
                Header = profile.Name,
                ToolTip = ProfileDescription.Short(profile),
                IsCheckable = false,
                IsChecked = ReferenceEquals(profile, active),
                IsEnabled = !_controller.IsBusy,
            };
            item.Click += (_, _) => _ = _controller.ApplyAsync(profile);
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Aktuellen Zustand als Profil speichern…", () => _saveCurrent?.Invoke()));
        menu.Items.Add(Item("Profile verwalten…", () => _showMainWindow?.Invoke()));
        menu.Items.Add(new Separator());

        HotkeyGesture.TryParse(_controller.Settings.EmergencyHotkey, out var hotkey);
        var emergency = Item("Letzte bestätigte Konfiguration wiederherstellen", () => _ = _controller.EmergencyAsync());
        emergency.InputGestureText = hotkey?.ToString() ?? string.Empty;
        menu.Items.Add(emergency);
        menu.Items.Add(KeepAwakeMenu(_services.KeepAwake));

        if (_controller.AutostartAvailable)
        {
            var autostart = new MenuItem { Header = "Mit Windows starten", IsCheckable = true, IsChecked = _controller.AutostartEnabled };
            autostart.Click += (_, _) => _controller.AutostartEnabled = autostart.IsChecked;
            menu.Items.Add(autostart);
        }

        menu.Items.Add(new Separator());
        if (_updates is { IsOffered: true, Latest: { } latest } updates)
        {
            var update = Item($"Update auf v{latest.Version} installieren…", updates.ShowDialog);
            update.FontWeight = FontWeights.SemiBold;
            menu.Items.Add(update);
        }

        menu.Items.Add(Item("Beenden", () => _exit?.Invoke()));
    }

    /// <summary>"Bildschirm anlassen" with the durations, like Amphetamine on macOS.</summary>
    private MenuItem KeepAwakeMenu(KeepAwake keepAwake)
    {
        var root = new MenuItem { Header = "Bildschirm anlassen", IsChecked = keepAwake.IsActive };
        if (keepAwake.Describe() is { } state)
        {
            root.Items.Add(new MenuItem { Header = state, IsEnabled = false });
            root.Items.Add(new Separator());
        }

        foreach (var option in KeepAwake.Options)
        {
            var item = new MenuItem { Header = option.Label, IsChecked = keepAwake.IsSelected(option) };
            item.Click += (_, _) => ChangeKeepAwake(() => keepAwake.Start(option.Duration));
            root.Items.Add(item);
        }

        root.Items.Add(new Separator());
        var off = new MenuItem { Header = "Aus", IsChecked = !keepAwake.IsActive };
        off.Click += (_, _) => ChangeKeepAwake(keepAwake.Stop);
        root.Items.Add(off);
        return root;
    }

    private void ChangeKeepAwake(Action change)
    {
        try
        {
            change();
        }
        catch (InvalidOperationException ex)
        {
            AppLog.Error("Bildschirm anlassen fehlgeschlagen", ex);
            Error("Bildschirm anlassen", ex.Message);
        }
    }

    private void OnKeepAwakeChanged(bool expired)
    {
        var state = _services?.KeepAwake.Describe();
        _icon.ToolTipText = state is null ? AppName : $"{AppName}{Environment.NewLine}{state}";
        AppLog.Info(state ?? (expired ? "Bildschirm anlassen abgelaufen" : "Bildschirm anlassen aus"));
        if (expired)
        {
            Info("Bildschirm anlassen beendet", "Die gewählte Zeit ist abgelaufen. Der Bildschirm darf wieder ausgehen.");
        }
    }

    private static MenuItem Item(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }
}
