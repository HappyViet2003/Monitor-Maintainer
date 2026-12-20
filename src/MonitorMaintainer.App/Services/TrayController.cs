using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Services;

/// <summary>The tray icon: left click opens the profile tiles, right click the menu.</summary>
internal sealed class TrayController : INotifier, IDisposable
{
    private readonly TaskbarIcon _icon;
    private AppServices? _services;
    private AppController? _controller;
    private Action? _showMainWindow;
    private Action? _saveCurrent;
    private Action? _exit;
    private QuickSwitchWindow? _quickSwitch;

    public TrayController()
    {
        _icon = new TaskbarIcon
        {
            ToolTipText = "Monitor Maintainer",
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/app.ico")),
            ContextMenu = new ContextMenu(),
            NoLeftClickDelay = true,
        };
        _icon.TrayLeftMouseUp += (_, _) => ShowQuickSwitch();
        _icon.TrayRightMouseDown += (_, _) => BuildMenu();
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void Attach(AppServices services, AppController controller, Action showMainWindow, Action saveCurrent, Action exit)
    {
        _services = services;
        _controller = controller;
        _showMainWindow = showMainWindow;
        _saveCurrent = saveCurrent;
        _exit = exit;
        BuildMenu();
    }

    public void Info(string title, string message) => Notify(title, message, NotificationIcon.Info);

    public void Error(string title, string message) => Notify(title, message, NotificationIcon.Error);

    public void Dispose() => _icon.Dispose();

    private void Notify(string title, string message, NotificationIcon kind)
    {
        AppLog.Info($"Hinweis: {title} – {message.Replace(Environment.NewLine, " | ", StringComparison.Ordinal)}");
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

        if (_controller.AutostartAvailable)
        {
            var autostart = new MenuItem { Header = "Mit Windows starten", IsCheckable = true, IsChecked = _controller.AutostartEnabled };
            autostart.Click += (_, _) => _controller.AutostartEnabled = autostart.IsChecked;
            menu.Items.Add(autostart);
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Beenden", () => _exit?.Invoke()));
    }

    private static MenuItem Item(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }
}
