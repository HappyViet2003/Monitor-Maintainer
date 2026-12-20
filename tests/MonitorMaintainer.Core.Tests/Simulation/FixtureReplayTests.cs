using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Simulation;

public class FixtureReplayTests
{
    [Fact]
    public void Real_fixture_yields_three_monitors_sorted_active_first_by_position()
    {
        var hardware = HardwareFixtures.CreateHardware();

        var inventory = new DisplayEnumerator(hardware, hardware).Enumerate();

        inventory.Monitors.Select(m => m.Name).ShouldBe(["Q27G2SG4", "LG ULTRAGEAR", "LG TV SSCR2"]);
        inventory.Active.Count().ShouldBe(2);
        inventory.Monitors[1].Position.ShouldBe(new DesktopPosition(2560, 0));
        inventory.Monitors[2].SupportedModes.ShouldBeEmpty();
        inventory.Monitors[2].Hdr.IsKnown.ShouldBeFalse();
    }

    [Fact]
    public void Json_roundtrip_keeps_all_data()
    {
        var fixture = HardwareFixtures.Load(HardwareFixtures.Rtx2080AocLgTv);

        var copy = HardwareFixture.FromJson(fixture.ToJson());

        copy.Paths.ShouldBe(fixture.Paths);
        copy.Targets.Count.ShouldBe(fixture.Targets.Count);
        copy.Sources.Count.ShouldBe(fixture.Sources.Count);
        copy.InactiveMonitorModes.Single().SupportedModes.Count.ShouldBe(fixture.InactiveMonitorModes.Single().SupportedModes.Count);
    }

    [Fact]
    public void Shipped_fixture_is_sanitized()
    {
        var fixture = HardwareFixtures.Load(HardwareFixtures.Rtx2080AocLgTv);

        fixture.Targets.Where(t => t.Name is not null)
            .ShouldAllBe(t => t.Name!.DevicePath.Length == 0 || t.Name.DevicePath.Contains("#0&00000000&0&"));
        fixture.Paths.ShouldAllBe(p => p.SourceAdapter.HighPart == 0 && p.SourceAdapter.LowPart < 16);
    }

    [Fact]
    public void Unknown_fixture_name_is_rejected()
    {
        Should.Throw<ArgumentException>(() => HardwareFixtures.Load("gibt-es-nicht"));
        Should.Throw<ArgumentException>(() => HardwareFixtures.Load(" "));
        HardwareFixtures.Names.ShouldContain(HardwareFixtures.Rtx2080AocLgTv);
    }
}
