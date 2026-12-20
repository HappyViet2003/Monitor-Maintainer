using System.Globalization;
using System.Text.RegularExpressions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Specs.Support;
using Reqnroll;

namespace MonitorMaintainer.Specs.Steps;

[Binding]
public sealed partial class ProfilAnwendenSteps(HardwareContext context)
{
    private DisplaySetup? _setup;
    private DisplayApplyResult? _applied;
    private DisplayApplyResult? _result;
    private IReadOnlyList<string>? _stateBefore;

    private DisplaySetup Setup => _setup ?? throw new InvalidOperationException("Es wurde kein Setup beschrieben.");

    private DisplayApplyResult Result => _result ?? throw new InvalidOperationException("Es wurde kein Setup angewendet.");

    private DisplaySetupApplier Applier => new(context.Hardware, context.Hardware);

    [Given("ein Setup mit nur {string} in {int}x{int} bei {int} Hz")]
    public void GivenSingleSetup(string name, int width, int height, int hz) =>
        _setup = new DisplaySetup([new DisplaySetupEntry(Ref(name), width, height, hz, 0, 0, true)]);

    [Given("ein Setup mit diesen Bildschirmen:")]
    public void GivenSetup(DataTable table) =>
        _setup = new DisplaySetup(
        [
            .. table.Rows.Select(row =>
            {
                var resolution = row["Auflösung"].Split('x');
                return new DisplaySetupEntry(
                    Ref(row["Bildschirm"]),
                    Int(resolution[0]),
                    Int(resolution[1]),
                    Int(row["Hz"]),
                    Int(row["X"]),
                    Int(row["Y"]),
                    row["Hauptbildschirm"] == "ja");
            }),
        ]);

    [Given("ich habe das Setup angewendet")]
    public void GivenApplied()
    {
        _applied = Applier.Apply(Setup);
        _applied.Outcome.ShouldBe(ApplyOutcome.Applied);
    }

    [Given("der PC wurde neu gestartet")]
    public void GivenReboot() => context.Hardware.SimulateReboot();

    [Given("der Monitor {string} ist im Setup unter einem anderen Anschluss gespeichert")]
    public void GivenOtherConnector(string name) =>
        _setup = Setup with
        {
            Displays = [.. Setup.Displays.Select(d => d.Monitor.Name == name
                ? d with { Monitor = d.Monitor with { DevicePath = UidPattern().Replace(d.Monitor.DevicePath, "UID9999") } }
                : d)],
        };

    [Given("ein zweiter, baugleicher {string} ist angeschlossen")]
    public void GivenIdenticalMonitor(string name) => context.Hardware.AddIdenticalMonitor(name);

    [Given("der Treiber übernimmt keine neue Bildwiederholrate")]
    public void GivenDriverIgnoresRefresh() => context.Hardware.IgnoreRefreshRateChanges = true;

    [Given("Windows lehnt das Setzen der Modi ab")]
    public void GivenModesRejected() => context.Hardware.ApplyModesErrorCode = -1;

    [When("ich das Setup anwende")]
    public void WhenApplying()
    {
        _stateBefore = State();
        _result = Applier.Apply(Setup);
    }

    [When("ich den vorherigen Zustand wiederherstelle")]
    public void WhenRestoring() => Applier.Restore(_applied!.Previous!);

    [Then("ist das Ergebnis {string}")]
    public void ThenOutcome(string outcome) => Result.Outcome.ShouldBe(outcome switch
    {
        "Angewendet" => ApplyOutcome.Applied,
        "Teilweise angewendet" => ApplyOutcome.PartiallyApplied,
        "Zuordnung nötig" => ApplyOutcome.NeedsAssignment,
        "Fehlgeschlagen" => ApplyOutcome.Failed,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unbekanntes Ergebnis."),
    });

    [Then("ist nur {string} aktiv")]
    public void ThenOnlyActive(string name) => ActiveNames().ShouldBe([name]);

    [Then("sind genau {string} aktiv")]
    public void ThenExactlyActive(string names) =>
        ActiveNames().ShouldBe(names.Split(", "), ignoreOrder: true);

    [Then("{string} läuft mit {int}x{int} bei {int} Hz")]
    public void ThenRunsWith(string name, int width, int height, int hz) =>
        Monitor(name).CurrentMode.ShouldBe(new DisplayMode(width, height, hz));

    [Then("{string} steht an Position {int}, {int}")]
    public void ThenPosition(string name, int x, int y) =>
        Monitor(name).Position.ShouldBe(new DesktopPosition(x, y));

    [Then("ein Hinweis nennt {string}")]
    public void ThenMessageMentions(string text) => Result.Messages.ShouldContain(m => m.Contains(text, StringComparison.Ordinal));

    [Then("die Bildschirm-Konfiguration ist unverändert")]
    public void ThenUnchanged() => State().ShouldBe(_stateBefore!);

    private DisplayInventory Inventory() => new DisplayEnumerator(context.Hardware, context.Hardware).Enumerate();

    private MonitorInfo Monitor(string name) =>
        Inventory().FindByName(name) ?? throw new InvalidOperationException($"Bildschirm \"{name}\" nicht gefunden.");

    private List<string> ActiveNames() => [.. Inventory().Active.Select(m => m.Name)];

    /// <summary>Adapter-independent description of the visible state.</summary>
    private List<string> State() =>
        [.. Inventory().Monitors.Select(m => $"{m.Identity.DevicePath}|{m.IsActive}|{m.CurrentMode}|{m.Position}|{m.IsPrimary}")];

    /// <summary>Known monitors are referenced like a saved profile would; unknown names stand for unplugged devices.</summary>
    private MonitorRef Ref(string name) =>
        Inventory().FindByName(name) is { } monitor
            ? MonitorRef.From(monitor)
            : new MonitorRef($@"\\?\DISPLAY#XYZ0001#0&00000000&0&UID1#{{{name}}}", "XYZ0001", name);

    private static int Int(string value) => int.Parse(value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"UID\d+")]
    private static partial Regex UidPattern();
}
