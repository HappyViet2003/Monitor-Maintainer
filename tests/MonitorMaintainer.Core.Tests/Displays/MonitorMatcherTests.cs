using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Tests.Support;

namespace MonitorMaintainer.Core.Tests.Displays;

public class MonitorMatcherTests
{
    private readonly FakeDisplayApi _api = new();

    private DisplayInventory Inventory => new DisplayEnumerator(_api, _api).Enumerate();

    [Fact]
    public void Matches_by_device_path_first()
    {
        _api.AddMonitor(1, "Links", active: true, sourceId: 0).AddMonitor(2, "Rechts", active: true, sourceId: 1, x: 1920);
        var inventory = Inventory;

        var match = MonitorMatcher.Match(Setup(Ref(inventory, "Rechts")), inventory);

        match.Assigned.Single().Monitor.Name.ShouldBe("Rechts");
        match.Missing.ShouldBeEmpty();
        match.Ambiguous.ShouldBeEmpty();
    }

    [Fact]
    public void Falls_back_to_unique_edid_id()
    {
        _api.AddMonitor(1, "Links", active: true, sourceId: 0);
        var inventory = Inventory;
        var moved = Ref(inventory, "Links") with { DevicePath = @"\\?\DISPLAY#ANDERER#ANSCHLUSS" };

        MonitorMatcher.Match(Setup(moved), inventory).Assigned.Single().Monitor.Name.ShouldBe("Links");
    }

    [Fact]
    public void Identical_monitors_without_exact_path_are_ambiguous()
    {
        _api.AddMonitor(1, "Gleich", active: true, sourceId: 0).AddMonitor(2, "Gleich", active: true, sourceId: 1, x: 1920);
        _api.Targets[2] = _api.Targets[2]! with { EdidProductCodeId = 1 };
        var inventory = Inventory;
        var unknownPath = Ref(inventory, "Gleich") with { DevicePath = "x" };

        var match = MonitorMatcher.Match(Setup(unknownPath), inventory);

        match.Ambiguous.Single().Candidates.Count.ShouldBe(2);
        match.Assigned.ShouldBeEmpty();
    }

    [Fact]
    public void Exact_path_wins_even_with_identical_twin()
    {
        _api.AddMonitor(1, "Gleich", active: true, sourceId: 0).AddMonitor(2, "Gleich", active: true, sourceId: 1, x: 1920);
        _api.Targets[2] = _api.Targets[2]! with { EdidProductCodeId = 1 };
        var inventory = Inventory;
        var second = MonitorRef.From(inventory.Monitors[1]);

        var match = MonitorMatcher.Match(Setup(second, second with { DevicePath = "x" }), inventory);

        match.Assigned.Select(a => a.Monitor.Identity.DevicePath).ShouldBe([second.DevicePath, inventory.Monitors[0].Identity.DevicePath]);
    }

    [Fact]
    public void Unknown_monitors_and_empty_edid_are_missing()
    {
        _api.AddMonitor(1, "Links", active: true, sourceId: 0);

        var match = MonitorMatcher.Match(Setup(new MonitorRef("x", "", "Ohne EDID"), new MonitorRef("y", "ZZZ9999", "Beamer")), Inventory);

        match.Missing.Select(m => m.Monitor.Name).ShouldBe(["Ohne EDID", "Beamer"]);
    }

    [Fact]
    public void A_monitor_is_never_used_twice()
    {
        _api.AddMonitor(1, "Links", active: true, sourceId: 0);
        var inventory = Inventory;
        var monitor = Ref(inventory, "Links");

        var match = MonitorMatcher.Match(Setup(monitor, monitor), inventory);

        match.Assigned.Count.ShouldBe(1);
        match.Missing.Count.ShouldBe(1);
    }

    [Fact]
    public void Requires_arguments()
    {
        Should.Throw<ArgumentNullException>(() => MonitorMatcher.Match(null!, new DisplayInventory([])));
        Should.Throw<ArgumentNullException>(() => MonitorMatcher.Match(new DisplaySetup([]), null!));
    }

    private static MonitorRef Ref(DisplayInventory inventory, string name) => MonitorRef.From(inventory.FindByName(name)!);

    private static DisplaySetup Setup(params MonitorRef[] monitors) =>
        new([.. monitors.Select((m, i) => new DisplaySetupEntry(m, 1920, 1080, 60, i * 1920, 0, i == 0))]);
}
