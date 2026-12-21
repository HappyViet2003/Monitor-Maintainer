using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Power;
using MonitorMaintainer.Simulation;
using Reqnroll;

namespace MonitorMaintainer.Specs.Steps;

[Binding]
public sealed class BildschirmAnlassenSteps : IDisposable
{
    private static readonly TimeZoneInfo Local = TimeZoneInfo.CreateCustomTimeZone("MEZ", TimeSpan.FromHours(1), "MEZ", "MEZ");

    private readonly SimulatedKeepAwake _api = new();
    private readonly FakeTimeProvider _time = new();
    private readonly KeepAwake _keepAwake;
    private readonly List<bool> _changes = [];
    private string? _error;

    public BildschirmAnlassenSteps()
    {
        _time.SetLocalTimeZone(Local);
        _keepAwake = new KeepAwake(_api, _time);
        _keepAwake.Changed += (_, e) => _changes.Add(e.Expired);
    }

    public void Dispose() => _keepAwake.Dispose();

    [Given("es ist {int}:{int} Uhr")]
    public void GivenTime(int hour, int minute)
    {
        var local = new DateTimeOffset(2026, 12, 21, hour, minute, 0, Local.BaseUtcOffset);
        _time.SetUtcNow(local.ToUniversalTime());
    }

    [Given("Windows verweigert das Anlassen des Bildschirms")]
    public void GivenRefused() => _api.SetError = "Windows verweigert den Power-Request";

    [When("ich {string} für {string} wähle")]
    public void WhenChoose(string menu, string label)
    {
        menu.ShouldBe("Bildschirm anlassen");
        try
        {
            _keepAwake.Start(Option(label).Duration);
        }
        catch (InvalidOperationException ex)
        {
            _error = ex.Message;
        }
    }

    [When("ich {string} ausschalte")]
    public void WhenStop(string menu)
    {
        menu.ShouldBe("Bildschirm anlassen");
        _keepAwake.Stop();
    }

    [When("{int} Minute(n) vergeh(t)(en)")]
    public void WhenMinutesPass(int minutes) => _time.Advance(TimeSpan.FromMinutes(minutes));

    [When("{int} Tage vergehen")]
    public void WhenDaysPass(int days) => _time.Advance(TimeSpan.FromDays(days));

    [Then("bietet {string} {string} an")]
    public void ThenOffers(string menu, string labels)
    {
        menu.ShouldBe("Bildschirm anlassen");
        KeepAwake.Options.Select(o => o.Label).ShouldBe(labels.Split(", "));
    }

    [Then("bleibt der Bildschirm an")]
    public void ThenStaysOn()
    {
        _keepAwake.IsActive.ShouldBeTrue();
        _api.IsSet.ShouldBeTrue();
    }

    [Then("darf der Bildschirm ausgehen")]
    [Then("der Bildschirm darf ausgehen")]
    public void ThenMayTurnOff()
    {
        _keepAwake.IsActive.ShouldBeFalse();
        _api.IsSet.ShouldBeFalse();
        _keepAwake.Describe().ShouldBeNull();
    }

    [Then("{string} ist abgehakt")]
    public void ThenChecked(string label) => _keepAwake.IsSelected(Option(label)).ShouldBeTrue();

    [Then("{string} ist nicht abgehakt")]
    public void ThenNotChecked(string label) => _keepAwake.IsSelected(Option(label)).ShouldBeFalse();

    [Then("der Hinweis lautet {string}")]
    public void ThenDescribes(string text) => _keepAwake.Describe().ShouldBe(text);

    [Then("die App meldet, dass die Zeit abgelaufen ist")]
    public void ThenExpired() => _changes.ShouldContain(true);

    [Then("die App meldet keinen Ablauf")]
    public void ThenNotExpired() => _changes.ShouldNotContain(true);

    [Then("sehe ich den Fehler {string}")]
    public void ThenError(string message) => _error.ShouldBe(message);

    private static KeepAwakeOption Option(string label) =>
        KeepAwake.Options.SingleOrDefault(o => string.Equals(o.Label, label, StringComparison.Ordinal))
        ?? throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Unbekannte Wahl \"{label}\"."), nameof(label));
}
