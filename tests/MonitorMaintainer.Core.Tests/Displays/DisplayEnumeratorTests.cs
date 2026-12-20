using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Tests.Support;

namespace MonitorMaintainer.Core.Tests.Displays;

public class DisplayEnumeratorTests
{
    [Fact]
    public void Requires_apis()
    {
        var api = new FakeDisplayApi();
        Should.Throw<ArgumentNullException>(() => new DisplayEnumerator(null!, api));
        Should.Throw<ArgumentNullException>(() => new DisplayEnumerator(api, null!));
    }

    [Fact]
    public void Disconnected_targets_without_active_path_are_skipped()
    {
        var api = new FakeDisplayApi()
            .AddMonitor(1, "Aktiv", active: true, sourceId: 0)
            .AddMonitor(2, "Abgesteckt", active: false, sourceId: 1, available: false);

        var inventory = new DisplayEnumerator(api, api).Enumerate();

        inventory.Monitors.Select(m => m.Name).ShouldBe(["Aktiv"]);
    }

    [Fact]
    public void Targets_without_name_or_device_path_are_skipped()
    {
        var api = new FakeDisplayApi()
            .AddMonitor(1, "Aktiv", active: true, sourceId: 0)
            .AddMonitor(2, "Ohne Namen", active: false, sourceId: 1)
            .AddMonitor(3, "Ohne Pfad", active: false, sourceId: 2);
        api.Targets[2] = null;
        api.Targets[3] = api.Targets[3]! with { DevicePath = string.Empty };

        new DisplayEnumerator(api, api).Enumerate().Monitors.Count.ShouldBe(1);
    }

    [Fact]
    public void Blank_friendly_name_gets_placeholder()
    {
        var api = new FakeDisplayApi().AddMonitor(1, " ", active: true, sourceId: 0);

        new DisplayEnumerator(api, api).Enumerate().Monitors[0].Name.ShouldBe("Unbekannter Bildschirm");
    }

    [Fact]
    public void Active_monitor_without_gdi_name_has_no_mode()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        api.Sources[0] = null;

        var monitor = new DisplayEnumerator(api, api).Enumerate().Monitors[0];

        monitor.IsActive.ShouldBeTrue();
        monitor.GdiDeviceName.ShouldBeNull();
        monitor.CurrentMode.ShouldBeNull();
        monitor.Position.ShouldBeNull();
        monitor.IsPrimary.ShouldBeFalse();
    }

    [Fact]
    public void Active_monitor_whose_mode_cannot_be_read_has_no_position()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        api.CurrentModes[@"\\.\DISPLAY1"] = null;

        var monitor = new DisplayEnumerator(api, api).Enumerate().Monitors[0];

        monitor.CurrentMode.ShouldBeNull();
        monitor.IsPrimary.ShouldBeFalse();
    }

    [Fact]
    public void Supported_modes_prefer_true_color_landscape_and_are_deduplicated()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        api.SupportedModes[@"\\.\DISPLAY1"] =
        [
            new RawDisplayMode(1920, 1080, 60, 32, 0, 0, 0),
            new RawDisplayMode(1920, 1080, 60, 32, 0, 0, 0),
            new RawDisplayMode(1920, 1080, 60, 16, 0, 0, 0),
            new RawDisplayMode(1080, 1920, 60, 32, 0, 0, 1),
            new RawDisplayMode(2560, 1440, 144, 32, 0, 0, 0),
        ];

        var modes = new DisplayEnumerator(api, api).Enumerate().Monitors[0].SupportedModes;

        modes.ShouldBe([new DisplayMode(2560, 1440, 144), new DisplayMode(1920, 1080, 60)]);
    }

    [Fact]
    public void Without_true_color_modes_all_modes_are_used()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        api.SupportedModes[@"\\.\DISPLAY1"] = [new RawDisplayMode(800, 600, 60, 16, 0, 0, 0)];

        new DisplayEnumerator(api, api).Enumerate().Monitors[0].SupportedModes.ShouldBe([new DisplayMode(800, 600, 60)]);
    }

    [Fact]
    public void Inactive_monitors_are_sorted_by_name_after_active_ones()
    {
        var api = new FakeDisplayApi()
            .AddMonitor(1, "Rechts", active: true, sourceId: 1, x: 1920)
            .AddMonitor(2, "Zebra", active: false, sourceId: 2)
            .AddMonitor(3, "Links", active: true, sourceId: 0, x: 0)
            .AddMonitor(4, "Alpha", active: false, sourceId: 3);

        var names = new DisplayEnumerator(api, api).Enumerate().Monitors.Select(m => m.Name);

        names.ShouldBe(["Links", "Rechts", "Alpha", "Zebra"]);
    }

    [Fact]
    public void Query_errors_are_propagated()
    {
        var api = new FakeDisplayApi { QueryException = new DisplayApiException("QueryDisplayConfig", 5) };

        Should.Throw<DisplayApiException>(() => new DisplayEnumerator(api, api).Enumerate()).ErrorCode.ShouldBe(5);
    }
}
