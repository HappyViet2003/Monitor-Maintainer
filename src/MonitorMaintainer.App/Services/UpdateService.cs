using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Abstractions;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Windows.Threading;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Updates;

namespace MonitorMaintainer.App.Services;

/// <summary>
/// Connects the <see cref="UpdateMonitor"/> with the UI: marshals its events to the UI thread, shows the dialog
/// or a notification, and after installing starts the new EXE and ends this one.
/// </summary>
internal sealed class UpdateService : IUpdateActions, IDisposable
{
    /// <summary>Environment variable that pretends an older installed version, to try the update against a real release.</summary>
    public const string PretendVersionVariable = "MM_PRETEND_VERSION";

    private static readonly TimeSpan BusyRetry = TimeSpan.FromSeconds(2);

    private readonly HttpClient _http;
    private readonly GitHubReleaseSource _source;
    private readonly UpdatePackage _package;
    private readonly UpdateMonitor _monitor;
    private readonly AppController _controller;
    private readonly TrayController _tray;
    private readonly Dispatcher _dispatcher;
    private readonly Func<bool> _isWindowVisible;
    private readonly Action _exit;
    private UpdateWindow? _window;
    private UpdateViewModel? _viewModel;

    public UpdateService(AppServices services, AppController controller, TrayController tray, Dispatcher dispatcher, Func<bool> isWindowVisible, Action exit)
    {
        _controller = controller;
        _tray = tray;
        _dispatcher = dispatcher;
        _isWindowVisible = isWindowVisible;
        _exit = exit;
        Current = ReleaseVersion.TryParse(Environment.GetEnvironmentVariable(PretendVersionVariable))
            ?? ReleaseVersion.FromAssemblyVersion(typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0, 0));
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        _source = new GitHubReleaseSource(_http);
        _package = new UpdatePackage(_http, new FileSystem(), services.Paths.UpdatesDirectory, Environment.ProcessPath, Current);
        _monitor = new UpdateMonitor(
            _source,
            _package,
            Current,
            TimeProvider.System,
            () => services.Settings,
            settings => _dispatcher.Invoke(() =>
            {
                services.Settings = settings;
                try
                {
                    services.SettingsStore.Save(settings);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AppLog.Error("Update-Einstellung nicht gespeichert", ex);
                }
            }));
        _monitor.Changed += (_, _) => _dispatcher.BeginInvoke(() => Changed?.Invoke(this, EventArgs.Empty));
        _monitor.Announced += (_, e) => _dispatcher.BeginInvoke(() => Announce(e));
    }

    public event EventHandler? Changed;

    public ReleaseVersion Current { get; }

    public UpdateState State => _monitor.State;

    public ReleaseInfo? Latest => _monitor.Latest;

    public bool IsOffered => _monitor.IsOffered;

    public bool CanInstall => _monitor.CanInstall;

    public int Progress => _monitor.Progress;

    public string? Error => _monitor.Error;

    /// <summary>Shared by the main window and the dialog.</summary>
    public UpdateViewModel ViewModel => _viewModel ??= new UpdateViewModel(this);

    /// <summary>Removes the previous EXE and old downloads, then starts the schedule.</summary>
    public void Start()
    {
        _package.CleanUp();
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        _monitor.Start();
        AppLog.Info($"Update-Prüfung aktiv (installiert: {Current}, eigene EXE ersetzbar: {CanInstall})");
    }

    public Task<UpdateCheckResult> CheckAsync() => _monitor.CheckAsync(UpdateCheckReason.Manual);

    public async Task InstallAsync()
    {
        if (_controller.IsBusy)
        {
            _tray.Info("Update wartet", "Bitte erst den laufenden Profilwechsel abschließen, dann erneut auf „Aktualisieren“ klicken.");
            return;
        }

        if (await _monitor.InstallAsync() is not { } release)
        {
            AppLog.Info($"Update fehlgeschlagen: {Error}");
            return;
        }

        AppLog.Info($"Update auf {release.Version} installiert, starte neu");
        Restart();
    }

    public void Skip()
    {
        if (Latest is { } latest)
        {
            AppLog.Info($"Version {latest.Version} wird übersprungen");
        }

        _monitor.Skip();
    }

    public void OpenDownload() => OpenUrl(Latest?.ExeUrl ?? _source.DirectDownloadUrl);

    public void ShowDialog()
    {
        if (_window is not null)
        {
            _window.Activate();
            return;
        }

        _window = new UpdateWindow(ViewModel);
        _window.Closed += (_, _) => _window = null;
        _window.Show();
        _window.Activate();
    }

    public void Dispose()
    {
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
        _monitor.Dispose();
        _http.Dispose();
    }

    private void Announce(UpdateAnnouncedEventArgs e)
    {
        AppLog.Info($"Neue Version {e.Release.Version} gefunden ({e.Kind})");
        if (e.Kind == UpdateAnnouncement.Dialog)
        {
            ShowDialogWhenIdle();
        }
        else
        {
            _tray.Info(
                $"Update v{e.Release.Version} verfügbar",
                "Zum Installieren hier klicken oder im Tray-Menü „Update installieren…“ wählen.",
                ShowDialog);
        }
    }

    /// <summary>Never on top of the safety countdown: wait until the profile switch is done.</summary>
    private void ShowDialogWhenIdle()
    {
        if (!_controller.IsBusy)
        {
            ShowDialog();
            return;
        }

        var timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = BusyRetry };
        timer.Tick += (_, _) =>
        {
            if (!_controller.IsBusy)
            {
                timer.Stop();
                ShowDialog();
            }
        };
        timer.Start();
    }

    private void Restart()
    {
        var exe = Environment.ProcessPath!;
        var start = new ProcessStartInfo(exe) { UseShellExecute = false };
        start.ArgumentList.Add("--updated-from");
        start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        if (!_isWindowVisible())
        {
            start.ArgumentList.Add("--autostart");
        }

        try
        {
            Process.Start(start)?.Dispose();
        }
        catch (Win32Exception ex)
        {
            AppLog.Error("Neustart nach dem Update fehlgeschlagen", ex);
            _tray.Error("Neustart fehlgeschlagen", "Die neue Version ist installiert. Bitte Monitor Maintainer beenden und neu starten.");
            return;
        }

        _window?.Close();
        _exit();
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
        {
            _monitor.NetworkAvailable();
        }
    }

    private static void OpenUrl(Uri url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception ex)
        {
            AppLog.Error("Browser nicht startbar", ex);
        }
    }
}
