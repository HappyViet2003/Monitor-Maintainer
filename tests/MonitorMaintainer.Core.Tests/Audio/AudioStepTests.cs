using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Audio;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;
using MonitorMaintainer.Simulation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace MonitorMaintainer.Core.Tests.Audio;

public class AudioStepTests
{
    private static readonly DisplayInventory NoMonitors = new([]);
    private readonly Sim _sim = new();
    private readonly FakeTimeProvider _time = new();
    private readonly SimulatedAudio _audio;
    private readonly AudioStep _step;

    public AudioStepTests()
    {
        _audio = SimulatedAudio.ForFixture(_sim.Hardware);
        _step = new AudioStep(_audio, _time, () => TimeSpan.FromSeconds(10));
    }

    private static Profile WithAudio(string id, string name) => new() { Name = "Sound", Audio = new AudioTarget(id, name) };

    private Task<IReadOnlyList<string>> Apply(Profile profile) =>
        FakeTime.RunAsync(_time, AudioStep.PollInterval, () => _step.ApplyAsync(profile, NoMonitors, CancellationToken.None));

    [Fact]
    public void Capture_stores_the_current_default_output()
    {
        var profile = _step.Capture(new Profile { Name = "x" }, NoMonitors);

        profile.Audio.ShouldBe(new AudioTarget("{0.0.0.00000000}.{sim-realtek-speakers}", "Lautsprecher (Realtek(R) Audio)"));
    }

    [Fact]
    public void Capture_leaves_the_profile_alone_without_default_or_on_errors()
    {
        var none = new SimulatedAudio([]);
        new AudioStep(none, _time, () => TimeSpan.Zero).Capture(new Profile { Name = "x" }, NoMonitors).Audio.ShouldBeNull();

        var broken = Substitute.For<IAudioEndpointApi>();
        broken.GetDefaultOutput().Throws(new AudioApiException("kaputt"));
        new AudioStep(broken, _time, () => TimeSpan.Zero).Capture(new Profile { Name = "x" }, NoMonitors).Audio.ShouldBeNull();
    }

    [Fact]
    public async Task Profile_without_sound_changes_nothing()
    {
        (await Apply(new Profile { Name = "x" })).ShouldBeEmpty();
        _audio.SetDefaultCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Current_default_is_not_set_again()
    {
        (await Apply(WithAudio("{0.0.0.00000000}.{sim-realtek-speakers}", "Lautsprecher (Realtek(R) Audio)"))).ShouldBeEmpty();
        _audio.SetDefaultCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Present_device_becomes_the_default()
    {
        var messages = await Apply(WithAudio("{0.0.0.00000000}.{sim-aoc}", "Q27G2SG4 (NVIDIA High Definition Audio)"));

        messages.ShouldBeEmpty();
        _audio.GetDefaultOutput()!.Id.ShouldBe("{0.0.0.00000000}.{sim-aoc}");
    }

    [Fact]
    public async Task Device_with_a_new_id_is_found_by_its_name()
    {
        (await Apply(WithAudio("{alte-id}", "LG ULTRAGEAR (NVIDIA High Definition Audio)"))).ShouldBeEmpty();
        _audio.GetDefaultOutput()!.Id.ShouldBe("{0.0.0.00000000}.{sim-lg-ultragear}");
    }

    [Fact]
    public async Task Device_that_appears_late_is_waited_for()
    {
        _audio.AppearAfterQueries = 4;

        var messages = await Apply(WithAudio("{0.0.0.00000000}.{sim-aoc}", "Q27G2SG4 (NVIDIA High Definition Audio)"));

        messages.ShouldBeEmpty();
        _audio.ListCalls.ShouldBe(5);
        _audio.GetDefaultOutput()!.Name.ShouldStartWith("Q27G2SG4");
    }

    [Fact]
    public async Task Device_that_never_appears_is_reported_after_the_timeout()
    {
        var messages = await Apply(WithAudio("{0.0.0.00000000}.{sim-lg-tv}", "LG TV SSCR2 (NVIDIA High Definition Audio)"));

        messages.ShouldBe(["Sound-Gerät „LG TV SSCR2 (NVIDIA High Definition Audio)“ wurde nicht gefunden (nach 10 s gewartet)."]);
        _time.GetUtcNow().ShouldBeGreaterThanOrEqualTo(new FakeTimeProvider().GetUtcNow() + TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Tv_audio_is_found_once_the_tv_is_on()
    {
        _sim.SwitchToTv();

        (await Apply(WithAudio("{0.0.0.00000000}.{sim-lg-tv}", "LG TV SSCR2"))).ShouldBeEmpty();
        _audio.GetDefaultOutput()!.Id.ShouldBe("{0.0.0.00000000}.{sim-lg-tv}");
    }

    [Fact]
    public async Task Refused_change_is_reported()
    {
        _audio.SetDefaultError = "Zugriff verweigert";

        (await Apply(WithAudio("{0.0.0.00000000}.{sim-aoc}", "AOC"))).ShouldBe(["Sound-Ausgang „AOC“ konnte nicht gesetzt werden: Zugriff verweigert"]);
    }

    [Fact]
    public async Task Ignored_change_is_caught_by_the_read_back()
    {
        _audio.IgnoreSetDefault = true;

        (await Apply(WithAudio("{0.0.0.00000000}.{sim-aoc}", "AOC"))).ShouldBe(["Sound-Ausgang ist „Lautsprecher (Realtek(R) Audio)“ statt „AOC“."]);
    }

    [Fact]
    public async Task Missing_default_after_the_change_is_reported_as_none()
    {
        var api = Substitute.For<IAudioEndpointApi>();
        api.ListOutputs().Returns([new AudioEndpoint("a", "A")]);
        api.GetDefaultOutput().Returns((AudioEndpoint?)null);
        var step = new AudioStep(api, _time, () => TimeSpan.Zero);

        (await step.ApplyAsync(WithAudio("a", "A"), NoMonitors, CancellationToken.None)).ShouldBe(["Sound-Ausgang ist „keiner“ statt „A“."]);
    }

    [Fact]
    public void Find_prefers_the_id_and_never_guesses_between_equal_names()
    {
        AudioEndpoint[] outputs = [new("1", "TV"), new("2", "TV"), new("3", "Lautsprecher")];

        AudioStep.Find(outputs, new AudioTarget("2", "egal"))!.Id.ShouldBe("2");
        AudioStep.Find(outputs, new AudioTarget("x", "lautsprecher"))!.Id.ShouldBe("3");
        AudioStep.Find(outputs, new AudioTarget("x", "TV")).ShouldBeNull();
        Should.Throw<ArgumentNullException>(() => AudioStep.Find(null!, new AudioTarget("1", "TV")));
        Should.Throw<ArgumentNullException>(() => AudioStep.Find(outputs, null!));
    }

    [Fact]
    public async Task Requires_a_profile()
    {
        Should.Throw<ArgumentNullException>(() => _step.Capture(null!, NoMonitors));
        await Should.ThrowAsync<ArgumentNullException>(() => _step.ApplyAsync(null!, NoMonitors, CancellationToken.None));
    }

    [Fact]
    public void Audio_exception_has_the_usual_constructors()
    {
        new AudioApiException().Message.ShouldNotBeEmpty();
        new AudioApiException("a").Message.ShouldBe("a");
        new AudioApiException("a", new InvalidOperationException("b")).InnerException!.Message.ShouldBe("b");
    }
}
