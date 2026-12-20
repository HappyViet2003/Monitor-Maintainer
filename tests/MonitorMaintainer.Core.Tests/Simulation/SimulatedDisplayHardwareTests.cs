using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Simulation;

public class SimulatedDisplayHardwareTests
{
    [Fact]
    public void Requires_fixture() =>
        Should.Throw<ArgumentNullException>(() => new SimulatedDisplayHardware(null!));

    [Fact]
    public void Reboot_changes_adapter_ids_but_keeps_device_paths()
    {
        var hw = HardwareFixtures.CreateHardware();
        var before = hw.QueryPaths(activeOnly: true)[0];
        var pathBefore = hw.GetTargetName(before.TargetAdapter, before.TargetId)!.DevicePath;

        hw.SimulateReboot();
        hw.SimulateReboot();
        var after = hw.QueryPaths(activeOnly: true)[0];

        after.TargetAdapter.ShouldNotBe(before.TargetAdapter);
        hw.GetTargetName(before.TargetAdapter, before.TargetId).ShouldBeNull();
        hw.GetTargetName(after.TargetAdapter, after.TargetId)!.DevicePath.ShouldBe(pathBefore);
        hw.GetSourceGdiName(after.SourceAdapter, after.SourceId).ShouldNotBeNull();
    }

    [Fact]
    public void Query_error_is_injectable()
    {
        var hw = HardwareFixtures.CreateHardware();
        hw.QueryErrorCode = 5;

        Should.Throw<DisplayApiException>(() => hw.QueryPaths(false)).ErrorCode.ShouldBe(5);
    }

    [Fact]
    public void Hdr_info_can_be_hidden()
    {
        var hw = HardwareFixtures.CreateHardware();
        var path = hw.QueryPaths(activeOnly: true)[0];
        hw.GetAdvancedColor(path.TargetAdapter, path.TargetId).ShouldNotBeNull();

        hw.HideAdvancedColor = true;

        hw.GetAdvancedColor(path.TargetAdapter, path.TargetId).ShouldBeNull();
    }

    [Fact]
    public void Gdi_lookup_is_case_insensitive()
    {
        var hw = HardwareFixtures.CreateHardware();

        hw.GetCurrentMode(@"\\.\display1").ShouldNotBeNull();
        hw.Fixture.ShouldNotBeNull();
    }
}
