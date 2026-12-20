using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Native.Displays;

namespace MonitorMaintainer.IntegrationTests.Displays;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class DisplayExtrasReadTests
{
    private readonly CcdDisplayConfigApi _config = new();

    [Fact]
    public void Every_active_monitor_reports_a_scaling_from_the_windows_table()
    {
        NativeHardware.RequireActiveDisplay(_config);
        var inventory = new DisplayEnumerator(_config, new GdiDisplayModeApi()).Enumerate();

        foreach (var monitor in inventory.Active)
        {
            var source = ProfileMonitors.SourceOf(_config, monitor);
            source.ShouldNotBeNull();
            var raw = _config.GetDpiScale(source.Value.Adapter, source.Value.SourceId);
            raw.ShouldNotBeNull($"Skalierung von {monitor.Name}");
            raw.MinRelative.ShouldBeLessThanOrEqualTo(0);
            raw.MaxRelative.ShouldBeGreaterThanOrEqualTo(0);
            var info = DpiScale.Describe(raw);
            DpiScale.Percentages.ShouldContain(info.Current);
            TestContext.Current.SendDiagnosticMessage($"{monitor.Name}: {info}");
        }
    }

    [Fact]
    public void Scaling_step_captures_the_current_scaling_of_each_active_monitor()
    {
        NativeHardware.RequireActiveDisplay(_config);
        var modes = new GdiDisplayModeApi();
        var capture = new ProfileCapture(_config, modes, [new ScalingStep(_config, _config), new HdrStep(_config, _config, TimeProvider.System)]);

        var profile = capture.Capture("Jetzt");

        profile.Displays.ShouldAllBe(d => d.ScalePercent != null);
        TestContext.Current.SendDiagnosticMessage(string.Join(" | ", profile.Displays.Select(ProfileDescription.Describe)));
    }
}
