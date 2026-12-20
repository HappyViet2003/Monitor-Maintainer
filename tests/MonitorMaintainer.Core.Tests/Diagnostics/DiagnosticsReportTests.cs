using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Tests.Support;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Diagnostics;

public class DiagnosticsReportTests
{
    [Fact]
    public void Requires_arguments()
    {
        Should.Throw<ArgumentNullException>(() => DiagnosticsReport.Format(null!, new CapabilityReport([])));
        Should.Throw<ArgumentNullException>(() => DiagnosticsReport.Format(new DisplayInventory([]), null!));
    }

    [Fact]
    public void Report_for_real_fixture_lists_monitors_modes_and_capabilities()
    {
        var hw = HardwareFixtures.CreateHardware();
        var text = DiagnosticsReport.Format(new DisplayEnumerator(hw, hw).Enumerate(), new CapabilityChecker(hw, hw).Check());

        text.ShouldContain("Bildschirme (3):");
        text.ShouldContain("- Q27G2SG4 [AOC2702] über DisplayPort: aktiv, Hauptbildschirm");
        text.ShouldContain("- LG ULTRAGEAR [GSM5B73] über DisplayPort: aktiv");
        text.ShouldContain("- LG TV SSCR2 [GSMC0C0] über HDMI: verfügbar, aus");
        text.ShouldContain("Modus: 2560x1440 @ 120 Hz");
        text.ShouldContain("2560x1440 (155/144/120/100/75/60/59 Hz)");
        text.ShouldContain("HDR: möglich, aus");
        text.ShouldContain("HDR: unbekannt");
        text.ShouldContain("- HDR: verfügbar");
    }

    [Fact]
    public void Report_shows_hdr_states_missing_gdi_and_unavailable_capabilities()
    {
        var api = new FakeDisplayApi()
            .AddMonitor(1, "HDR an", active: true, sourceId: 0)
            .AddMonitor(2, "Kein HDR", active: true, sourceId: 1, x: 1920)
            .AddMonitor(3, "Ohne GDI", active: true, sourceId: 2, x: 3840);
        api.Hdr[1] = new RawAdvancedColor(true, true, 10);
        api.Hdr[2] = new RawAdvancedColor(false, false, 8);
        api.Sources[2] = null;

        var capabilities = new CapabilityReport([CapabilityStatus.Unavailable(Capability.Hdr, "Testgrund")]);
        var text = DiagnosticsReport.Format(new DisplayEnumerator(api, api).Enumerate(), capabilities);

        text.ShouldContain("HDR: an (10 bit)");
        text.ShouldContain("HDR: nicht unterstützt");
        text.ShouldContain("GDI: -, Modus: -, Position: -");
        text.ShouldContain("- HDR: nicht verfügbar (Testgrund)");
    }
}
