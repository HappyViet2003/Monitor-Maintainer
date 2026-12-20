using System.IO;
using System.Windows;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Services;

/// <summary>
/// Runs profile switches on the UI thread: apply in the background, ask with the safety countdown,
/// keep or revert, handle identical monitors, the emergency hotkey and crash recovery.
/// </summary>
internal sealed class AppController : IProfileActions
{
    private readonly AppServices _services;
    private readonly INotifier _notifier;
    private readonly Func<string, string?> _registerHotkey;
    private CountdownWindow? _countdown;
    private bool _busy;

    public AppController(AppServices services, INotifier notifier, Func<string, string?> registerHotkey)
    {
        _services = services;
        _notifier = notifier;
        _registerHotkey = registerHotkey;
        Settings = services.SettingsStore.Load();
    }

    public event EventHandler? BusyChanged;

    public bool IsBusy
    {
        get => _busy;
        private set
        {
            _busy = value;
            BusyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public AppSettings Settings { get; private set; }

    public bool AutostartAvailable => _services.Autostart is not null;

    public bool AutostartEnabled
    {
        get => _services.Autostart?.IsEnabled ?? false;
        set
        {
            try
            {
                _services.Autostart?.SetEnabled(value);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                _notifier.Error("Autostart", ex.Message);
            }
        }
    }

    public Profile CaptureCurrent(string name) => _services.Applier.Capture.Capture(name);

    public Profile? FindActive() => _services.FindActiveProfile();

    public string? SaveSettings(AppSettings settings)
    {
        Settings = settings.Normalized();
        _services.SettingsStore.Save(Settings);
        return _registerHotkey(Settings.EmergencyHotkey);
    }

    public async Task ApplyAsync(Profile profile)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await ApplyCoreAsync(profile);
        }
        catch (Exception ex) when (ex is DisplayApiException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppLog.Error($"Profil \"{profile.Name}\" konnte nicht angewendet werden", ex);
            _notifier.Error($"„{profile.Name}“ nicht angewendet", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Emergency hotkey: revert a running countdown, otherwise restore the last confirmed state.</summary>
    public async Task EmergencyAsync()
    {
        if (_countdown is not null)
        {
            AppLog.Info("Notfall-Hotkey während des Countdowns: zurücksetzen");
            _countdown.Revert();
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            AppLog.Info("Notfall-Hotkey: letzte bestätigte Konfiguration");
            var result = await Task.Run(() => _services.Applier.RestoreLastConfirmedAsync());
            if (result is null)
            {
                _notifier.Info("Notfall-Hotkey", "Es gibt noch keine bestätigte Konfiguration. Mit Win+P lässt sich die Anzeige jederzeit umschalten.");
            }
            else
            {
                _notifier.Info("Letzte bestätigte Konfiguration wiederhergestellt", Join(result.Messages, "Alles wie zuletzt bestätigt."));
            }
        }
        catch (Exception ex) when (ex is DisplayApiException or IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Notfall-Wiederherstellung fehlgeschlagen", ex);
            _notifier.Error("Notfall-Wiederherstellung fehlgeschlagen", $"{ex.Message}\nMit Win+P lässt sich die Anzeige umschalten.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>At startup: undo a change that was never confirmed because the app ended during the countdown.</summary>
    public async Task RecoverAsync()
    {
        try
        {
            var messages = await Task.Run(() => _services.Applier.RecoverPendingAsync());
            if (messages is not null)
            {
                AppLog.Info("Unbestätigten Wechsel nach Neustart der App zurückgesetzt");
                _notifier.Info("Unbestätigter Wechsel zurückgesetzt", "Die App wurde während des Countdowns beendet. Der vorherige Zustand ist wiederhergestellt.");
            }
        }
        catch (Exception ex) when (ex is DisplayApiException or IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Wiederherstellung beim Start fehlgeschlagen", ex);
        }
    }

    /// <summary>Called by the crash handler: revert synchronously if a change is still unconfirmed.</summary>
    public void RevertAfterCrash()
    {
        try
        {
            _countdown?.Abandon();
            _services.Applier.RecoverPendingAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            AppLog.Error("Zurücksetzen nach Absturz fehlgeschlagen", ex);
        }
    }

    private async Task ApplyCoreAsync(Profile profile)
    {
        AppLog.Info($"Wende Profil \"{profile.Name}\" an");
        var result = await Task.Run(() => _services.Applier.ApplyAsync(profile));

        if (result.Outcome == ApplyOutcome.NeedsAssignment)
        {
            var resolved = AssignmentDialog.Resolve(profile, result.Ambiguous);
            if (resolved is not null)
            {
                _services.Library.Save(resolved);
                await ApplyCoreAsync(resolved);
            }

            return;
        }

        if (result.Outcome == ApplyOutcome.Failed)
        {
            AppLog.Info($"Profil \"{profile.Name}\" fehlgeschlagen: {string.Join(" | ", result.Messages)}");
            if (result.Revert is not null)
            {
                await Task.Run(() => _services.Applier.RevertAsync(result.Revert));
            }

            _notifier.Error($"„{profile.Name}“ nicht angewendet", Join(result.Messages, "Unbekannter Fehler."));
            return;
        }

        var keep = await AskToKeepAsync(profile.Name, result.Messages);
        if (keep)
        {
            await Task.Run(_services.Applier.Confirm);
            AppLog.Info($"Profil \"{profile.Name}\" behalten ({result.Outcome})");
            var title = result.Outcome == ApplyOutcome.Applied ? $"„{profile.Name}“ ist aktiv" : $"„{profile.Name}“ teilweise angewendet";
            _notifier.Info(title, Join(result.Messages, ProfileDescription.Short(profile)));
        }
        else
        {
            var messages = await Task.Run(() => _services.Applier.RevertAsync(result.Revert!));
            AppLog.Info($"Profil \"{profile.Name}\" zurückgesetzt");
            _notifier.Info("Zurückgesetzt", Join(messages, "Der vorherige Zustand ist wiederhergestellt."));
        }
    }

    private async Task<bool> AskToKeepAsync(string profileName, IReadOnlyList<string> messages)
    {
        HotkeyGesture.TryParse(Settings.EmergencyHotkey, out var hotkey);
        _countdown = new CountdownWindow(profileName, messages, TimeSpan.FromSeconds(Settings.CountdownSeconds), hotkey?.ToString());
        try
        {
            _countdown.Show();
            _countdown.Activate();
            return await _countdown.Result;
        }
        finally
        {
            _countdown = null;
        }
    }

    private static string Join(IReadOnlyList<string> messages, string fallback) =>
        messages.Count == 0 ? fallback : string.Join(Environment.NewLine, messages);
}
