using MonitorMaintainer.App.Services;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.Core.Updates;
using NSubstitute;

namespace MonitorMaintainer.App.Tests.ViewModels;

public class UpdateViewModelTests
{
    private readonly IUpdateActions _actions = Substitute.For<IUpdateActions>();
    private readonly UpdateViewModel _vm;

    public UpdateViewModelTests()
    {
        _actions.Current.Returns(new ReleaseVersion(0, 1, 1));
        _actions.CanInstall.Returns(true);
        _vm = new UpdateViewModel(_actions);
    }

    [Fact]
    public void Shows_the_installed_version_and_no_offer_before_a_check()
    {
        _vm.CurrentVersionText.ShouldBe("Installiert: v0.1.1");
        _vm.IsOffered.ShouldBeFalse();
        _vm.OfferTitle.ShouldBeEmpty();
        _vm.Status.ShouldBe("Die App sucht beim Start und danach stündlich nach neuen Versionen.");
        _vm.Headline.ShouldBe("Du hast die aktuellste Version (v0.1.1).");
        _vm.Notes.ShouldBe("Verbesserungen und Fehlerbehebungen.");
        _vm.InstallCommand.CanExecute(null).ShouldBeFalse();
        _vm.CheckCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public void Offers_a_found_release_with_its_notes()
    {
        Found("0.2.0", "• Updates in der App");

        _vm.IsOffered.ShouldBeTrue();
        _vm.OfferTitle.ShouldBe("Update auf v0.2.0 verfügbar");
        _vm.Headline.ShouldBe("Version v0.2.0 ist da (installiert: v0.1.1). Deine Profile und Einstellungen bleiben beim Update erhalten.");
        _vm.Notes.ShouldBe("• Updates in der App");
        _vm.Status.ShouldBe("Neue Version v0.2.0 verfügbar.");
        _vm.InstallText.ShouldBe("Jetzt aktualisieren & neu starten");
        _vm.InstallCommand.CanExecute(null).ShouldBeTrue();
        _vm.HasError.ShouldBeFalse();
        _vm.Error.ShouldBeNull();
    }

    [Fact]
    public void Notifies_the_view_when_the_state_changes()
    {
        var changed = new List<string?>();
        _vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var commandChanged = 0;
        _vm.InstallCommand.CanExecuteChanged += (_, _) => commandChanged++;

        Found("0.2.0");

        changed.ShouldContain(string.Empty);
        commandChanged.ShouldBe(1);
    }

    [Theory]
    [InlineData(UpdateState.Checking, null, "Prüfe GitHub auf eine neue Version…")]
    [InlineData(UpdateState.UpToDate, null, "Du hast die aktuellste Version (v0.1.1).")]
    [InlineData(UpdateState.Failed, "GitHub ist gerade nicht erreichbar (z. B. offline).", "Update-Server gerade nicht erreichbar: GitHub ist gerade nicht erreichbar (z. B. offline). Neuer Versuch in 5 Minuten.")]
    [InlineData(UpdateState.InstallFailed, "Datei gesperrt", "Update fehlgeschlagen: Datei gesperrt")]
    public void Describes_each_state(UpdateState state, string? error, string status)
    {
        _actions.State.Returns(state);
        _actions.Error.Returns(error);

        _vm.Status.ShouldBe(status);
    }

    [Fact]
    public void A_failed_later_check_keeps_the_offer_and_says_so()
    {
        Found("0.2.0");
        _actions.Error.Returns("offline");

        _vm.Status.ShouldBe("Neue Version v0.2.0 verfügbar. Letzte Prüfung fehlgeschlagen: offline");
    }

    [Fact]
    public void Shows_download_progress_and_blocks_buttons()
    {
        Found("0.2.0");
        _actions.State.Returns(UpdateState.Downloading);
        _actions.Progress.Returns(42);

        _vm.IsBusy.ShouldBeTrue();
        _vm.IsDownloading.ShouldBeTrue();
        _vm.IsInstalling.ShouldBeFalse();
        _vm.Progress.ShouldBe(42);
        _vm.ProgressText.ShouldBe("Lade Update… 42 %");
        _vm.Status.ShouldBe("Lade Update… 42 %");
        _vm.CheckCommand.CanExecute(null).ShouldBeFalse();
        _vm.InstallCommand.CanExecute(null).ShouldBeFalse();

        _actions.State.Returns(UpdateState.Installing);
        _vm.IsInstalling.ShouldBeTrue();
        _vm.ProgressText.ShouldBe("Installiere und starte neu…");
    }

    [Fact]
    public void A_failed_installation_offers_a_retry()
    {
        Found("0.2.0");
        _actions.State.Returns(UpdateState.InstallFailed);
        _actions.Error.Returns("Die Prüfsumme stimmt nicht.");

        _vm.HasError.ShouldBeTrue();
        _vm.Error.ShouldBe("⚠ Die Prüfsumme stimmt nicht.");
        _vm.InstallText.ShouldBe("Erneut versuchen");
        _vm.InstallCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task Installs_in_place()
    {
        Found("0.2.0");

        await _vm.InstallCommand.ExecuteAsync(null);

        await _actions.Received(1).InstallAsync();
        _actions.DidNotReceive().OpenDownload();
    }

    [Fact]
    public async Task Without_a_replaceable_exe_the_update_is_a_download()
    {
        Found("0.2.0");
        _actions.CanInstall.Returns(false);

        _vm.InstallText.ShouldBe("Neue Version herunterladen");
        await _vm.InstallCommand.ExecuteAsync(null);

        _actions.Received(1).OpenDownload();
        await _actions.DidNotReceive().InstallAsync();
    }

    [Fact]
    public async Task Checking_by_hand_opens_the_dialog_only_for_a_new_version()
    {
        _actions.CheckAsync().Returns(UpdateCheckResult.UpToDate());
        await _vm.CheckCommand.ExecuteAsync(null);
        _actions.DidNotReceive().ShowDialog();

        _actions.CheckAsync().Returns(UpdateCheckResult.Failed("offline"));
        await _vm.CheckCommand.ExecuteAsync(null);
        _actions.DidNotReceive().ShowDialog();

        _actions.CheckAsync().Returns(UpdateCheckResult.Available(Release("0.2.0", string.Empty)));
        await _vm.CheckCommand.ExecuteAsync(null);
        _actions.Received(1).ShowDialog();
    }

    [Fact]
    public void Skip_hides_the_version_and_closes_the_dialog()
    {
        var closed = 0;
        _vm.CloseRequested += (_, _) => closed++;

        _vm.SkipCommand.Execute(null);

        _actions.Received(1).Skip();
        closed.ShouldBe(1);
    }

    [Fact]
    public void Download_and_details_are_forwarded()
    {
        _vm.DownloadCommand.Execute(null);
        _vm.ShowDetailsCommand.Execute(null);

        _actions.Received(1).OpenDownload();
        _actions.Received(1).ShowDialog();
    }

    [Fact]
    public void Requires_actions() => Should.Throw<ArgumentNullException>(() => new UpdateViewModel(null!));

    private void Found(string version, string notes = "")
    {
        _actions.Latest.Returns(Release(version, notes));
        _actions.State.Returns(UpdateState.Available);
        _actions.IsOffered.Returns(true);
        _actions.Changed += Raise.Event();
    }

    private static ReleaseInfo Release(string version, string notes) => new(
        ReleaseVersion.TryParse(version)!,
        "v" + version,
        "Monitor-Maintainer v" + version,
        notes,
        new Uri($"https://github.com/x/v{version}/Monitor-Maintainer.exe"),
        new Uri($"https://github.com/x/v{version}/Monitor-Maintainer.exe.sha256"),
        new Uri($"https://github.com/x/v{version}"));
}
