using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Power;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace MonitorMaintainer.Core.Tests.Power;

public sealed class KeepAwakeTests : IDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 21, 13, 0, 0, TimeSpan.Zero));
    private readonly IKeepAwakeApi _api = Substitute.For<IKeepAwakeApi>();
    private readonly KeepAwake _keepAwake;
    private readonly List<bool> _events = [];

    public KeepAwakeTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("MEZ", TimeSpan.FromHours(1), "MEZ", "MEZ"));
        _keepAwake = new KeepAwake(_api, _time);
        _keepAwake.Changed += (_, e) => _events.Add(e.Expired);
    }

    public void Dispose() => _keepAwake.Dispose();

    [Fact]
    public void Offers_the_usual_durations_and_unlimited()
    {
        KeepAwake.Options.Select(o => o.Label).ShouldBe(["30 Minuten", "1 Stunde", "2 Stunden", "4 Stunden", "Unbegrenzt"]);
        KeepAwake.Options[^1].Duration.ShouldBeNull();
    }

    [Fact]
    public void Is_off_until_started()
    {
        _keepAwake.IsActive.ShouldBeFalse();
        _keepAwake.Describe().ShouldBeNull();
        _keepAwake.IsSelected(KeepAwake.Options[0]).ShouldBeFalse();

        _keepAwake.Stop();

        _api.DidNotReceiveWithAnyArgs().Set(default);
        _events.ShouldBeEmpty();
    }

    [Fact]
    public void Keeps_the_display_on_for_the_chosen_time_and_then_lets_it_go()
    {
        _keepAwake.Start(TimeSpan.FromHours(1));

        _api.Received(1).Set(true);
        _keepAwake.IsActive.ShouldBeTrue();
        _keepAwake.Duration.ShouldBe(TimeSpan.FromHours(1));
        _keepAwake.Until.ShouldBe(_time.GetUtcNow() + TimeSpan.FromHours(1));
        _keepAwake.Describe().ShouldBe("Bildschirm bleibt an bis 15:00");
        _keepAwake.IsSelected(KeepAwake.Options[1]).ShouldBeTrue();
        _keepAwake.IsSelected(KeepAwake.Options[2]).ShouldBeFalse();

        _time.Advance(TimeSpan.FromMinutes(59));
        _keepAwake.IsActive.ShouldBeTrue();

        _time.Advance(TimeSpan.FromMinutes(1));
        _keepAwake.IsActive.ShouldBeFalse();
        _keepAwake.Until.ShouldBeNull();
        _keepAwake.Duration.ShouldBeNull();
        _api.Received(1).Set(false);
        _events.ShouldBe([false, true]);
    }

    [Fact]
    public void Unlimited_stays_on_until_stopped()
    {
        _keepAwake.Start(null);
        _time.Advance(TimeSpan.FromDays(3));

        _keepAwake.IsActive.ShouldBeTrue();
        _keepAwake.Until.ShouldBeNull();
        _keepAwake.Describe().ShouldBe("Bildschirm bleibt an (unbegrenzt)");
        _keepAwake.IsSelected(KeepAwake.Options[^1]).ShouldBeTrue();

        _keepAwake.Stop();

        _keepAwake.IsActive.ShouldBeFalse();
        _api.Received(1).Set(false);
        _events.ShouldBe([false, false]);
    }

    [Fact]
    public void A_new_choice_replaces_the_running_one()
    {
        _keepAwake.Start(TimeSpan.FromMinutes(30));
        _time.Advance(TimeSpan.FromMinutes(20));
        _keepAwake.Start(TimeSpan.FromHours(2));

        _time.Advance(TimeSpan.FromMinutes(30)); // The first timer would have fired here.
        _keepAwake.IsActive.ShouldBeTrue();
        _keepAwake.Describe().ShouldBe("Bildschirm bleibt an bis 16:20");

        _time.Advance(TimeSpan.FromMinutes(90));
        _keepAwake.IsActive.ShouldBeFalse();
        _api.Received(1).Set(false);
    }

    [Fact]
    public void Stopping_early_cancels_the_timer()
    {
        _keepAwake.Start(TimeSpan.FromMinutes(30));
        _keepAwake.Stop();
        _time.Advance(TimeSpan.FromHours(1));

        _api.Received(1).Set(false);
        _events.ShouldBe([false, false]);
    }

    [Fact]
    public void A_refused_request_changes_nothing()
    {
        _api.When(a => a.Set(true)).Throw(new InvalidOperationException("PowerSetRequest: Fehler 5"));

        Should.Throw<InvalidOperationException>(() => _keepAwake.Start(TimeSpan.FromHours(1)));

        _keepAwake.IsActive.ShouldBeFalse();
        _events.ShouldBeEmpty();
    }

    [Fact]
    public void Expiry_ends_even_when_clearing_fails()
    {
        _api.When(a => a.Set(false)).Throw(new InvalidOperationException("PowerClearRequest: Fehler 6"));
        _keepAwake.Start(TimeSpan.FromMinutes(30));

        _time.Advance(TimeSpan.FromMinutes(30));

        _keepAwake.IsActive.ShouldBeFalse();
        _events.ShouldBe([false, true]);
    }

    [Fact]
    public void Dispose_lets_the_display_go_once()
    {
        _keepAwake.Start(null);

        _keepAwake.Dispose();
        _keepAwake.Dispose();

        _api.Received(1).Set(false);
        _keepAwake.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void Rejects_durations_that_are_not_positive()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => _keepAwake.Start(TimeSpan.Zero));
        Should.Throw<ArgumentNullException>(() => _keepAwake.IsSelected(null!));
        _api.DidNotReceiveWithAnyArgs().Set(default);
    }
}
