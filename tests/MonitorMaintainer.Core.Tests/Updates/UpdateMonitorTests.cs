using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Updates;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace MonitorMaintainer.Core.Tests.Updates;

public sealed class UpdateMonitorTests : IDisposable
{
    private static readonly ReleaseVersion Installed = new(0, 1, 1);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero));
    private readonly IReleaseSource _source = Substitute.For<IReleaseSource>();
    private readonly IUpdatePackage _package = Substitute.For<IUpdatePackage>();
    private readonly List<UpdateAnnouncedEventArgs> _announced = [];
    private readonly UpdateMonitor _monitor;
    private AppSettings _settings = new();
    private int _changes;

    public UpdateMonitorTests()
    {
        UpToDate();
        _monitor = new UpdateMonitor(_source, _package, Installed, _time, () => _settings, s => _settings = s);
        _monitor.Changed += (_, _) => _changes++;
        _monitor.Announced += (_, e) => _announced.Add(e);
    }

    public void Dispose() => _monitor.Dispose();

    [Fact]
    public void Checks_shortly_after_the_start_and_then_every_hour()
    {
        _monitor.Start();
        _monitor.Start(); // A second call keeps the schedule.
        _monitor.State.ShouldBe(UpdateState.NotChecked);

        _time.Advance(UpdateMonitor.StartDelay - TimeSpan.FromSeconds(1));
        _source.ReceivedCalls().ShouldBeEmpty();

        _time.Advance(TimeSpan.FromSeconds(1));
        _source.Received(1).CheckAsync(Installed, Arg.Any<CancellationToken>());
        _monitor.State.ShouldBe(UpdateState.UpToDate);
        _monitor.LastChecked.ShouldBe(_time.GetUtcNow());

        _time.Advance(UpdateMonitor.CheckInterval - TimeSpan.FromSeconds(1));
        _source.ReceivedCalls().Count().ShouldBe(1);
        _time.Advance(TimeSpan.FromSeconds(1));
        _source.ReceivedCalls().Count().ShouldBe(2);
    }

    [Fact]
    public void A_release_found_at_the_start_opens_the_dialog_once_per_version()
    {
        Publish("0.2.0");
        _monitor.Start();

        _time.Advance(UpdateMonitor.StartDelay);

        _monitor.State.ShouldBe(UpdateState.Available);
        _monitor.Latest!.Version.ToString().ShouldBe("0.2.0");
        _monitor.IsOffered.ShouldBeTrue();
        var announced = _announced.ShouldHaveSingleItem();
        announced.Kind.ShouldBe(UpdateAnnouncement.Dialog);
        announced.Release.ShouldBe(_monitor.Latest);
        _settings.NotifiedUpdateVersion.ShouldBe("0.2.0");

        _time.Advance(UpdateMonitor.CheckInterval);
        _announced.Count.ShouldBe(1);
        _monitor.IsOffered.ShouldBeTrue();
    }

    [Fact]
    public void A_release_found_later_only_notifies()
    {
        _settings = _settings with { NotifiedUpdateVersion = "0.2.0" };
        Publish("0.2.0");
        _monitor.Start();
        _time.Advance(UpdateMonitor.StartDelay);
        _announced.ShouldBeEmpty(); // Announced before the restart.
        _monitor.IsOffered.ShouldBeTrue();

        Publish("0.3.0");
        _time.Advance(UpdateMonitor.CheckInterval);

        _announced.ShouldHaveSingleItem().Kind.ShouldBe(UpdateAnnouncement.Notification);
        _monitor.Latest!.Version.ToString().ShouldBe("0.3.0");
    }

    [Fact]
    public void A_failure_is_retried_after_five_minutes()
    {
        _source.CheckAsync(default!, Ct).ReturnsForAnyArgs(UpdateCheckResult.Failed("offline"));
        _monitor.Start();
        _time.Advance(UpdateMonitor.StartDelay);

        _monitor.State.ShouldBe(UpdateState.Failed);
        _monitor.Error.ShouldBe("offline");
        _monitor.IsOffered.ShouldBeFalse();

        Publish("0.2.0");
        _time.Advance(UpdateMonitor.RetryDelay - TimeSpan.FromSeconds(1));
        _monitor.State.ShouldBe(UpdateState.Failed);
        _time.Advance(TimeSpan.FromSeconds(1));

        _monitor.State.ShouldBe(UpdateState.Available);
        _monitor.Error.ShouldBeNull();
        _announced.ShouldHaveSingleItem().Kind.ShouldBe(UpdateAnnouncement.Notification);
    }

    [Fact]
    public async Task A_failure_keeps_offering_a_release_found_before()
    {
        Publish("0.2.0");
        await _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);
        _source.CheckAsync(default!, Ct).ReturnsForAnyArgs(UpdateCheckResult.Failed("offline"));

        await _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);

        _monitor.State.ShouldBe(UpdateState.Available);
        _monitor.Error.ShouldBe("offline");
        _monitor.IsOffered.ShouldBeTrue();
    }

    [Fact]
    public async Task Checks_again_when_the_network_returns_after_a_failure()
    {
        _monitor.NetworkAvailable();
        _source.ReceivedCalls().ShouldBeEmpty();

        _source.CheckAsync(default!, Ct).ReturnsForAnyArgs(UpdateCheckResult.Failed("offline"));
        await _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);
        Publish("0.2.0");

        _monitor.NetworkAvailable();

        _monitor.State.ShouldBe(UpdateState.Available);
        _source.ReceivedCalls().Count().ShouldBe(2);
    }

    [Fact]
    public async Task A_newer_check_without_release_clears_the_offer()
    {
        Publish("0.2.0");
        await _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);
        UpToDate();

        await _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);

        _monitor.Latest.ShouldBeNull();
        _monitor.IsOffered.ShouldBeFalse();
    }

    [Fact]
    public async Task A_skipped_version_is_not_offered_until_checked_by_hand()
    {
        Publish("0.2.0");
        await _monitor.CheckAsync(UpdateCheckReason.Start, Ct);

        _monitor.Skip();

        _settings.SkippedUpdateVersion.ShouldBe("0.2.0");
        _monitor.IsOffered.ShouldBeFalse();
        _announced.Count.ShouldBe(1);

        await _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);
        _monitor.IsOffered.ShouldBeFalse();
        _announced.Count.ShouldBe(1);

        var manual = await _monitor.CheckAsync(UpdateCheckReason.Manual, Ct);
        manual.Status.ShouldBe(UpdateCheckStatus.Available);
        _monitor.IsOffered.ShouldBeTrue();
        _announced.Count.ShouldBe(1); // By hand the caller shows the dialog itself.
    }

    [Fact]
    public void Skipping_without_a_release_does_nothing()
    {
        _monitor.Skip();

        _settings.SkippedUpdateVersion.ShouldBeNull();
        _changes.ShouldBe(0);
    }

    [Fact]
    public async Task A_running_check_is_joined()
    {
        var pending = new TaskCompletionSource<UpdateCheckResult>();
        _source.CheckAsync(default!, Ct).ReturnsForAnyArgs(pending.Task);

        var automatic = _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);
        var manual = _monitor.CheckAsync(UpdateCheckReason.Manual, Ct);
        _monitor.State.ShouldBe(UpdateState.Checking);
        pending.SetResult(UpdateCheckResult.Available(Release("0.2.0")));
        await Task.WhenAll(automatic, manual);

        _source.ReceivedCalls().Count().ShouldBe(1);
        _announced.ShouldBeEmpty(); // The manual request joined, so nobody is notified twice.
        _monitor.IsOffered.ShouldBeTrue();

        await _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);
        _source.ReceivedCalls().Count().ShouldBe(2);
    }

    [Fact]
    public async Task A_cancelled_check_counts_as_failure()
    {
        _source.CheckAsync(default!, Ct).ThrowsAsyncForAnyArgs(new OperationCanceledException());

        var result = await _monitor.CheckAsync(UpdateCheckReason.Manual, Ct);

        result.Error.ShouldBe("Die Prüfung wurde abgebrochen.");
        _monitor.State.ShouldBe(UpdateState.Failed);
    }

    [Fact]
    public async Task Installs_with_progress()
    {
        Publish("0.2.0");
        await _monitor.CheckAsync(UpdateCheckReason.Manual, Ct);
        var states = new List<UpdateState>();
        _monitor.Changed += (_, _) => states.Add(_monitor.State);
        _package.DownloadAsync(default!, default, Ct).ReturnsForAnyArgs(c =>
        {
            c.Arg<IProgress<int>>().Report(50);
            _monitor.Progress.ShouldBe(50);
            c.Arg<IProgress<int>>().Report(150);
            return @"C:\updates\neu.exe";
        });

        var installed = await _monitor.InstallAsync(Ct);

        installed.ShouldBe(_monitor.Latest);
        _package.Received(1).Install(@"C:\updates\neu.exe");
        _monitor.State.ShouldBe(UpdateState.Installing);
        _monitor.Progress.ShouldBe(100);
        states.ShouldBe([UpdateState.Downloading, UpdateState.Downloading, UpdateState.Downloading, UpdateState.Installing]);
    }

    [Theory]
    [InlineData("http", "Der Download ist fehlgeschlagen (z. B. offline).")]
    [InlineData("cancel", "Das Update wurde abgebrochen.")]
    [InlineData("io", "Datei gesperrt")]
    [InlineData("checksum", "Prüfsumme falsch")]
    public async Task A_failed_installation_can_be_retried(string kind, string message)
    {
        Publish("0.2.0");
        await _monitor.CheckAsync(UpdateCheckReason.Manual, Ct);
        Exception error = kind switch
        {
            "http" => new HttpRequestException("404"),
            "cancel" => new OperationCanceledException(),
            "checksum" => new InvalidDataException("Prüfsumme falsch"),
            _ => new IOException("Datei gesperrt"),
        };
        _package.DownloadAsync(default!, default, Ct).ThrowsAsyncForAnyArgs(error);

        (await _monitor.InstallAsync(Ct)).ShouldBeNull();

        _monitor.State.ShouldBe(UpdateState.InstallFailed);
        _monitor.Error.ShouldBe(message);
        _monitor.IsOffered.ShouldBeTrue();

        _package.DownloadAsync(default!, default, Ct).ReturnsForAnyArgs(@"C:\neu.exe");
        (await _monitor.InstallAsync(Ct)).ShouldNotBeNull();
        _monitor.Error.ShouldBeNull();
    }

    [Fact]
    public async Task Nothing_to_install_without_a_release()
    {
        (await _monitor.InstallAsync(Ct)).ShouldBeNull();
        await _package.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default, Ct);
    }

    [Fact]
    public async Task Checks_wait_while_installing()
    {
        Publish("0.2.0");
        await _monitor.CheckAsync(UpdateCheckReason.Manual, Ct);
        var check = new TaskCompletionSource<UpdateCheckResult>();
        var download = new TaskCompletionSource<string>();
        _source.CheckAsync(default!, Ct).ReturnsForAnyArgs(check.Task);
        _package.DownloadAsync(default!, default, Ct).ReturnsForAnyArgs(download.Task);

        var running = _monitor.CheckAsync(UpdateCheckReason.Interval, Ct);
        var install = _monitor.InstallAsync(Ct);
        (await _monitor.InstallAsync(Ct)).ShouldBeNull(); // Already installing.
        (await _monitor.CheckAsync(UpdateCheckReason.Manual, Ct)).Status.ShouldBe(UpdateCheckStatus.Available);
        check.SetResult(UpdateCheckResult.UpToDate());
        await running;

        _monitor.State.ShouldBe(UpdateState.Downloading);
        _monitor.Latest.ShouldNotBeNull();

        download.SetResult(@"C:\neu.exe");
        (await install).ShouldNotBeNull();
    }

    [Fact]
    public void Stops_checking_when_disposed()
    {
        _monitor.Start();
        _monitor.Dispose();

        _time.Advance(TimeSpan.FromHours(2));

        _source.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void Tells_whether_the_exe_can_be_replaced()
    {
        _package.CanInstall.Returns(true);
        _monitor.CanInstall.ShouldBeTrue();
        _monitor.Current.ShouldBe(Installed);
    }

    [Fact]
    public void Requires_dependencies()
    {
        Should.Throw<ArgumentNullException>(() => new UpdateMonitor(null!, _package, Installed, _time, () => _settings, _ => { }));
        Should.Throw<ArgumentNullException>(() => new UpdateMonitor(_source, null!, Installed, _time, () => _settings, _ => { }));
        Should.Throw<ArgumentNullException>(() => new UpdateMonitor(_source, _package, null!, _time, () => _settings, _ => { }));
        Should.Throw<ArgumentNullException>(() => new UpdateMonitor(_source, _package, Installed, null!, () => _settings, _ => { }));
        Should.Throw<ArgumentNullException>(() => new UpdateMonitor(_source, _package, Installed, _time, null!, _ => { }));
        Should.Throw<ArgumentNullException>(() => new UpdateMonitor(_source, _package, Installed, _time, () => _settings, null!));
    }

    private void UpToDate() => _source.CheckAsync(default!, Ct).ReturnsForAnyArgs(UpdateCheckResult.UpToDate());

    private void Publish(string version) =>
        _source.CheckAsync(default!, Ct).ReturnsForAnyArgs(UpdateCheckResult.Available(Release(version)));

    private static ReleaseInfo Release(string version) => new(
        ReleaseVersion.TryParse(version)!,
        "v" + version,
        "Monitor-Maintainer v" + version,
        "Neu",
        new Uri($"https://github.com/x/v{version}/Monitor-Maintainer.exe"),
        new Uri($"https://github.com/x/v{version}/Monitor-Maintainer.exe.sha256"),
        new Uri($"https://github.com/x/v{version}"));
}
