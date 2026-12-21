using System.IO;
using System.IO.Abstractions.TestingHelpers;
using MonitorMaintainer.App.Services;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace MonitorMaintainer.App.Tests.ViewModels;

public class MainWindowViewModelCommandTests
{
    private static readonly AppPaths Paths = new(Path.Combine(Path.GetTempPath(), "mm-vm-commands"));
    private static readonly MonitorRef Aoc = new(@"\\?\DISPLAY#AOC2702#1", "AOC2702", "Q27G2SG4");
    private static readonly MonitorRef Tv = new(@"\\?\DISPLAY#GSMC0C0#1", "GSMC0C0", "LG TV SSCR2");
    private static readonly AudioTarget Speakers = new("{spk}", "Lautsprecher");

    private readonly MockFileSystem _fs = new();
    private readonly ProfileLibrary _library;
    private readonly IProfileActions _actions = Substitute.For<IProfileActions>();
    private readonly IAppDialogs _dialogs = Substitute.For<IAppDialogs>();

    public MainWindowViewModelCommandTests()
    {
        _library = new ProfileLibrary(new ProfileStore(Paths, _fs));
        _actions.Settings.Returns(new AppSettings());
        _actions.CaptureCurrent(Arg.Any<string>()).Returns(c => Current(c.Arg<string>()));
    }

    private static Profile Current(string name) => new()
    {
        Name = name,
        Displays = [new ProfileDisplay(Aoc, 2560, 1440, 120, 0, 0, true), new ProfileDisplay(Tv, 3840, 2160, 60, 2560, 0, false)],
        Audio = Speakers,
    };

    private MainWindowViewModel Create(params string[] names)
    {
        foreach (var name in names)
        {
            _library.Save(new Profile { Name = name, Displays = [new ProfileDisplay(Tv, 3840, 2160, 60, 0, 0, true)] });
        }

        return new MainWindowViewModel(Paths, _library, _actions, _dialogs);
    }

    private string[] Names => [.. _library.Profiles.Select(p => p.Name)];

    [Fact]
    public async Task Apply_runs_the_given_or_selected_profile_and_refreshes()
    {
        var vm = Create("Monitore", "TV");
        _actions.FindActive().Returns(_ => _library.Find("TV"));

        await vm.ApplyCommand.ExecuteAsync(vm.Profiles[1]);
        await vm.ApplyCommand.ExecuteAsync(null);

        await _actions.Received(1).ApplyAsync(Arg.Is<Profile>(p => p.Name == "TV"));
        await _actions.Received(1).ApplyAsync(Arg.Is<Profile>(p => p.Name == "Monitore"));
        vm.Status.ShouldBe("2 Profil(e), aktiv: TV");
        vm.Profiles[1].IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Apply_without_profiles_does_nothing()
    {
        var vm = Create();

        await vm.ApplyCommand.ExecuteAsync(null);

        await _actions.DidNotReceiveWithAnyArgs().ApplyAsync(default!);
    }

    [Fact]
    public void Save_current_suggests_a_name_and_selects_the_new_profile()
    {
        var vm = Create("Monitore");
        _dialogs.AskName("Profil speichern", Arg.Any<string>(), "Monitore 2").Returns("Kino");

        vm.SaveCurrentCommand.Execute(null);

        Names.ShouldBe(["Monitore", "Kino"]);
        _library.Find("Kino")!.Audio.ShouldBe(Speakers);
        vm.SelectedProfile!.Name.ShouldBe("Kino");
    }

    [Fact]
    public void Save_current_suggests_the_monitor_name_for_a_single_monitor()
    {
        _actions.CaptureCurrent(Arg.Any<string>()).Returns(c => Current(c.Arg<string>()) with { Displays = [Current("x").Displays[1]] });
        var vm = Create();

        vm.SaveCurrentCommand.Execute(null);

        _dialogs.Received(1).AskName(Arg.Any<string>(), Arg.Any<string>(), "LG TV SSCR2");
    }

    [Fact]
    public void Save_current_asks_before_overwriting_and_can_be_cancelled()
    {
        var vm = Create("TV");
        _dialogs.AskName(default!, default!, default!).ReturnsForAnyArgs("tv");

        vm.SaveCurrentCommand.Execute(null);
        _library.Find("TV")!.Displays.Count.ShouldBe(1);

        _dialogs.Confirm("Profil überschreiben?", Arg.Any<string>()).Returns(true);
        vm.SaveCurrentCommand.Execute(null);
        _library.Find("TV")!.Displays.Count.ShouldBe(2);

        _dialogs.AskName(default!, default!, default!).ReturnsForAnyArgs((string?)null);
        vm.SaveCurrentCommand.Execute(null);
        Names.ShouldBe(["tv"]);
    }

    [Fact]
    public void Unreadable_display_state_shows_an_error_instead_of_saving()
    {
        _actions.CaptureCurrent(Arg.Any<string>()).Throws(new DisplayApiException("QueryDisplayConfig", 5));
        var vm = Create();
        _dialogs.AskName(default!, default!, default!).ReturnsForAnyArgs("Neu");

        vm.SaveCurrentCommand.Execute(null);
        vm.NewProfileCommand.Execute(null);

        _dialogs.Received(1).AskName(Arg.Any<string>(), Arg.Any<string>(), "Profil");
        _dialogs.Received(2).ShowError("Zustand nicht lesbar", Arg.Any<string>());
        _library.Profiles.ShouldBeEmpty();
    }

    [Fact]
    public void New_profile_opens_the_editor_with_the_current_state()
    {
        var vm = Create("Monitore");
        _dialogs.EditProfile(Arg.Any<Profile>(), true, Arg.Any<IReadOnlyCollection<string>>()).Returns(c => c.Arg<Profile>() with { Name = "Kino" });

        vm.NewProfileCommand.Execute(null);

        _dialogs.Received(1).EditProfile(Arg.Is<Profile>(p => p.Name == "Neues Profil" && p.Displays.Count == 2), true, Arg.Is<IReadOnlyCollection<string>>(n => n.SequenceEqual(new[] { "Monitore" })));
        vm.SelectedProfile!.Name.ShouldBe("Kino");
    }

    [Fact]
    public void Cancelled_editor_changes_nothing()
    {
        var vm = Create("TV");

        vm.NewProfileCommand.Execute(null);
        vm.EditCommand.Execute(null);

        Names.ShouldBe(["TV"]);
    }

    [Fact]
    public void Edit_saves_and_renames_the_selected_profile()
    {
        var vm = Create("Monitore", "TV");
        vm.SelectedProfile = vm.Profiles[1];
        _dialogs.EditProfile(Arg.Any<Profile>(), false, Arg.Any<IReadOnlyCollection<string>>())
            .Returns(c => c.Arg<Profile>() with { Name = "Fernseher", Audio = Speakers });

        vm.EditCommand.Execute(null);

        _dialogs.Received(1).EditProfile(Arg.Any<Profile>(), false, Arg.Is<IReadOnlyCollection<string>>(n => n.SequenceEqual(new[] { "Monitore" })));
        Names.ShouldBe(["Monitore", "Fernseher"]);
        _library.Find("Fernseher")!.Audio.ShouldBe(Speakers);
        vm.SelectedProfile!.Name.ShouldBe("Fernseher");
    }

    [Fact]
    public void Edit_keeping_the_name_only_saves()
    {
        var vm = Create("TV");
        _dialogs.EditProfile(Arg.Any<Profile>(), false, Arg.Any<IReadOnlyCollection<string>>()).Returns(c => c.Arg<Profile>() with { Audio = Speakers });

        vm.EditCommand.Execute(null);

        _library.Find("TV")!.Audio.ShouldBe(Speakers);
    }

    [Fact]
    public void Update_from_current_keeps_the_sound_when_none_is_captured()
    {
        var vm = Create("TV");
        _library.Save(_library.Find("TV")! with { Audio = new AudioTarget("{tv}", "TV-Sound") });
        _actions.CaptureCurrent(Arg.Any<string>()).Returns(c => Current(c.Arg<string>()) with { Audio = null });

        vm.UpdateFromCurrentCommand.Execute(null);
        _library.Find("TV")!.Displays.Count.ShouldBe(1);

        _dialogs.Confirm("Profil aktualisieren?", Arg.Any<string>()).Returns(true);
        vm.UpdateFromCurrentCommand.Execute(null);

        _library.Find("TV")!.Displays.Count.ShouldBe(2);
        _library.Find("TV")!.Audio!.Name.ShouldBe("TV-Sound");
    }

    [Fact]
    public void Update_from_current_takes_the_captured_sound()
    {
        var vm = Create("TV");
        _dialogs.Confirm(default!, default!).ReturnsForAnyArgs(true);

        vm.UpdateFromCurrentCommand.Execute(null);

        _library.Find("TV")!.Audio.ShouldBe(Speakers);
    }

    [Fact]
    public void Rename_selects_the_new_name_and_reports_conflicts()
    {
        var vm = Create("Monitore", "TV");
        vm.SelectedProfile = vm.Profiles[1];
        _dialogs.AskName(default!, default!, default!).ReturnsForAnyArgs((string?)null); // Cancel, like the real dialog.

        vm.RenameCommand.Execute(null);
        Names.ShouldBe(["Monitore", "TV"]);

        _dialogs.AskName("Profil umbenennen", "Neuer Name:", "TV").Returns("Fernseher");
        vm.RenameCommand.Execute(null);
        vm.SelectedProfile!.Name.ShouldBe("Fernseher");

        _dialogs.AskName("Profil umbenennen", "Neuer Name:", "Fernseher").Returns("monitore");
        vm.RenameCommand.Execute(null);
        _dialogs.Received(1).ShowError("Umbenennen nicht möglich", "Ein Profil \"monitore\" gibt es schon.");
    }

    [Fact]
    public void Delete_needs_a_confirmation()
    {
        var vm = Create("Monitore", "TV");

        vm.DeleteCommand.Execute(null);
        Names.ShouldBe(["Monitore", "TV"]);

        _dialogs.Confirm("Profil löschen?", "„Monitore“ wirklich löschen?").Returns(true);
        vm.DeleteCommand.Execute(null);
        Names.ShouldBe(["TV"]);
        vm.SelectedProfile!.Name.ShouldBe("TV");
    }

    [Fact]
    public void Move_up_and_down_keep_the_selection()
    {
        var vm = Create("Monitore", "TV", "Kino");
        vm.SelectedProfile = vm.Profiles[2];

        vm.MoveUpCommand.Execute(null);
        Names.ShouldBe(["Monitore", "Kino", "TV"]);
        vm.MoveDownCommand.Execute(null);
        Names.ShouldBe(["Monitore", "TV", "Kino"]);
        vm.SelectedProfile!.Name.ShouldBe("Kino");
    }

    [Fact]
    public void Commands_without_selection_do_nothing()
    {
        var vm = Create();
        vm.HasSelection.ShouldBeFalse();

        vm.EditCommand.Execute(null);
        vm.UpdateFromCurrentCommand.Execute(null);
        vm.RenameCommand.Execute(null);
        vm.DeleteCommand.Execute(null);
        vm.MoveUpCommand.Execute(null);

        _dialogs.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void Settings_are_saved_rounded_and_reported()
    {
        var saved = new AppSettings();
        _actions.Settings.Returns(_ => saved);
        _actions.SaveSettings(Arg.Any<AppSettings>()).Returns(c =>
        {
            saved = c.Arg<AppSettings>().Normalized();
            return null;
        });
        var vm = Create();

        vm.CountdownSeconds = 20.4;
        vm.AudioTimeoutSeconds = 300;
        vm.EmergencyHotkey = "Ctrl+Alt+F9";
        vm.SaveSettingsCommand.Execute(null);

        vm.CountdownSeconds.ShouldBe(20);
        vm.AudioTimeoutSeconds.ShouldBe(120);
        vm.EmergencyHotkey.ShouldBe("Ctrl+Alt+F9");
        vm.SettingsMessage.ShouldBe("Einstellungen gespeichert.");
    }

    [Fact]
    public void Hotkey_errors_are_shown_with_the_settings()
    {
        _actions.SaveSettings(Arg.Any<AppSettings>()).Returns("Der Hotkey ist schon belegt.");
        var vm = Create();

        vm.SaveSettingsCommand.Execute(null);

        vm.SettingsMessage.ShouldBe("Der Hotkey ist schon belegt.");
    }

    [Fact]
    public void Autostart_and_busy_state_come_from_the_actions()
    {
        _actions.AutostartAvailable.Returns(true);
        var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.AutostartAvailable.ShouldBeTrue();
        vm.AutostartEnabled = true;
        _actions.Received().AutostartEnabled = true;
        _ = vm.AutostartEnabled;
        _ = _actions.Received().AutostartEnabled;

        _actions.IsBusy.Returns(true);
        _actions.BusyChanged += Raise.Event();
        vm.IsBusy.ShouldBeTrue();
        changed.ShouldContain(nameof(MainWindowViewModel.AutostartEnabled));
        changed.ShouldContain(nameof(MainWindowViewModel.IsBusy));
    }

    [Fact]
    public void Unreadable_display_state_marks_no_profile_and_warnings_are_shown()
    {
        _actions.FindActive().Throws(new DisplayApiException("QueryDisplayConfig", 5));
        var vm = Create("TV");

        vm.Status.ShouldBe("1 Profil(e)");
        vm.Profiles.Single().IsActive.ShouldBeFalse();

        _fs.File.WriteAllText(Paths.ProfilesFile, "kaputt");
        _library.Load();
        vm.Status.ShouldStartWith("Die Profil-Datei war beschädigt");
    }

    [Fact]
    public void Profile_items_describe_their_profile()
    {
        var item = new ProfileItemViewModel(Current("Monitore"), isActive: true);

        item.Name.ShouldBe("Monitore");
        item.IsActive.ShouldBeTrue();
        item.Summary.ShouldBe("Q27G2SG4 + LG TV SSCR2 · Lautsprecher");
        item.Details.Count.ShouldBe(3);
        item.Audio.ShouldBe("Lautsprecher");
        item.Displays.Select(d => d.Name).ShouldBe(["Q27G2SG4", "LG TV SSCR2"]);
        item.CopyText.ShouldBe(string.Join(Environment.NewLine, ["Monitore", .. item.Details]));
        new ProfileItemViewModel(Current("x") with { Audio = null }, isActive: false).Audio.ShouldBe("unverändert");
        Should.Throw<ArgumentNullException>(() => new ProfileItemViewModel(null!, isActive: false));
    }

    [Fact]
    public void Profile_items_place_their_monitors_in_the_layout_preview()
    {
        var item = new ProfileItemViewModel(Current("Monitore"), isActive: false);

        // 6400 x 2160 desktop into 540 x 170 with 10 px margin: the height limits (150 / 2160).
        const double scale = 150d / 2160;
        var (aoc, tv) = (item.Displays[0], item.Displays[1]);
        aoc.CanvasLeft.ShouldBe(10, 1e-9);
        aoc.CanvasTop.ShouldBe(10, 1e-9);
        aoc.CanvasWidth.ShouldBe(2560 * scale, 1e-9);
        aoc.CanvasHeight.ShouldBe(1440 * scale, 1e-9);
        tv.CanvasLeft.ShouldBe(10 + (2560 * scale), 1e-9);
        tv.CanvasWidth.ShouldBe(3840 * scale, 1e-9);
        (tv.CanvasLeft + tv.CanvasWidth).ShouldBeLessThanOrEqualTo(ProfileItemViewModel.PreviewWidth);
    }

    [Fact]
    public void Copy_puts_the_selected_profile_on_the_clipboard()
    {
        var vm = Create("TV");
        _dialogs.CopyText(Arg.Any<string>()).Returns(true, false);

        vm.CopyDetailsCommand.Execute(null);
        _dialogs.Received(1).CopyText(vm.Profiles[0].CopyText);
        vm.Status.ShouldBe("„TV“ in die Zwischenablage kopiert.");

        vm.CopyDetailsCommand.Execute(null);
        vm.Status.ShouldStartWith("Die Zwischenablage ist gerade belegt");
    }

    [Fact]
    public void Copy_without_selection_does_nothing()
    {
        var vm = Create();

        vm.CopyDetailsCommand.Execute(null);

        _dialogs.DidNotReceiveWithAnyArgs().CopyText(default!);
    }
}
