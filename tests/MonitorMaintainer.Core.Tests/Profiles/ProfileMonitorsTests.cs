using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;

namespace MonitorMaintainer.Core.Tests.Profiles;

public class ProfileMonitorsTests
{
    private readonly Sim _sim = new();

    [Fact]
    public void Resolves_connected_monitors_and_drops_unknown_ones()
    {
        var unknown = new ProfileDisplay(new MonitorRef(@"\\?\DISPLAY#XYZ0001#1", "XYZ0001", "Fremd"), 800, 600, 60, 0, 0, false);
        var profile = _sim.ProfileOf("LG ULTRAGEAR", "LG TV SSCR2") with { };
        profile = profile with { Displays = [.. profile.Displays, unknown] };

        var resolved = ProfileMonitors.Resolve(profile, _sim.Inventory);

        resolved.Select(r => r.Monitor.Name).ShouldBe(["LG ULTRAGEAR", "LG TV SSCR2"]);
        resolved[0].Display.ShouldBe(profile.Displays[0]);
    }

    [Fact]
    public void Leaves_out_identical_monitors_that_cannot_be_told_apart()
    {
        _sim.Hardware.AddIdenticalMonitor("LG ULTRAGEAR");
        var profile = _sim.ProfileOf("Q27G2SG4");
        var lg = Sim.DisplayOf(_sim.Inventory.Monitors.First(m => m.Name == "LG ULTRAGEAR"));
        profile = profile with { Displays = [.. profile.Displays, lg with { Monitor = lg.Monitor with { DevicePath = "anderer-anschluss" } }] };

        ProfileMonitors.Resolve(profile, _sim.Inventory).Select(r => r.Monitor.Name).ShouldBe(["Q27G2SG4"]);
    }

    [Fact]
    public void Updates_only_the_given_monitor()
    {
        var profile = _sim.ProfileOf("Q27G2SG4", "LG ULTRAGEAR");

        var updated = ProfileMonitors.Update(profile, profile.Displays[1].Monitor, d => d with { ScalePercent = 150 });

        updated.Displays.Select(d => d.ScalePercent).ShouldBe([null, 150]);
    }

    [Fact]
    public void Finds_the_source_of_active_monitors_only()
    {
        ProfileMonitors.SourceOf(_sim.Hardware, _sim.Monitor("Q27G2SG4")).ShouldNotBeNull();
        ProfileMonitors.SourceOf(_sim.Hardware, _sim.Monitor("LG TV SSCR2")).ShouldBeNull();
    }

    [Fact]
    public void Requires_arguments()
    {
        var profile = _sim.ProfileOf("Q27G2SG4");
        Should.Throw<ArgumentNullException>(() => ProfileMonitors.Resolve(null!, _sim.Inventory));
        Should.Throw<ArgumentNullException>(() => ProfileMonitors.Resolve(profile, null!));
        Should.Throw<ArgumentNullException>(() => ProfileMonitors.Update(null!, profile.Displays[0].Monitor, d => d));
        Should.Throw<ArgumentNullException>(() => ProfileMonitors.Update(profile, profile.Displays[0].Monitor, null!));
        Should.Throw<ArgumentNullException>(() => ProfileMonitors.SourceOf(null!, _sim.Monitor("Q27G2SG4")));
        Should.Throw<ArgumentNullException>(() => ProfileMonitors.SourceOf(_sim.Hardware, null!));
    }
}
