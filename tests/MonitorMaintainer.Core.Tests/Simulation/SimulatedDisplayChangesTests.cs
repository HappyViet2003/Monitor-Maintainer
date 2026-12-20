using System.Text;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Simulation;

public class SimulatedDisplayChangesTests
{
    private readonly SimulatedDisplayHardware _hw = HardwareFixtures.CreateHardware();

    private DisplayInventory Inventory => new DisplayEnumerator(_hw, _hw).Enumerate();

    [Fact]
    public void Activating_a_monitor_uses_its_native_resolution_at_60_hz_right_of_the_others()
    {
        var tv = Inventory.FindByName("LG TV SSCR2")!;
        var keep = _hw.QueryPaths(activeOnly: true).Select(p => new PathSelection(p.SourceAdapter, p.SourceId, p.TargetAdapter, p.TargetId));

        _hw.SetActivePaths([.. keep, new PathSelection(tv.Adapter, 2, tv.Adapter, tv.TargetId)]);

        var after = Inventory.FindByName("LG TV SSCR2")!;
        after.CurrentMode.ShouldBe(new DisplayMode(3840, 2160, 60));
        after.Position.ShouldBe(new DesktopPosition(4480, 0));
        after.GdiDeviceName.ShouldBe(@"\\.\DISPLAY3");
        Inventory.FindByName("Q27G2SG4")!.CurrentMode.ShouldBe(new DisplayMode(2560, 1440, 120));
    }

    [Fact]
    public void Turning_off_the_primary_moves_the_remaining_monitor_to_the_origin()
    {
        var lg = Inventory.FindByName("LG ULTRAGEAR")!;

        _hw.SetActivePaths([new PathSelection(lg.Adapter, 1, lg.Adapter, lg.TargetId)]);

        Inventory.Active.Single().Position.ShouldBe(DesktopPosition.Origin);
        _hw.GetCurrentMode(@"\\.\DISPLAY1").ShouldBeNull();
        _hw.GetSupportedModes(@"\\.\DISPLAY1").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Invalid_topologies_are_rejected(bool duplicateSource)
    {
        var q27 = Inventory.FindByName("Q27G2SG4")!;
        var lg = Inventory.FindByName("LG ULTRAGEAR")!;
        PathSelection[] invalid = duplicateSource
            ? [new(q27.Adapter, 0, q27.Adapter, q27.TargetId), new(lg.Adapter, 0, lg.Adapter, lg.TargetId)]
            : [new(q27.Adapter, 0, q27.Adapter, 37120)]; // nothing plugged in

        Should.Throw<DisplayApiException>(() => _hw.SetActivePaths(invalid)).ErrorCode.ShouldBe(87);
        Should.Throw<DisplayApiException>(() => _hw.SetActivePaths([]));
        Should.Throw<ArgumentNullException>(() => _hw.SetActivePaths(null!));
    }

    [Fact]
    public void Apply_modes_validates_everything_before_changing_anything()
    {
        ModeChange[] changes =
        [
            new(@"\\.\DISPLAY1", 1920, 1080, 60, 0, 0, true),
            new(@"\\.\DISPLAY2", 3840, 2160, 240, 1920, 0, false),
        ];

        Should.Throw<DisplayApiException>(() => _hw.ApplyModes(changes)).ErrorCode.ShouldBe(-2);
        Should.Throw<DisplayApiException>(() => _hw.ApplyModes([new(@"\\.\DISPLAY3", 1920, 1080, 60, 0, 0, true)]));
        Should.Throw<DisplayApiException>(() => _hw.ApplyModes([new(@"\\.\DISPLAY9", 1920, 1080, 60, 0, 0, true)]));
        Should.Throw<ArgumentNullException>(() => _hw.ApplyModes(null!));
        Inventory.FindByName("Q27G2SG4")!.CurrentMode.ShouldBe(new DisplayMode(2560, 1440, 120));
        _hw.ApplyModesCalls.ShouldBe(0);
    }

    [Fact]
    public void Driver_that_ignores_refresh_rates_keeps_the_old_one()
    {
        _hw.IgnoreRefreshRateChanges = true;

        _hw.ApplyModes([new(@"\\.\DISPLAY2", 1920, 1080, 144, 2560, 0, false)]);

        Inventory.FindByName("LG ULTRAGEAR")!.CurrentMode.ShouldBe(new DisplayMode(1920, 1080, 60));
    }

    [Fact]
    public void Positions_without_monitor_at_origin_are_shifted()
    {
        _hw.ApplyModes([new(@"\\.\DISPLAY1", 2560, 1440, 120, 100, 50, false)]);

        Inventory.FindByName("Q27G2SG4")!.Position.ShouldBe(DesktopPosition.Origin);
        Inventory.FindByName("LG ULTRAGEAR")!.Position.ShouldBe(new DesktopPosition(2460, -50));
    }

    [Fact]
    public void Snapshot_restores_topology_and_modes()
    {
        var snapshot = _hw.CaptureConfig();
        var before = Inventory;
        var tv = before.FindByName("LG TV SSCR2")!;
        _hw.SetActivePaths([new PathSelection(tv.Adapter, 0, tv.Adapter, tv.TargetId)]);

        _hw.RestoreConfig(snapshot);

        Inventory.ShouldBeEquivalentTo(before);
        snapshot.Format.ShouldBe(SimulatedDisplayHardware.SnapshotFormat);
    }

    [Fact]
    public void Snapshot_is_invalid_after_a_reboot()
    {
        var snapshot = _hw.CaptureConfig();
        _hw.SimulateReboot();

        Should.Throw<DisplayApiException>(() => _hw.RestoreConfig(snapshot)).ErrorCode.ShouldBe(87);
    }

    [Fact]
    public void Foreign_or_damaged_snapshots_are_rejected()
    {
        Should.Throw<ArgumentException>(() => _hw.RestoreConfig(new RawDisplayConfig("ccd-v1", [1, 2])));
        Should.Throw<ArgumentException>(() => _hw.RestoreConfig(new RawDisplayConfig(SimulatedDisplayHardware.SnapshotFormat, Encoding.UTF8.GetBytes("{kaputt"))));
        Should.Throw<ArgumentException>(() => _hw.RestoreConfig(new RawDisplayConfig(SimulatedDisplayHardware.SnapshotFormat, Encoding.UTF8.GetBytes("null"))));
        Should.Throw<ArgumentNullException>(() => _hw.RestoreConfig(null!));
    }

    [Fact]
    public void Identical_monitor_gets_its_own_connector_and_the_same_modes()
    {
        var path = _hw.AddIdenticalMonitor("lg ultragear");

        var twins = Inventory.Monitors.Where(m => m.Identity.EdidId == "GSM5B73").ToList();
        twins.Count.ShouldBe(2);
        twins[1].Identity.DevicePath.ShouldBe(path);
        twins[1].Identity.DevicePath.ShouldNotBe(twins[0].Identity.DevicePath);

        _hw.SetActivePaths([new PathSelection(twins[1].Adapter, 3, twins[1].Adapter, twins[1].TargetId)]);
        Inventory.FindByDevicePath(path)!.SupportedModes.ShouldContain(new DisplayMode(1920, 1080, 144));
        Should.Throw<ArgumentException>(() => _hw.AddIdenticalMonitor("Gibt es nicht"));
    }

    [Fact]
    public void Monitor_without_known_modes_starts_with_a_fallback_mode()
    {
        var fixture = HardwareFixtures.Load(HardwareFixtures.Rtx2080AocLgTv) with { InactiveMonitorModes = [] };
        var hw = new SimulatedDisplayHardware(fixture);
        var tv = new DisplayEnumerator(hw, hw).Enumerate().FindByName("LG TV SSCR2")!;

        hw.SetActivePaths([new PathSelection(tv.Adapter, 0, tv.Adapter, tv.TargetId)]);

        hw.GetCurrentMode(@"\\.\DISPLAY1").ShouldBe(new RawDisplayMode(1024, 768, 60, 32, 0, 0, 0));
    }

    [Fact]
    public void Restore_error_is_injectable()
    {
        _hw.RestoreErrorCode = 5;

        Should.Throw<DisplayApiException>(() => _hw.RestoreConfig(_hw.CaptureConfig())).ErrorCode.ShouldBe(5);
        HardwareFixture.CurrentSchemaVersion.ShouldBe(1);
    }
}
