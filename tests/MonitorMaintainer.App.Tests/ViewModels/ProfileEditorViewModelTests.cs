using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.App.Tests.ViewModels;

public class ProfileEditorViewModelTests
{
    private static readonly AudioEndpoint[] Outputs =
    [
        new("{spk}", "Lautsprecher"),
        new("{aoc}", "AOC Sound"),
        new("{tv-1}", "TV Sound", IsActive: false),
        new("{tv-2}", "TV Sound", IsActive: false),
        new("{aoc-alt}", "AOC Sound", IsActive: false),
    ];

    private readonly DisplayInventory _inventory;
    private readonly List<Profile> _tested = [];

    public ProfileEditorViewModelTests()
    {
        var hw = HardwareFixtures.CreateHardware();
        _inventory = new DisplayEnumerator(hw, hw).Enumerate();
    }

    private ProfileEditorContext Context(params string[] otherNames) => new(
        _inventory,
        m => m.SupportedModes.Count > 0 ? m.SupportedModes : null,
        Outputs,
        otherNames,
        p =>
        {
            _tested.Add(p);
            return Task.CompletedTask;
        });

    private Profile Current => new()
    {
        Name = "Monitore",
        Displays =
        [
            .. _inventory.Active.Select(m => new ProfileDisplay(MonitorRef.From(m), m.CurrentMode!.Width, m.CurrentMode.Height, m.CurrentMode.RefreshHz, m.Position!.Value.X, m.Position.Value.Y, m.IsPrimary)),
        ],
    };

    private ProfileEditorViewModel Editor(Profile? start = null, bool isNew = false, params string[] otherNames) =>
        new(start ?? Current, isNew, Context(otherNames));

    private static EditorMonitorViewModel M(ProfileEditorViewModel vm, string name) => vm.Monitors.Single(m => m.Name == name);

    [Fact]
    public void Shows_every_connected_monitor_with_its_state()
    {
        var vm = Editor();

        vm.Title.ShouldBe("Profil „Monitore“ bearbeiten");
        vm.Monitors.Select(m => (m.Name, m.IsEnabled, m.State)).ShouldBe(
        [
            ("Q27G2SG4", true, "gerade an"),
            ("LG ULTRAGEAR", true, "gerade an"),
            ("LG TV SSCR2", false, "gerade aus"),
        ]);
        M(vm, "LG ULTRAGEAR").X.ShouldBe(2560);
        M(vm, "Q27G2SG4").IsPrimary.ShouldBeTrue();
        Editor(isNew: true).Title.ShouldBe("Neues Profil");
    }

    [Fact]
    public void Builds_the_tv_profile_with_the_tv_as_primary()
    {
        var vm = Editor(isNew: true);
        vm.Name = " TV ";

        M(vm, "LG TV SSCR2").IsEnabled = true;
        M(vm, "Q27G2SG4").IsEnabled = false;
        M(vm, "LG ULTRAGEAR").IsEnabled = false;
        M(vm, "LG TV SSCR2").SelectedResolution = "3840x2160";
        M(vm, "LG TV SSCR2").SelectedRefresh = 120;

        var (profile, problems) = vm.Build();

        problems.ShouldBeEmpty();
        profile!.Name.ShouldBe("TV");
        var tv = profile.Displays.ShouldHaveSingleItem();
        tv.Monitor.Name.ShouldBe("LG TV SSCR2");
        (tv.Width, tv.Height, tv.RefreshHz, tv.X, tv.Y, tv.IsPrimary).ShouldBe((3840, 2160, 120, 0, 0, true));
        profile.Audio.ShouldBeNull();
    }

    [Fact]
    public void Switched_on_monitor_is_placed_to_the_right()
    {
        var vm = Editor();

        M(vm, "LG TV SSCR2").IsEnabled = true;

        M(vm, "LG TV SSCR2").X.ShouldBe(2560 + 1920);
        M(vm, "LG TV SSCR2").Y.ShouldBe(0);
        M(vm, "LG TV SSCR2").CanvasWidth.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Exactly_one_switched_on_monitor_is_primary()
    {
        var vm = Editor();

        M(vm, "LG ULTRAGEAR").IsPrimary = true;
        M(vm, "Q27G2SG4").IsPrimary.ShouldBeFalse();

        M(vm, "LG TV SSCR2").IsPrimary = true;
        M(vm, "LG TV SSCR2").IsEnabled.ShouldBeTrue();
        M(vm, "LG ULTRAGEAR").IsPrimary.ShouldBeFalse();

        M(vm, "LG TV SSCR2").IsEnabled = false;
        M(vm, "LG TV SSCR2").IsPrimary.ShouldBeFalse();
        M(vm, "Q27G2SG4").IsPrimary.ShouldBeTrue();
    }

    [Fact]
    public void Primary_is_added_when_the_profile_has_none()
    {
        var start = Current with { Displays = [.. Current.Displays.Select(d => d with { IsPrimary = false })] };
        var vm = Editor(start);

        vm.Build().Profile!.Displays[0].IsPrimary.ShouldBeTrue();
    }

    [Fact]
    public void Reports_every_problem_instead_of_saving()
    {
        var vm = Editor(otherNames: "TV");
        var closed = new List<bool>();
        vm.CloseRequested += (_, saved) => closed.Add(saved);

        vm.Name = " ";
        foreach (var monitor in vm.Monitors)
        {
            monitor.IsEnabled = false;
        }

        vm.SaveCommand.Execute(null);

        vm.Error.ShouldBe($"Bitte einen Namen eingeben.{Environment.NewLine}Mindestens ein Bildschirm muss eingeschaltet sein.");
        vm.Result.ShouldBeNull();
        closed.ShouldBeEmpty();

        vm.Name = "tv";
        M(vm, "Q27G2SG4").IsEnabled = true;
        vm.Build().Problems.ShouldBe(["Ein anderes Profil heißt schon „tv“."]);
    }

    [Fact]
    public void Overlapping_monitors_are_refused()
    {
        var vm = Editor();

        M(vm, "LG ULTRAGEAR").X = 1000;

        vm.Build().Problems.ShouldBe(["„Q27G2SG4“ und „LG ULTRAGEAR“ überlappen sich."]);
    }

    [Fact]
    public void Save_and_cancel_close_the_editor()
    {
        var vm = Editor();
        var closed = new List<bool>();
        vm.CloseRequested += (_, saved) => closed.Add(saved);

        vm.SaveCommand.Execute(null);
        vm.CancelCommand.Execute(null);

        closed.ShouldBe([true, false]);
        vm.Result!.Displays.Select(d => d.Monitor.Name).ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
    }

    [Fact]
    public async Task Test_applies_the_built_profile_or_shows_the_problems()
    {
        var vm = Editor();
        var testing = new List<bool>();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.IsTesting))
            {
                testing.Add(vm.IsTesting);
            }
        };

        await vm.TestCommand.ExecuteAsync(null);
        _tested.ShouldHaveSingleItem().Name.ShouldBe("Monitore");
        testing.ShouldBe([true, false]);
        vm.Error.ShouldBeNull();

        vm.Name = string.Empty;
        await vm.TestCommand.ExecuteAsync(null);
        _tested.Count.ShouldBe(1);
        vm.Error.ShouldBe("Bitte einen Namen eingeben.");
    }

    [Fact]
    public void Sound_choices_list_connected_then_disconnected_devices_once()
    {
        var vm = Editor();

        vm.AudioChoices.Select(c => c.Label).ShouldBe(["Unverändert lassen", "AOC Sound", "Lautsprecher", "TV Sound (gerade nicht verbunden)"]);
        vm.SelectedAudio.Value.ShouldBeNull();
        vm.AudioChoices[3].ToString().ShouldBe("TV Sound (gerade nicht verbunden)");
    }

    [Fact]
    public void Stored_sound_is_selected_by_id_then_by_name_or_kept_when_missing()
    {
        Editor(Current with { Audio = new AudioTarget("{tv-1}", "TV Sound") }).SelectedAudio.Value!.EndpointId.ShouldBe("{tv-1}");
        Editor(Current with { Audio = new AudioTarget("{neu}", "Lautsprecher") }).SelectedAudio.Value!.EndpointId.ShouldBe("{spk}");

        var missing = Editor(Current with { Audio = new AudioTarget("{usb}", "USB-Kopfhörer") });
        missing.AudioChoices[^1].Label.ShouldBe("USB-Kopfhörer (nicht gefunden)");
        missing.SelectedAudio.ShouldBe(missing.AudioChoices[^1]);
        missing.SelectedAudio = missing.AudioChoices[2];
        missing.Build().Profile!.Audio.ShouldBe(new AudioTarget("{spk}", "Lautsprecher"));
    }

    [Fact]
    public void Monitors_of_the_profile_that_are_not_connected_stay_visible()
    {
        var beamer = new ProfileDisplay(new MonitorRef(@"\\?\DISPLAY#BEAM001#1", "BEAM001", "Beamer"), 1920, 1080, 60, 2560, 0, false);
        var vm = Editor(Current with { Displays = [.. Current.Displays.Take(1), beamer] });

        var monitor = M(vm, "Beamer");
        monitor.State.ShouldBe("nicht angeschlossen");
        monitor.IsEnabled.ShouldBeTrue();
        monitor.Resolutions.ShouldBe(["1920x1080"]);
        vm.Build().Profile!.Displays.Select(d => d.Monitor.Name).ShouldBe(["Q27G2SG4", "Beamer"]);
    }

    [Fact]
    public void Dragging_snaps_to_the_neighbour_and_arrange_puts_monitors_in_a_row()
    {
        var vm = Editor();
        var lg = M(vm, "LG ULTRAGEAR");

        lg.CanvasLeft += 3; // A few pixels off: snaps back to the edge of the AOC.
        lg.CanvasTop += 2;
        vm.CommitDrag(lg);
        (lg.X, lg.Y).ShouldBe((2560, 0));

        lg.X = 9000;
        lg.Y = 700;
        vm.ArrangeInRowCommand.Execute(null);
        (lg.X, lg.Y).ShouldBe((2560, 0));
    }

    [Fact]
    public void Canvas_stays_put_without_switched_on_monitors()
    {
        var vm = Editor();
        var left = M(vm, "Q27G2SG4").CanvasLeft;
        foreach (var monitor in vm.Monitors)
        {
            monitor.IsEnabled = false;
        }

        vm.UpdateCanvas();

        M(vm, "Q27G2SG4").CanvasLeft.ShouldBe(left);
    }

    [Fact]
    public void Requires_arguments()
    {
        Should.Throw<ArgumentNullException>(() => new ProfileEditorViewModel(null!, false, Context()));
        Should.Throw<ArgumentNullException>(() => new ProfileEditorViewModel(Current, false, null!));
        Should.Throw<ArgumentNullException>(() => Editor().CommitDrag(null!));
    }
}
