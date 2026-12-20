using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Tests.Support;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Displays;

public class DisplaySetupApplierTests
{
    private readonly SimulatedDisplayHardware _hw = HardwareFixtures.CreateHardware();
    private readonly FakeDisplayApi _fake = new();

    private DisplayInventory Inventory => new DisplayEnumerator(_hw, _hw).Enumerate();

    [Fact]
    public void Requires_arguments()
    {
        Should.Throw<ArgumentNullException>(() => new DisplaySetupApplier(null!, _hw));
        Should.Throw<ArgumentNullException>(() => new DisplaySetupApplier(_hw, null!));
        Should.Throw<ArgumentNullException>(() => new DisplaySetupApplier(_hw, _hw).Apply(null!));
        Should.Throw<ArgumentNullException>(() => new DisplaySetupApplier(_hw, _hw).Restore(null!));
    }

    [Fact]
    public void Tv_only_switches_monitors_off_and_returns_previous_state()
    {
        var applier = new DisplaySetupApplier(_hw, _hw);

        var result = applier.Apply(Only("LG TV SSCR2", 3840, 2160, 120));

        result.Outcome.ShouldBe(ApplyOutcome.Applied);
        result.Messages.ShouldBeEmpty();
        result.Previous.ShouldNotBeNull();
        Inventory.Active.Select(m => m.Name).ShouldBe(["LG TV SSCR2"]);
        Inventory.Primary!.CurrentMode.ShouldBe(new DisplayMode(3840, 2160, 120));

        applier.Restore(result.Previous);
        Inventory.Active.Select(m => m.Name).ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
    }

    [Fact]
    public void Reapplying_the_current_setup_touches_neither_topology_nor_modes()
    {
        var current = DisplaySetup.FromInventory(Inventory);

        var result = new DisplaySetupApplier(_hw, _hw).Apply(current);

        result.Outcome.ShouldBe(ApplyOutcome.Applied);
        result.Previous.ShouldNotBeNull();
        _hw.SetActivePathsCalls.ShouldBe(0);
        _hw.ApplyModesCalls.ShouldBe(0);
    }

    [Fact]
    public void Only_monitors_whose_mode_differs_are_committed()
    {
        _fake.AddMonitor(1, "A", active: true, sourceId: 0).AddMonitor(2, "B", active: true, sourceId: 1, x: 1920);
        _fake.SupportedModes[@"\\.\DISPLAY2"].Add(new RawDisplayMode(1920, 1080, 144, 32, 0, 0, 0));
        var inventory = new DisplayEnumerator(_fake, _fake).Enumerate();
        var setup = SetupOf(inventory, ("A", 0, true), ("B", 1920, false)) is var s
            ? s with { Displays = [s.Displays[0], s.Displays[1] with { RefreshHz = 144 }] }
            : null!;

        new DisplaySetupApplier(_fake, _fake).Apply(setup);

        _fake.ApplyModesCalls.Single().ShouldBe([new ModeChange(@"\\.\DISPLAY2", 1920, 1080, 144, 1920, 0, false)]);
    }

    [Fact]
    public void A_neighbouring_refresh_rate_is_a_different_mode()
    {
        _fake.AddMonitor(1, "A", active: true, sourceId: 0, hz: 59);
        _fake.SupportedModes[@"\\.\DISPLAY1"].Add(new RawDisplayMode(1920, 1080, 60, 32, 0, 0, 0));
        var inventory = new DisplayEnumerator(_fake, _fake).Enumerate();

        new DisplaySetupApplier(_fake, _fake).Apply(SetupOf(inventory, ("A", 0, true)));

        _fake.ApplyModesCalls.Single().Single().RefreshHz.ShouldBe(60);
    }

    [Fact]
    public void Monitor_switched_on_in_the_saved_mode_is_not_committed_again()
    {
        var applier = new DisplaySetupApplier(_hw, _hw);
        var q27 = MonitorRef.From(Inventory.FindByName("Q27G2SG4")!);
        var lg = MonitorRef.From(Inventory.FindByName("LG ULTRAGEAR")!);
        applier.Apply(Only("LG TV SSCR2", 3840, 2160, 120));
        var commitsBefore = _hw.ApplyModesCalls;

        // The simulation switches monitors on at native resolution and 60 Hz, side by side.
        var result = applier.Apply(new DisplaySetup(
        [
            new(q27, 2560, 1440, 60, 0, 0, true),
            new(lg, 1920, 1080, 60, 2560, 0, false),
        ]));

        result.Outcome.ShouldBe(ApplyOutcome.Applied);
        _hw.SetActivePathsCalls.ShouldBe(2);
        _hw.ApplyModesCalls.ShouldBe(commitsBefore);
    }

    [Fact]
    public void Unsupported_mode_of_an_active_monitor_is_rejected_before_any_change()
    {
        var result = new DisplaySetupApplier(_hw, _hw).Apply(Only("LG ULTRAGEAR", 3840, 2160, 240));

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Messages.Single().ShouldBe("„LG ULTRAGEAR“ unterstützt 3840x2160 @ 240 Hz nicht.");
        result.Previous.ShouldBeNull();
        _hw.SetActivePathsCalls.ShouldBe(0);
    }

    [Fact]
    public void Unsupported_mode_of_a_monitor_that_was_off_is_rolled_back()
    {
        var result = new DisplaySetupApplier(_hw, _hw).Apply(Only("LG TV SSCR2", 5120, 2880, 60));

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Messages.ShouldBe(["„LG TV SSCR2“ unterstützt 5120x2880 @ 60 Hz nicht.", "Der vorherige Zustand wurde wiederhergestellt."]);
        Inventory.Active.Select(m => m.Name).ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
    }

    [Fact]
    public void Rejected_topology_is_reported_and_rolled_back()
    {
        _hw.SetPathsErrorCode = 1610;

        var result = new DisplaySetupApplier(_hw, _hw).Apply(Only("LG TV SSCR2", 3840, 2160, 60));

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Messages[0].ShouldBe("Umschalten fehlgeschlagen: SetDisplayConfig ist fehlgeschlagen (Fehlercode 1610).");
        result.Previous.ShouldBeNull();
    }

    [Fact]
    public void Failed_rollback_keeps_the_snapshot_for_a_later_attempt()
    {
        _hw.ApplyModesErrorCode = -1;
        _hw.RestoreErrorCode = 31;

        var result = new DisplaySetupApplier(_hw, _hw).Apply(Only("LG TV SSCR2", 3840, 2160, 120));

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Previous.ShouldNotBeNull();
        result.Messages[1].ShouldStartWith("Der vorherige Zustand konnte nicht wiederhergestellt werden: SetDisplayConfig");

        _hw.RestoreErrorCode = null;
        new DisplaySetupApplier(_hw, _hw).Restore(result.Previous);
        Inventory.Active.Count().ShouldBe(2);
    }

    [Fact]
    public void Missing_monitors_are_skipped()
    {
        var q27 = MonitorRef.From(Inventory.FindByName("Q27G2SG4")!);
        var setup = new DisplaySetup(
        [
            new(q27, 2560, 1440, 144, 0, 0, true),
            new(new MonitorRef("beamer", "XYZ0001", "Beamer"), 1920, 1080, 60, 2560, 0, false),
        ]);

        var result = new DisplaySetupApplier(_hw, _hw).Apply(setup);

        result.Outcome.ShouldBe(ApplyOutcome.PartiallyApplied);
        result.Messages.ShouldBe(["„Beamer“ ist nicht angeschlossen und wurde übersprungen."]);
    }

    [Fact]
    public void Setup_without_any_connected_monitor_fails()
    {
        var result = new DisplaySetupApplier(_hw, _hw).Apply(new DisplaySetup([]));

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Messages.ShouldBe(["Keiner der Bildschirme des Setups ist angeschlossen."]);
    }

    [Fact]
    public void Identical_monitors_need_an_assignment()
    {
        _hw.AddIdenticalMonitor("LG ULTRAGEAR");
        var lg = MonitorRef.From(Inventory.FindByName("LG ULTRAGEAR")!) with { DevicePath = "umgesteckt" };

        var result = new DisplaySetupApplier(_hw, _hw).Apply(new DisplaySetup([new(lg, 1920, 1080, 144, 0, 0, true)]));

        result.Outcome.ShouldBe(ApplyOutcome.NeedsAssignment);
        result.Ambiguous.Single().Candidates.Count.ShouldBe(2);
        result.Messages.Single().ShouldContain("LG ULTRAGEAR");
        _hw.SetActivePathsCalls.ShouldBe(0);
    }

    [Fact]
    public void Gpu_without_enough_sources_fails_without_change()
    {
        _fake.AddMonitor(1, "A", active: true, sourceId: 0).AddMonitor(2, "B", active: false, sourceId: 0);
        var inventory = new DisplayEnumerator(_fake, _fake).Enumerate();

        var result = new DisplaySetupApplier(_fake, _fake).Apply(SetupOf(inventory, ("A", 0, true), ("B", 1920, false)));

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Messages.Single().ShouldBe("Die Grafikkarte kann diese Bildschirme nicht gleichzeitig ansteuern.");
        _fake.SetPathsCalls.ShouldBeEmpty();
    }

    [Fact]
    public void Monitor_that_stays_dark_after_the_topology_change_is_rolled_back()
    {
        _fake.AddMonitor(1, "A", active: true, sourceId: 0).AddMonitor(2, "B", active: false, sourceId: 1);
        var inventory = new DisplayEnumerator(_fake, _fake).Enumerate();

        var result = new DisplaySetupApplier(_fake, _fake).Apply(SetupOf(inventory, ("B", 0, true)));

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Messages.ShouldBe(["„B“ konnte nicht eingeschaltet werden.", "Der vorherige Zustand wurde wiederhergestellt."]);
        _fake.SetPathsCalls.Count.ShouldBe(1);
        _fake.RestoreCalls.ShouldBe(1);
    }

    [Fact]
    public void Read_back_reports_every_deviation()
    {
        _fake.AddMonitor(1, "A", active: true, sourceId: 0)
            .AddMonitor(2, "B", active: true, sourceId: 1, x: 1920)
            .AddMonitor(3, "C", active: true, sourceId: 2, x: 3840);
        _fake.SupportedModes[@"\\.\DISPLAY1"].Add(new RawDisplayMode(1280, 720, 60, 32, 0, 0, 0));
        var inventory = new DisplayEnumerator(_fake, _fake).Enumerate();
        var setup = SetupOf(inventory, ("A", 0, false), ("B", 500, true)) is var s
            ? s with { Displays = [s.Displays[0] with { Width = 1280, Height = 720 }, s.Displays[1]] }
            : null!;

        var result = new DisplaySetupApplier(_fake, _fake).Apply(setup);

        result.Outcome.ShouldBe(ApplyOutcome.PartiallyApplied);
        result.Messages.ShouldBe(
        [
            "„C“ ist noch eingeschaltet.",
            "„A“: 1920x1080 statt 1280x720.",
            "„A“: Position (0, 0) statt (-500, 0).",
            "„B“: Position (1920, 0) statt (0, 0).",
            "„B“ ist nicht der Hauptbildschirm.",
        ]);
        _fake.ApplyModesCalls.Single().Select(c => c.GdiDeviceName).ShouldBe([@"\\.\DISPLAY2", @"\\.\DISPLAY1"]);
    }

    [Fact]
    public void Read_back_reports_monitor_that_went_dark_and_tolerates_one_hz()
    {
        _fake.AddMonitor(1, "A", active: true, sourceId: 0).AddMonitor(2, "B", active: true, sourceId: 1, x: 1920);
        _fake.CurrentModes[@"\\.\DISPLAY1"] = new RawDisplayMode(1920, 1080, 59, 32, 0, 0, 0);
        var inventory = new DisplayEnumerator(_fake, _fake).Enumerate();
        _fake.OnApplyModes = _ =>
        {
            _fake.CurrentModes[@"\\.\DISPLAY1"] = new RawDisplayMode(1920, 1080, 59, 32, 0, 0, 0);
            _fake.Paths[1] = _fake.Paths[1] with { IsActive = false };
        };

        var result = new DisplaySetupApplier(_fake, _fake).Apply(SetupOf(inventory, ("A", 0, true), ("B", 1920, false)));

        result.Messages.ShouldBe(["„B“ ist nicht eingeschaltet."]);
    }

    private DisplaySetup Only(string name, int width, int height, int hz) =>
        new([new(MonitorRef.From(Inventory.FindByName(name)!), width, height, hz, 0, 0, true)]);

    private static DisplaySetup SetupOf(DisplayInventory inventory, params (string Name, int X, bool Primary)[] monitors) =>
        new([.. monitors.Select(m => new DisplaySetupEntry(MonitorRef.From(inventory.FindByName(m.Name)!), 1920, 1080, 60, m.X, 0, m.Primary))]);
}
