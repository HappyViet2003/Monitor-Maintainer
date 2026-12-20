using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Tests.Support;

namespace MonitorMaintainer.Core.Tests.Diagnostics;

public class HardwareFixtureTests
{
    [Theory]
    [InlineData("kein json")]
    [InlineData("null")]
    [InlineData("{\"schemaVersion\":1}")]
    public void Invalid_json_is_rejected(string json) =>
        Should.Throw<InvalidDataException>(() => HardwareFixture.FromJson(json));

    [Fact]
    public void Unknown_schema_version_is_rejected()
    {
        var json = """{"schemaVersion":99,"paths":[],"targets":[],"sources":[]}""";

        Should.Throw<InvalidDataException>(() => HardwareFixture.FromJson(json)).Message.ShouldContain("99");
    }

    [Fact]
    public void Missing_inactive_modes_default_to_empty()
    {
        var json = """{"schemaVersion":1,"paths":[],"targets":[],"sources":[]}""";

        HardwareFixture.FromJson(json).InactiveMonitorModes.ShouldBeEmpty();
    }

    [Fact]
    public void Recorder_captures_active_sources_only_with_true_color_modes()
    {
        var api = new FakeDisplayApi()
            .AddMonitor(1, "Aktiv", active: true, sourceId: 0)
            .AddMonitor(2, "Aus", active: false, sourceId: 1);
        api.SupportedModes[@"\\.\DISPLAY1"].Add(new RawDisplayMode(1920, 1080, 60, 16, 0, 0, 0));

        var fixture = HardwareFixtureRecorder.Record(api, api, "Notiz");

        fixture.Notes.ShouldBe("Notiz");
        fixture.SchemaVersion.ShouldBe(HardwareFixture.CurrentSchemaVersion);
        fixture.Targets.Count.ShouldBe(2);
        var active = fixture.Sources.Single(s => s.SourceId == 0);
        active.CurrentMode.ShouldNotBeNull();
        active.SupportedModes.ShouldAllBe(m => m.BitsPerPixel == 32);
        var inactive = fixture.Sources.Single(s => s.SourceId == 1);
        inactive.CurrentMode.ShouldBeNull();
        inactive.SupportedModes.ShouldBeEmpty();
    }

    [Fact]
    public void Recorder_handles_active_source_without_gdi_name()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        api.Sources[0] = null;

        var source = HardwareFixtureRecorder.Record(api, api).Sources.Single();

        source.GdiDeviceName.ShouldBeNull();
        source.CurrentMode.ShouldBeNull();
    }

    [Fact]
    public void Recorder_requires_apis()
    {
        var api = new FakeDisplayApi();
        Should.Throw<ArgumentNullException>(() => HardwareFixtureRecorder.Record(null!, api));
        Should.Throw<ArgumentNullException>(() => HardwareFixtureRecorder.Record(api, null!));
        Should.Throw<ArgumentNullException>(() => HardwareFixtureRecorder.Sanitize(null!));
    }

    [Fact]
    public void Sanitize_renumbers_adapters_and_removes_instance_ids()
    {
        var gpu = new AdapterId(0xABCDEF, 7);
        var fixture = new HardwareFixture(
            1,
            null,
            [new RawDisplayPath(gpu, 0, gpu, 5, true, true, 60, 1, 10)],
            [
                new FixtureTarget(gpu, 5, new RawTargetName("M", @"\\?\DISPLAY#AOC2702#5&1609dba8&0&UID37123#{e6f07b5f}", 1, 2, 3, 10), null),
                new FixtureTarget(gpu, 6, null, null),
            ],
            [new FixtureSource(gpu, 0, @"\\.\DISPLAY1", null, [])],
            [new FixtureMonitorModes(@"\\?\DISPLAY#GSMC0C0#5&1609dba8&0&UID37122#{e6f07b5f}", [])]);

        var clean = HardwareFixtureRecorder.Sanitize(fixture);

        clean.Paths[0].SourceAdapter.ShouldBe(new AdapterId(1, 0));
        clean.Paths[0].TargetAdapter.ShouldBe(new AdapterId(1, 0));
        clean.Targets[0].Adapter.ShouldBe(new AdapterId(1, 0));
        clean.Targets[0].Name!.DevicePath.ShouldBe(@"\\?\DISPLAY#AOC2702#0&00000000&0&UID37123#{e6f07b5f}");
        clean.Targets[1].Name.ShouldBeNull();
        clean.Sources[0].Adapter.ShouldBe(new AdapterId(1, 0));
        clean.InactiveMonitorModes[0].DevicePath.ShouldBe(@"\\?\DISPLAY#GSMC0C0#0&00000000&0&UID37122#{e6f07b5f}");
    }

    [Fact]
    public void Device_path_without_instance_part_is_unchanged() =>
        HardwareFixtureRecorder.SanitizeDevicePath("ohne-instanz").ShouldBe("ohne-instanz");
}
