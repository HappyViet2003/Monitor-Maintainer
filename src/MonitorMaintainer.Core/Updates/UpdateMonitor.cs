using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Updates;

public enum UpdateState
{
    NotChecked,
    Checking,
    UpToDate,
    Available,
    Failed,
    Downloading,
    Installing,
    InstallFailed,
}

public enum UpdateCheckReason
{
    Start,
    Interval,
    Retry,
    Network,
    Manual,
}

/// <summary>How a newly found release is shown: a dialog for a find at startup, otherwise a quiet notification.</summary>
public enum UpdateAnnouncement
{
    Dialog,
    Notification,
}

public sealed class UpdateAnnouncedEventArgs(ReleaseInfo release, UpdateAnnouncement kind) : EventArgs
{
    public ReleaseInfo Release { get; } = release;

    public UpdateAnnouncement Kind { get; } = kind;
}

/// <summary>
/// Looks for new releases shortly after the start, then every hour and 5 minutes after a failure,
/// and installs one on request. Like EasyKitchen: a release found at startup opens the dialog once per version,
/// one found later only notifies once; a skipped version is not offered again unless the user checks by hand.
/// <see cref="Changed"/> and <see cref="Announced"/> may be raised on a timer or thread-pool thread.
/// </summary>
public sealed class UpdateMonitor : IDisposable
{
    public static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

    private readonly IReleaseSource _source;
    private readonly IUpdatePackage _package;
    private readonly TimeProvider _time;
    private readonly Func<AppSettings> _loadSettings;
    private readonly Action<AppSettings> _saveSettings;
    private readonly Lock _lock = new();
    private ITimer? _timer;
    private UpdateCheckReason _nextReason = UpdateCheckReason.Start;
    private Task<UpdateCheckResult>? _running;
    private bool _manualRequested;
    private bool _shownManually;

    public UpdateMonitor(IReleaseSource source, IUpdatePackage package, ReleaseVersion current, TimeProvider time, Func<AppSettings> loadSettings, Action<AppSettings> saveSettings)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(loadSettings);
        ArgumentNullException.ThrowIfNull(saveSettings);
        _source = source;
        _package = package;
        _time = time;
        _loadSettings = loadSettings;
        _saveSettings = saveSettings;
        Current = current;
    }

    public event EventHandler? Changed;

    public event EventHandler<UpdateAnnouncedEventArgs>? Announced;

    public ReleaseVersion Current { get; }

    public UpdateState State { get; private set; } = UpdateState.NotChecked;

    /// <summary>The newer release, if one was found.</summary>
    public ReleaseInfo? Latest { get; private set; }

    /// <summary>Why the last check or installation failed.</summary>
    public string? Error { get; private set; }

    /// <summary>Download progress in percent.</summary>
    public int Progress { get; private set; }

    public DateTimeOffset? LastChecked { get; private set; }

    /// <summary>False when the app does not run from a published EXE; then the update is offered as a browser download.</summary>
    public bool CanInstall => _package.CanInstall;

    /// <summary>True while a newer release should be shown in the window and the tray menu.</summary>
    public bool IsOffered
    {
        get
        {
            lock (_lock)
            {
                return Latest is { } latest
                    && State is UpdateState.Available or UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing or UpdateState.InstallFailed
                    && (_shownManually || !IsSkipped(latest));
            }
        }
    }

    /// <summary>Starts the schedule: first check after <see cref="StartDelay"/>.</summary>
    public void Start()
    {
        lock (_lock)
        {
            _timer ??= _time.CreateTimer(_ => OnTimer(), null, StartDelay, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>The network came back: check at once if the last attempt failed.</summary>
    public void NetworkAvailable()
    {
        if (State == UpdateState.Failed)
        {
            _ = CheckAsync(UpdateCheckReason.Network);
        }
    }

    /// <summary>Asks GitHub now. A check already running is joined instead of starting a second one.</summary>
    public Task<UpdateCheckResult> CheckAsync(UpdateCheckReason reason, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (State is UpdateState.Downloading or UpdateState.Installing)
            {
                return Task.FromResult(UpdateCheckResult.Available(Latest!));
            }

            if (_running is not null)
            {
                _manualRequested |= reason == UpdateCheckReason.Manual;
                return _running;
            }

            _manualRequested = reason == UpdateCheckReason.Manual;
            State = UpdateState.Checking;
            var task = RunCheckAsync(reason, cancellationToken);
            _running = task.IsCompleted ? null : task;
            return task;
        }
    }

    /// <summary>Hides the found version until a newer one appears or the user checks by hand.</summary>
    public void Skip()
    {
        lock (_lock)
        {
            if (Latest is not { } latest)
            {
                return;
            }

            _shownManually = false;
            _saveSettings(_loadSettings() with { SkippedUpdateVersion = latest.Version.ToString() });
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Downloads, verifies and puts the new EXE in place. Returns the installed release (restart next) or <c>null</c> on failure (see <see cref="Error"/>).</summary>
    public async Task<ReleaseInfo?> InstallAsync(CancellationToken cancellationToken = default)
    {
        ReleaseInfo release;
        lock (_lock)
        {
            if (Latest is null || State is UpdateState.Downloading or UpdateState.Installing)
            {
                return null;
            }

            release = Latest;
            State = UpdateState.Downloading;
            Progress = 0;
            Error = null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            var file = await _package.DownloadAsync(release, new ProgressSink(this), cancellationToken).ConfigureAwait(false);
            SetState(UpdateState.Installing);
            _package.Install(file);
            return release;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or OperationCanceledException)
        {
            lock (_lock)
            {
                State = UpdateState.InstallFailed;
                Error = ex switch
                {
                    HttpRequestException => "Der Download ist fehlgeschlagen (z. B. offline).",
                    OperationCanceledException => "Das Update wurde abgebrochen.",
                    _ => ex.Message,
                };
            }

            Changed?.Invoke(this, EventArgs.Empty);
            return null;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    /// <summary>For tests: completes when no check is running (one started by the timer included).</summary>
    internal Task WhenIdle()
    {
        lock (_lock)
        {
            return _running ?? Task.CompletedTask;
        }
    }

    private void OnTimer()
    {
        UpdateCheckReason reason;
        lock (_lock)
        {
            reason = _nextReason;
        }

        _ = CheckAsync(reason);
    }

    private async Task<UpdateCheckResult> RunCheckAsync(UpdateCheckReason reason, CancellationToken cancellationToken)
    {
        Changed?.Invoke(this, EventArgs.Empty);
        UpdateCheckResult result;
        try
        {
            result = await _source.CheckAsync(Current, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = UpdateCheckResult.Failed("Die Prüfung wurde abgebrochen.");
        }

        bool manual;
        UpdateAnnouncement? announce = null;
        lock (_lock)
        {
            _running = null;
            manual = _manualRequested;
            _manualRequested = false;
            LastChecked = _time.GetUtcNow();
            switch (result.Status)
            {
                case var _ when State is UpdateState.Downloading or UpdateState.Installing:
                    break; // The user started the installation while the check ran; leave it alone.
                case UpdateCheckStatus.Available:
                    Latest = result.Release;
                    State = UpdateState.Available;
                    Error = null;
                    _shownManually |= manual;
                    announce = manual ? null : Announcement(result.Release!, reason);
                    break;
                case UpdateCheckStatus.UpToDate:
                    Latest = null;
                    State = UpdateState.UpToDate;
                    Error = null;
                    _shownManually = false;
                    break;
                default:
                    // Keep offering a release found earlier; only report the failure.
                    State = Latest is null ? UpdateState.Failed : UpdateState.Available;
                    Error = result.Error;
                    break;
            }

            var next = result.Status == UpdateCheckStatus.Failed ? RetryDelay : CheckInterval;
            _nextReason = result.Status == UpdateCheckStatus.Failed ? UpdateCheckReason.Retry : UpdateCheckReason.Interval;
            _timer?.Change(next, Timeout.InfiniteTimeSpan);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        if (announce is { } kind)
        {
            Announced?.Invoke(this, new UpdateAnnouncedEventArgs(result.Release!, kind));
        }

        return result;
    }

    /// <summary>Once per version and never for a skipped one; remembers that it was announced.</summary>
    private UpdateAnnouncement? Announcement(ReleaseInfo release, UpdateCheckReason reason)
    {
        var settings = _loadSettings();
        var version = release.Version.ToString();
        if (IsSkipped(release) || string.Equals(settings.NotifiedUpdateVersion, version, StringComparison.Ordinal))
        {
            return null;
        }

        _saveSettings(settings with { NotifiedUpdateVersion = version });
        return reason == UpdateCheckReason.Start ? UpdateAnnouncement.Dialog : UpdateAnnouncement.Notification;
    }

    private bool IsSkipped(ReleaseInfo release) =>
        string.Equals(_loadSettings().SkippedUpdateVersion, release.Version.ToString(), StringComparison.Ordinal);

    private void SetState(UpdateState state)
    {
        lock (_lock)
        {
            State = state;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void ReportProgress(int percent)
    {
        lock (_lock)
        {
            Progress = Math.Clamp(percent, 0, 100);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class ProgressSink(UpdateMonitor monitor) : IProgress<int>
    {
        public void Report(int value) => monitor.ReportProgress(value);
    }
}
