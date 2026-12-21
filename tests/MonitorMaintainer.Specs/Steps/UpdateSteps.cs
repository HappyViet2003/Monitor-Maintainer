using System.IO.Abstractions.TestingHelpers;
using System.Net;
using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Updates;
using MonitorMaintainer.Tests.Shared;
using Reqnroll;

namespace MonitorMaintainer.Specs.Steps;

[Binding]
public sealed class UpdateSteps : IDisposable
{
    private const string Exe = @"C:\Users\x\AppData\Local\Programs\Monitor-Maintainer\Monitor-Maintainer.exe";
    private const string UpdatesDir = @"C:\Users\x\AppData\Roaming\Monitor-Maintainer\updates";
    private const string OldExe = "bisherige Version";

    private readonly FakeHttp _http = new();
    private readonly HttpClient _client;
    private readonly MockFileSystem _files = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.Zero));
    private readonly List<UpdateAnnouncedEventArgs> _announced = [];
    private ReleaseVersion _installed = new(0, 1, 0);
    private AppSettings _settings = new();
    private UpdateMonitor? _monitor;
    private byte[]? _published;

    public UpdateSteps()
    {
        _client = new HttpClient(_http);
        _files.AddFile(Exe, new MockFileData(OldExe));
    }

    private UpdateMonitor Monitor => _monitor ?? throw new InvalidOperationException("Die App läuft nicht.");

    public void Dispose()
    {
        _monitor?.Dispose();
        _client.Dispose();
    }

    [Given("installiert ist Version {string}")]
    public void GivenInstalled(string version) => _installed = ReleaseVersion.TryParse(version)!;

    [Given("auf GitHub ist noch kein Release veröffentlicht")]
    public static void GivenNoRelease()
    {
        // FakeHttp answers 404 for unknown URLs, like GitHub without releases.
    }

    [Given("auf GitHub ist Version {string} veröffentlicht")]
    [When("auf GitHub Version {string} veröffentlicht wird")]
    public void GivenPublished(string version) => _published = FakeReleases.Publish(_http, version);

    [Given("auf GitHub ist Version {string} mit den Notizen {string} veröffentlicht")]
    public void GivenPublishedWithNotes(string version, string notes) => _published = FakeReleases.Publish(_http, version, notes);

    [Given("auf GitHub ist Version {string} mit falscher Prüfsumme veröffentlicht")]
    public void GivenWrongChecksum(string version)
    {
        _published = FakeReleases.Publish(_http, version);
        _http.Respond(FakeReleases.ShaUrl(version), HttpStatusCode.OK, new string('0', 64) + "  Monitor-Maintainer.exe");
    }

    [Given("das Internet ist weg")]
    public void GivenOffline() => _http.Offline = true;

    [When("die App startet und {int} Sekunden vergehen")]
    public async Task WhenAppStarts(int seconds)
    {
        _monitor = new UpdateMonitor(
            new GitHubReleaseSource(_client),
            new UpdatePackage(_client, _files, UpdatesDir, Exe, _installed),
            _installed,
            _time,
            () => _settings,
            s => _settings = s);
        _monitor.Announced += (_, e) => _announced.Add(e);
        _monitor.Start();
        await AdvanceAsync(TimeSpan.FromSeconds(seconds));
    }

    [When("die App neu startet und {int} Sekunden vergehen")]
    public async Task WhenAppRestarts(int seconds)
    {
        _monitor?.Dispose();
        _announced.Clear();
        await WhenAppStarts(seconds);
    }

    [When("{int} Stunde vergeht")]
    public Task WhenHoursPass(int hours) => AdvanceAsync(TimeSpan.FromHours(hours));

    [When("das Internet wieder da ist und {int} Minuten vergehen")]
    public Task WhenBackOnline(int minutes)
    {
        _http.Offline = false;
        return AdvanceAsync(TimeSpan.FromMinutes(minutes));
    }

    [When("ich auf {string} klicke")]
    public async Task WhenClick(string button)
    {
        button.ShouldBe("Jetzt aktualisieren");
        await Monitor.InstallAsync();
    }

    [When("ich {string} wähle")]
    public void WhenChoose(string button)
    {
        button.ShouldBe("Version überspringen");
        Monitor.Skip();
    }

    [When("ich nach Updates suche")]
    public async Task WhenCheckByHand() => await Monitor.CheckAsync(UpdateCheckReason.Manual);

    [Then("öffnet sich der Update-Dialog für {string} mit den Notizen {string}")]
    public void ThenDialog(string version, string notes)
    {
        var announced = _announced.ShouldHaveSingleItem();
        announced.Kind.ShouldBe(UpdateAnnouncement.Dialog);
        announced.Release.Version.ToString().ShouldBe(version);
        announced.Release.Notes.ShouldBe(notes);
    }

    [Then("erscheint eine Benachrichtigung für {string}")]
    public void ThenNotification(string version)
    {
        var announced = _announced.ShouldHaveSingleItem();
        announced.Kind.ShouldBe(UpdateAnnouncement.Notification);
        announced.Release.Version.ToString().ShouldBe(version);
    }

    [Then("es öffnet sich kein Dialog")]
    public void ThenNoDialog() => _announced.ShouldNotContain(a => a.Kind == UpdateAnnouncement.Dialog);

    [Then("das Update wird im Fenster und im Tray angeboten")]
    [Then("wird das Update im Fenster und im Tray angeboten")]
    public void ThenOffered() => Monitor.IsOffered.ShouldBeTrue();

    [Then("(es )wird kein Update angeboten")]
    public void ThenNotOffered() => Monitor.IsOffered.ShouldBeFalse();

    [Then("zeigt die App {string}")]
    public void ThenShowsError(string message) => Monitor.Error.ShouldBe(message);

    [Then("liegt Version {string} an der Stelle der EXE")]
    public void ThenNewExe(string version)
    {
        Monitor.State.ShouldBe(UpdateState.Installing);
        _files.File.ReadAllBytes(Exe).ShouldBe(_published);
        Monitor.Latest!.Version.ToString().ShouldBe(version);
    }

    [Then("die bisherige EXE liegt als {string} daneben")]
    public void ThenOldKept(string suffix) => _files.File.ReadAllText(Exe + suffix).ShouldBe(OldExe);

    private async Task AdvanceAsync(TimeSpan time)
    {
        _time.Advance(time);
        await Monitor.WhenIdle();
    }

    [Then("die EXE ist unverändert")]
    public void ThenUnchanged()
    {
        _files.File.ReadAllText(Exe).ShouldBe(OldExe);
        _files.File.Exists(Exe + ".old").ShouldBeFalse();
        Monitor.State.ShouldBe(UpdateState.InstallFailed);
    }
}
