using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Specs.Support;
using Reqnroll;

namespace MonitorMaintainer.Specs.Steps;

[Binding]
public sealed class SelbsttestSteps(ProfileContext context)
{
    private SelfTestReport? _report;
    private SafetySnapshot? _pendingDuringTest;

    private SelfTestReport Report => _report ?? throw new InvalidOperationException("Der Selbsttest lief nicht.");

    [Given("Windows übernimmt keine neue Skalierung")]
    public void GivenScalingIgnored() => context.Hardware.IgnoreScalingChanges = true;

    [When("ich den Selbsttest starte")]
    public async Task WhenSelfTest()
    {
        var test = new SelfTest(context.Hardware, context.Hardware, context.Hardware, context.Nvidia, context.Audio, context.Safety, context.Time);
        _report = await context.RunAsync(() => test.RunAsync()).ConfigureAwait(false);
    }

    [When("ich den Selbsttest starte und dabei den offenen Rücksprung beobachte")]
    public async Task WhenSelfTestObserved()
    {
        var observed = new ObservingAudio(context.Audio, () => _pendingDuringTest ??= context.Safety.LoadPending());
        var test = new SelfTest(context.Hardware, context.Hardware, context.Hardware, context.Nvidia, observed, context.Safety, context.Time);
        _report = await context.RunAsync(() => test.RunAsync()).ConfigureAwait(false);
    }

    [Then("ist der Selbsttest bestanden")]
    public void ThenPassed() => Report.Passed.ShouldBeTrue(Report.Format());

    [Then("ist der Selbsttest nicht bestanden")]
    public void ThenNotPassed() => Report.Passed.ShouldBeFalse();

    [Then("die Prüfung {string} ist {string}")]
    public void ThenCheck(string name, string status) =>
        Report.Checks.Single(c => c.Name == name).Status.ShouldBe(status switch
        {
            "bestanden" => SelfTestStatus.Passed,
            "übersprungen" => SelfTestStatus.Skipped,
            "fehlgeschlagen" => SelfTestStatus.Failed,
            _ => throw new ArgumentException($"Unbekannter Status \"{status}\".", nameof(status)),
        });

    [Then("die Prüfung {string} nennt {string}")]
    public void ThenCheckDetail(string name, string text) =>
        Report.Checks.Single(c => c.Name == name).Detail.ShouldContain(text);

    [Then("während des Selbsttests war ein offener Rücksprung gespeichert")]
    public void ThenPendingDuringTest() => _pendingDuringTest.ShouldNotBeNull();

    /// <summary>Forwards to the simulated sound and reports every switch.</summary>
    private sealed class ObservingAudio(Core.Abstractions.IAudioEndpointApi inner, Action onSet) : Core.Abstractions.IAudioEndpointApi
    {
        public IReadOnlyList<Core.Abstractions.AudioEndpoint> ListOutputs(bool includeInactive = false) => inner.ListOutputs(includeInactive);

        public Core.Abstractions.AudioEndpoint? GetDefaultOutput() => inner.GetDefaultOutput();

        public void SetDefaultOutput(string endpointId)
        {
            onSet();
            inner.SetDefaultOutput(endpointId);
        }
    }
}
