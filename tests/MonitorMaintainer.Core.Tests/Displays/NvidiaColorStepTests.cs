using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;
using MonitorMaintainer.Simulation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace MonitorMaintainer.Core.Tests.Displays;

public class NvidiaColorStepTests
{
    private static readonly NvidiaColorSettings Rgb10Full = new(10, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb);
    private readonly Sim _sim = new();
    private readonly SimulatedNvidia _nvidia;

    public NvidiaColorStepTests() => _nvidia = new SimulatedNvidia(_sim.Hardware);

    private Profile AocWith(NvidiaColorSettings color) => _sim.With(_sim.ProfileOf("Q27G2SG4"), "Q27G2SG4", d => d with { Color = color });

    private Task<IReadOnlyList<string>> Apply(Profile profile, INvidiaColorApi? api = null) =>
        new NvidiaColorStep(api ?? _nvidia).ApplyAsync(profile, _sim.Inventory, CancellationToken.None);

    [Fact]
    public void Capture_stores_the_color_of_active_monitors()
    {
        var profile = new NvidiaColorStep(_nvidia).Capture(_sim.ProfileOf("Q27G2SG4", "LG TV SSCR2"), _sim.Inventory);

        profile.Displays[0].Color.ShouldBe(new NvidiaColorSettings(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb) { DriverDefault = true });
        profile.Displays[1].Color.ShouldBeNull();
    }

    [Fact]
    public void Capture_without_nvidia_or_on_errors_changes_nothing()
    {
        var profile = _sim.ProfileOf("Q27G2SG4");
        new NvidiaColorStep(new SimulatedNvidia(_sim.Hardware, available: false)).Capture(profile, _sim.Inventory).ShouldBeSameAs(profile);

        var broken = Substitute.For<INvidiaColorApi>();
        broken.IsAvailable.Returns(true);
        broken.Get(Arg.Any<string>()).Throws(new NvidiaApiException("kaputt"));
        new NvidiaColorStep(broken).Capture(profile, _sim.Inventory).Displays[0].Color.ShouldBeNull();
    }

    [Fact]
    public async Task Sets_a_supported_color_and_reads_it_back()
    {
        (await Apply(AocWith(Rgb10Full))).ShouldBeEmpty();
        _nvidia.Get(_sim.Monitor("Q27G2SG4").GdiDeviceName!).ShouldBe(Rgb10Full);
    }

    [Fact]
    public async Task Profiles_without_color_and_satisfied_colors_do_nothing()
    {
        (await Apply(_sim.ProfileOf("Q27G2SG4"))).ShouldBeEmpty();
        (await Apply(AocWith(Rgb10Full with { DriverDefault = true }))).ShouldBeEmpty();
        _nvidia.SetCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Without_nvidia_the_color_is_skipped_with_a_hint()
    {
        (await Apply(AocWith(Rgb10Full), new SimulatedNvidia(_sim.Hardware, available: false)))
            .ShouldBe(["NVIDIA-Farbe übersprungen: kein NVIDIA-Treiber gefunden."]);
    }

    [Fact]
    public async Task Unsupported_combination_is_refused_before_setting_it()
    {
        (await Apply(AocWith(Rgb10Full with { BitsPerColor = 12 }))).ShouldBe(["„Q27G2SG4“ unterstützt RGB, 12 bit, Voll bei 2560x1440 @ 120 Hz nicht."]);
        _nvidia.SetCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Tv_at_4k_120_hz_only_takes_ycbcr_420_with_8_bit()
    {
        _sim.SwitchToTv();
        var tv = _sim.ProfileOf("LG TV SSCR2");

        (await Apply(_sim.With(tv, "LG TV SSCR2", d => d with { Color = Rgb10Full }))).Single().ShouldContain("unterstützt RGB, 10 bit, Voll bei 3840x2160 @ 120 Hz nicht");
        (await Apply(_sim.With(tv, "LG TV SSCR2", d => d with { Color = new NvidiaColorSettings(8, NvidiaDynamicRange.Limited, NvidiaColorFormat.YCbCr420) }))).ShouldBeEmpty();
    }

    [Fact]
    public async Task Refused_and_ignored_changes_are_reported()
    {
        _nvidia.SetError = "Fehler -104";
        (await Apply(AocWith(Rgb10Full))).ShouldBe(["NVIDIA-Farbe für „Q27G2SG4“ konnte nicht gesetzt werden: Fehler -104"]);

        _nvidia.SetError = null;
        _nvidia.IgnoreSet = true;
        (await Apply(AocWith(Rgb10Full))).ShouldBe(["NVIDIA-Farbe von „Q27G2SG4“ ist NVIDIA-Standard (RGB, 8 bit, Voll) statt RGB, 10 bit, Voll."]);
    }

    [Fact]
    public async Task Displays_not_driven_by_nvidia_are_skipped()
    {
        var api = Substitute.For<INvidiaColorApi>();
        api.IsAvailable.Returns(true);
        api.Get(Arg.Any<string>()).Returns((NvidiaColorSettings?)null);

        (await Apply(AocWith(Rgb10Full), api)).ShouldBe(["NVIDIA-Farbe für „Q27G2SG4“ übersprungen: nicht an der NVIDIA-Grafikkarte."]);
    }

    [Fact]
    public async Task Color_that_cannot_be_read_back_is_reported_as_unknown()
    {
        var api = Substitute.For<INvidiaColorApi>();
        api.IsAvailable.Returns(true);
        api.Get(Arg.Any<string>()).Returns(new NvidiaColorSettings(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb), (NvidiaColorSettings?)null);
        api.IsSupported(Arg.Any<string>(), Arg.Any<NvidiaColorSettings>()).Returns(true);

        (await Apply(AocWith(Rgb10Full), api)).ShouldBe(["NVIDIA-Farbe von „Q27G2SG4“ ist unbekannt statt RGB, 10 bit, Voll."]);
    }

    [Fact]
    public async Task Monitors_that_are_off_are_skipped()
    {
        var tv = _sim.With(_sim.ProfileOf("LG TV SSCR2"), "LG TV SSCR2", d => d with { Color = Rgb10Full });

        (await Apply(tv)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Requires_a_profile()
    {
        Should.Throw<ArgumentNullException>(() => new NvidiaColorStep(_nvidia).Capture(null!, _sim.Inventory));
        await Should.ThrowAsync<ArgumentNullException>(() => new NvidiaColorStep(_nvidia).ApplyAsync(null!, _sim.Inventory, CancellationToken.None));
    }

    [Fact]
    public void Nvidia_exception_has_the_usual_constructors()
    {
        new NvidiaApiException().Message.ShouldNotBeEmpty();
        new NvidiaApiException("a").Message.ShouldBe("a");
        new NvidiaApiException("a", new InvalidOperationException("b")).InnerException!.Message.ShouldBe("b");
    }
}
