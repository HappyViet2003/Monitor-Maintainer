using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Displays;

public class DisplaySetupTests
{
    private static readonly MonitorRef A = new(@"\\?\A", "AAA0001", "A");
    private static readonly MonitorRef B = new(@"\\?\B", "BBB0001", "B");

    [Fact]
    public void From_inventory_takes_active_monitors_with_mode_and_position()
    {
        var hw = HardwareFixtures.CreateHardware();
        var inventory = new DisplayEnumerator(hw, hw).Enumerate();

        var setup = DisplaySetup.FromInventory(inventory);

        setup.Displays.Select(d => d.Monitor.Name).ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
        setup.Displays[0].ShouldBe(new DisplaySetupEntry(MonitorRef.From(inventory.Monitors[0]), 2560, 1440, 120, 0, 0, true));
        setup.Displays[1].Position.ShouldBe(new DesktopPosition(2560, 0));
        setup.Displays[1].Mode.ShouldBe(new DisplayMode(1920, 1080, 60));
        setup.Displays[0].Monitor.ToString().ShouldBe("Q27G2SG4");
    }

    [Fact]
    public void Normalize_moves_marked_primary_to_origin()
    {
        var entries = DisplaySetup.NormalizeLayout(
        [
            new(A, 1920, 1080, 60, -1920, 0, false),
            new(B, 1920, 1080, 60, 0, 100, true),
        ]);

        entries[1].Position.ShouldBe(DesktopPosition.Origin);
        entries[0].Position.ShouldBe(new DesktopPosition(-1920, -100));
        entries.Select(e => e.IsPrimary).ShouldBe([false, true]);
    }

    [Fact]
    public void Normalize_without_primary_uses_monitor_at_origin_then_first()
    {
        DisplaySetup.NormalizeLayout([new(A, 1, 1, 60, 10, 0, false), new(B, 1, 1, 60, 0, 0, false)])
            .Select(e => e.IsPrimary).ShouldBe([false, true]);

        var first = DisplaySetup.NormalizeLayout([new(A, 1, 1, 60, 10, 5, false), new(B, 1, 1, 60, 30, 5, false)]);
        first.Select(e => e.IsPrimary).ShouldBe([true, false]);
        first[1].Position.ShouldBe(new DesktopPosition(20, 0));
    }

    [Fact]
    public void Normalize_keeps_only_first_of_several_primaries()
    {
        DisplaySetup.NormalizeLayout([new(A, 1, 1, 60, 0, 0, true), new(B, 1, 1, 60, 1, 0, true)])
            .Select(e => e.IsPrimary).ShouldBe([true, false]);
    }

    [Fact]
    public void Normalize_handles_empty_and_null()
    {
        DisplaySetup.NormalizeLayout([]).ShouldBeEmpty();
        Should.Throw<ArgumentNullException>(() => DisplaySetup.NormalizeLayout(null!));
        Should.Throw<ArgumentNullException>(() => DisplaySetup.FromInventory(null!));
        Should.Throw<ArgumentNullException>(() => MonitorRef.From(null!));
    }
}
