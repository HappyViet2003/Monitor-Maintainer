using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Specs.Support;
using Reqnroll;

namespace MonitorMaintainer.Specs.Steps;

[Binding]
public sealed class BildschirmeErkennenSteps(HardwareContext context)
{
    private DisplayInventory? _inventory;
    private IReadOnlyList<string>? _pathsBeforeReboot;
    private CapabilityReport? _capabilities;
    private CapabilityStatus? _lastCapability;

    /// <summary>The inventory read in a When step, otherwise the current state (e.g. after applying a setup).</summary>
    private DisplayInventory Inventory => _inventory ?? Enumerate();

    private CapabilityReport Capabilities => _capabilities ?? throw new InvalidOperationException("Fähigkeiten wurden nicht geprüft.");

    [Given("die Hardware entspricht der Aufnahme {string}")]
    public void GivenFixture(string name) => context.Load(name);

    [Given("der PC wurde neu gestartet und die Grafikkarte hat eine neue Adapter-Kennung")]
    public void GivenReboot()
    {
        _pathsBeforeReboot = Enumerate().Monitors.Select(m => m.Identity.DevicePath).ToList();
        var adapterBefore = Enumerate().Monitors[0].Adapter;
        context.Hardware.SimulateReboot();
        Enumerate().Monitors[0].Adapter.ShouldNotBe(adapterBefore);
    }

    [Given("Windows liefert keine HDR-Informationen")]
    public void GivenNoHdrInfo() => context.Hardware.HideAdvancedColor = true;

    [Given("Windows verweigert das Abfragen der Bildschirm-Konfiguration")]
    public void GivenQueryDenied() => context.Hardware.QueryErrorCode = 5;

    [When("die App die Bildschirme einliest")]
    public void WhenEnumerating() => _inventory = Enumerate();

    [When("die App ihre Fähigkeiten prüft")]
    public void WhenCheckingCapabilities() =>
        _capabilities = new CapabilityChecker(context.Hardware, context.Hardware).Check();

    [Then("werden {int} Bildschirme erkannt")]
    public void ThenCount(int count) => Inventory.Monitors.Count.ShouldBe(count);

    [Then("{string} ist aktiv mit {int}x{int} bei {int} Hz")]
    public void ThenActiveWithMode(string name, int width, int height, int hz)
    {
        var monitor = Monitor(name);
        monitor.IsActive.ShouldBeTrue();
        monitor.CurrentMode.ShouldBe(new DisplayMode(width, height, hz));
    }

    [Then("{string} ist der Hauptbildschirm")]
    public void ThenPrimary(string name)
    {
        Monitor(name).IsPrimary.ShouldBeTrue();
        Inventory.Primary!.Name.ShouldBe(name);
    }

    [Then("ist {string} verfügbar, aber nicht aktiv")]
    public void ThenAvailableNotActive(string name)
    {
        var monitor = Monitor(name);
        monitor.IsActive.ShouldBeFalse();
        monitor.GdiDeviceName.ShouldBeNull();
    }

    [Then("{string} ist über HDMI angeschlossen")]
    public void ThenHdmi(string name) => Monitor(name).Output.ShouldBe(OutputTechnology.Hdmi);

    [Then("hat {string} die EDID-Kennung {string}")]
    public void ThenEdid(string name, string edid) => Monitor(name).Identity.EdidId.ShouldBe(edid);

    [Then("unterstützt {string} den Modus {int}x{int} bei {int} Hz")]
    public void ThenSupportsMode(string name, int width, int height, int hz) =>
        Monitor(name).SupportedModes.ShouldContain(new DisplayMode(width, height, hz));

    [Then("ist HDR bei {string} möglich, aber ausgeschaltet")]
    public void ThenHdrPossibleOff(string name)
    {
        var hdr = Monitor(name).Hdr;
        hdr.Supported.ShouldBeTrue();
        hdr.Enabled.ShouldBeFalse();
    }

    [Then("die Gerätepfade sind dieselben wie vor dem Neustart")]
    public void ThenSamePaths() =>
        Inventory.Monitors.Select(m => m.Identity.DevicePath).ShouldBe(_pathsBeforeReboot!);

    [Then("ist die Funktion {string} verfügbar")]
    public void ThenCapabilityAvailable(string displayName) => Capability(displayName).IsAvailable.ShouldBeTrue();

    [Then("ist die Funktion {string} nicht verfügbar")]
    public void ThenCapabilityUnavailable(string displayName) => Capability(displayName).IsAvailable.ShouldBeFalse();

    [Then("der Grund nennt {string}")]
    public void ThenReasonMentions(string text) => _lastCapability!.Reason.ShouldNotBeNull().ShouldContain(text);

    private DisplayInventory Enumerate() => new DisplayEnumerator(context.Hardware, context.Hardware).Enumerate();

    private MonitorInfo Monitor(string name) =>
        Inventory.FindByName(name) ?? throw new InvalidOperationException($"Bildschirm \"{name}\" nicht gefunden.");

    private CapabilityStatus Capability(string displayName)
    {
        _lastCapability = Capabilities.Entries.Single(e => e.DisplayName == displayName);
        return _lastCapability;
    }
}
