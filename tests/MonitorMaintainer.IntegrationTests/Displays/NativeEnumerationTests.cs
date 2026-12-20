using System.IO.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Native.Displays;

namespace MonitorMaintainer.IntegrationTests.Displays;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class NativeEnumerationTests
{
    private readonly CcdDisplayConfigApi _config = new();
    private readonly GdiDisplayModeApi _modes = new();

    [Fact]
    public void Real_monitors_are_enumerated_with_identity_and_mode()
    {
        NativeHardware.RequireActiveDisplay(_config);

        var inventory = new DisplayEnumerator(_config, _modes).Enumerate();

        inventory.Active.ShouldNotBeEmpty();
        inventory.Primary.ShouldNotBeNull();
        foreach (var monitor in inventory.Active)
        {
            monitor.Identity.DevicePath.ShouldStartWith(@"\\?\DISPLAY#");
            monitor.Identity.EdidId.Length.ShouldBe(7);
            monitor.CurrentMode.ShouldNotBeNull();
            monitor.SupportedModes.ShouldContain(monitor.CurrentMode!);
        }
    }

    [Fact]
    public void Device_paths_are_stable_between_queries()
    {
        NativeHardware.RequireActiveDisplay(_config);

        var first = new DisplayEnumerator(_config, _modes).Enumerate().Monitors.Select(m => m.Identity.DevicePath);
        var second = new DisplayEnumerator(_config, _modes).Enumerate().Monitors.Select(m => m.Identity.DevicePath);

        second.ShouldBe(first);
    }

    [Fact]
    public void Capability_check_reports_topology_available()
    {
        NativeHardware.RequireActiveDisplay(_config);

        new CapabilityChecker(_config, _modes).Check().IsAvailable(Capability.DisplayTopology).ShouldBeTrue();
    }

    [Fact]
    public void Diag_command_runs_against_real_hardware()
    {
        NativeHardware.RequireActiveDisplay(_config);
        var output = new StringWriter();

        var rc = new CliCommands(_config, _modes, new FileSystem()).Run(CommandLineOptions.Parse(["--diag"]), output, TextWriter.Null);

        rc.ShouldBe(CliCommands.Success);
        output.ToString().ShouldContain("Bildschirm-Topologie: verfügbar");
    }

    [Fact]
    public void Export_of_real_hardware_can_be_replayed_in_the_simulation()
    {
        NativeHardware.RequireActiveDisplay(_config);
        var real = new DisplayEnumerator(_config, _modes).Enumerate();

        var fixture = HardwareFixture.FromJson(HardwareFixtureRecorder.Sanitize(HardwareFixtureRecorder.Record(_config, _modes)).ToJson());
        var simulated = new Simulation.SimulatedDisplayHardware(fixture);
        var replayed = new DisplayEnumerator(simulated, simulated).Enumerate();

        replayed.Monitors.Select(m => (m.Name, m.Identity.EdidId, m.IsActive, m.CurrentMode))
            .ShouldBe(real.Monitors.Select(m => (m.Name, m.Identity.EdidId, m.IsActive, m.CurrentMode)));
    }
}
