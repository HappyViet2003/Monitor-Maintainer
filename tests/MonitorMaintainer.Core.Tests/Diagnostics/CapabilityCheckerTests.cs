using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Tests.Support;

namespace MonitorMaintainer.Core.Tests.Diagnostics;

public class CapabilityCheckerTests
{
    [Fact]
    public void Requires_apis()
    {
        var api = new FakeDisplayApi();
        Should.Throw<ArgumentNullException>(() => new CapabilityChecker(null!, api));
        Should.Throw<ArgumentNullException>(() => new CapabilityChecker(api, null!));
    }

    [Fact]
    public void All_available_with_active_hdr_capable_monitor()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);

        var report = new CapabilityChecker(api, api).Check();

        report.IsAvailable(Capability.DisplayTopology).ShouldBeTrue();
        report.IsAvailable(Capability.Hdr).ShouldBeTrue();
    }

    [Fact]
    public void Query_failure_disables_everything()
    {
        var api = new FakeDisplayApi { QueryException = new DisplayApiException("QueryDisplayConfig", 5) };

        var report = new CapabilityChecker(api, api).Check();

        report.Entries.ShouldAllBe(e => !e.IsAvailable);
        report.Get(Capability.Hdr).Reason.ShouldNotBeNull().ShouldContain("Fehlercode 5");
    }

    [Fact]
    public void No_active_monitor_disables_topology_and_hdr()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "Aus", active: false, sourceId: 0);

        var report = new CapabilityChecker(api, api).Check();

        report.Get(Capability.DisplayTopology).Reason.ShouldBe("Kein aktiver Bildschirm gefunden.");
        report.IsAvailable(Capability.Hdr).ShouldBeFalse();
    }

    [Fact]
    public void Unreadable_hdr_info_disables_hdr()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        api.Hdr[1] = null;

        var report = new CapabilityChecker(api, api).Check();

        report.Get(Capability.Hdr).Reason.ShouldBe("Windows liefert keine HDR-Informationen.");
        report.IsAvailable(Capability.DisplayTopology).ShouldBeTrue();
    }

    [Fact]
    public void Monitors_without_hdr_support_disable_hdr()
    {
        var api = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        api.Hdr[1] = new RawAdvancedColor(false, false, 8);

        new CapabilityChecker(api, api).Check().Get(Capability.Hdr).Reason
            .ShouldBe("Kein angeschlossener Bildschirm unterstützt HDR.");
    }

    [Fact]
    public void Report_returns_placeholder_for_unchecked_capability()
    {
        var report = new CapabilityReport([]);

        report.Get(Capability.Hdr).ShouldBe(CapabilityStatus.Unavailable(Capability.Hdr, "Nicht geprüft."));
        report.IsAvailable(Capability.Hdr).ShouldBeFalse();
    }

    [Theory]
    [InlineData(Capability.DisplayTopology, "Bildschirm-Topologie")]
    [InlineData(Capability.Hdr, "HDR")]
    [InlineData((Capability)42, "42")]
    public void Display_names_are_german(Capability capability, string expected) =>
        CapabilityStatus.Available(capability).DisplayName.ShouldBe(expected);
}
