using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Simulation;

public class SimulatedExtrasTests
{
    private const string Speakers = "{0.0.0.00000000}.{sim-realtek-speakers}";
    private const string Tv = "{0.0.0.00000000}.{sim-lg-tv}";
    private static readonly NvidiaColorSettings Rgb8 = new(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb);
    private readonly Sim _sim = new();

    private string Gdi(string name) => _sim.Monitor(name).GdiDeviceName!;

    [Fact]
    public void Keep_awake_remembers_the_request_and_can_fail()
    {
        var keepAwake = new SimulatedKeepAwake();
        keepAwake.IsSet.ShouldBeFalse();

        keepAwake.Set(true);
        keepAwake.IsSet.ShouldBeTrue();

        keepAwake.SetError = "verweigert";
        Should.Throw<InvalidOperationException>(() => keepAwake.Set(false)).Message.ShouldBe("verweigert");
        keepAwake.IsSet.ShouldBeTrue();
    }

    [Fact]
    public void Audio_ties_hdmi_sound_to_active_monitors()
    {
        var audio = SimulatedAudio.ForFixture(_sim.Hardware);

        audio.ListOutputs().Select(o => o.Id).ShouldNotContain(Tv);
        audio.ListOutputs(includeInactive: true).Single(o => o.Id == Tv).IsActive.ShouldBeFalse();
        Should.Throw<AudioApiException>(() => audio.SetDefaultOutput(Tv)).Message.ShouldContain("nicht vorhanden");

        _sim.SwitchToTv();
        audio.ListOutputs().Select(o => o.Id).ShouldContain(Tv);
        audio.SetDefaultOutput(Tv);
        audio.GetDefaultOutput()!.Id.ShouldBe(Tv);
        audio.SetDefaultCalls.ShouldBe(2);
    }

    [Fact]
    public void Default_disappears_when_its_monitor_is_switched_off()
    {
        _sim.SwitchToTv();
        var audio = SimulatedAudio.ForFixture(_sim.Hardware);
        audio.SetDefaultOutput(Tv);

        var fresh = new Sim();
        SimulatedAudio.ForFixture(fresh.Hardware).GetDefaultOutput()!.Id.ShouldBe(Speakers);
        new SimulatedAudio([new SimulatedAudioDevice("x", "TV", "LG TV SSCR2")], fresh.Hardware, "x").GetDefaultOutput().ShouldBeNull();
    }

    [Fact]
    public void Audio_without_display_knows_only_untied_devices()
    {
        var audio = new SimulatedAudio([new SimulatedAudioDevice("tv", "TV", "LG TV SSCR2")]);
        audio.Add(new SimulatedAudioDevice("box", "Lautsprecher"));

        audio.ListOutputs().Select(o => o.Id).ShouldBe(["box"]);
        audio.GetDefaultOutput().ShouldBeNull(); // Default was the TV, which is not there.
        new SimulatedAudio([]).GetDefaultOutput().ShouldBeNull();
        Should.Throw<ArgumentNullException>(() => new SimulatedAudio(null!));
    }

    [Fact]
    public void Audio_knobs_delay_refuse_or_ignore_changes()
    {
        _sim.SwitchToTv();
        var audio = SimulatedAudio.ForFixture(_sim.Hardware);
        audio.AppearAfterQueries = 1;

        audio.ListOutputs().Select(o => o.Id).ShouldNotContain(Tv);
        audio.ListOutputs().Select(o => o.Id).ShouldContain(Tv);
        audio.ListCalls.ShouldBe(2);

        audio.IgnoreSetDefault = true;
        audio.SetDefaultOutput(Tv);
        audio.GetDefaultOutput()!.Id.ShouldBe(Speakers);

        audio.SetDefaultError = "verweigert";
        Should.Throw<AudioApiException>(() => audio.SetDefaultOutput(Tv)).Message.ShouldBe("verweigert");
    }

    [Fact]
    public void Nvidia_reads_the_driver_default_for_active_monitors_only()
    {
        var nvidia = new SimulatedNvidia(_sim.Hardware);

        nvidia.IsAvailable.ShouldBeTrue();
        nvidia.Get(Gdi("Q27G2SG4")).ShouldBe(Rgb8 with { DriverDefault = true });
        nvidia.Get(@"\\.\DISPLAY9").ShouldBeNull();
        new SimulatedNvidia(_sim.Hardware, available: false).Get(Gdi("Q27G2SG4")).ShouldBeNull();
    }

    [Theory]
    [InlineData(NvidiaColorFormat.Rgb, 10, true)]
    [InlineData(NvidiaColorFormat.Rgb, 12, false)]
    [InlineData(NvidiaColorFormat.YCbCr444, 10, true)]
    [InlineData(NvidiaColorFormat.YCbCr422, 12, true)]
    [InlineData(NvidiaColorFormat.YCbCr420, 12, true)]
    [InlineData(NvidiaColorFormat.YCbCr420, 16, false)]
    public void Nvidia_limits_bit_depth_by_format(NvidiaColorFormat format, int bits, bool supported) =>
        new SimulatedNvidia(_sim.Hardware).IsSupported(Gdi("Q27G2SG4"), new NvidiaColorSettings(bits, NvidiaDynamicRange.Full, format)).ShouldBe(supported);

    [Fact]
    public void Nvidia_allows_only_ycbcr420_8_bit_at_4k_above_60_hz()
    {
        _sim.SwitchToTv();
        var nvidia = new SimulatedNvidia(_sim.Hardware);
        var tv = Gdi("LG TV SSCR2");

        nvidia.IsSupported(tv, new NvidiaColorSettings(8, NvidiaDynamicRange.Limited, NvidiaColorFormat.YCbCr420)).ShouldBeTrue();
        nvidia.IsSupported(tv, new NvidiaColorSettings(10, NvidiaDynamicRange.Limited, NvidiaColorFormat.YCbCr420)).ShouldBeFalse();
        nvidia.IsSupported(tv, Rgb8).ShouldBeFalse();
        nvidia.IsSupported(tv, Rgb8 with { DriverDefault = true }).ShouldBeTrue();
        nvidia.IsSupported(@"\\.\DISPLAY9", Rgb8).ShouldBeFalse();
        Should.Throw<ArgumentNullException>(() => nvidia.IsSupported(tv, null!));
    }

    [Fact]
    public void Nvidia_sets_resets_and_refuses_colors()
    {
        var nvidia = new SimulatedNvidia(_sim.Hardware);
        var aoc = Gdi("Q27G2SG4");

        nvidia.Set(aoc, Rgb8 with { BitsPerColor = 10 });
        nvidia.Get(aoc).ShouldBe(Rgb8 with { BitsPerColor = 10 });
        nvidia.Set(aoc, Rgb8 with { Range = NvidiaDynamicRange.Limited, DriverDefault = true });
        nvidia.Get(aoc).ShouldBe(Rgb8 with { DriverDefault = true });

        Should.Throw<NvidiaApiException>(() => nvidia.Set(aoc, Rgb8 with { BitsPerColor = 16 })).Message.ShouldContain("-104");
        nvidia.IgnoreSet = true;
        nvidia.Set(aoc, Rgb8);
        nvidia.Get(aoc).ShouldBe(Rgb8 with { DriverDefault = true });
        nvidia.SetError = "kaputt";
        Should.Throw<NvidiaApiException>(() => nvidia.Set(aoc, Rgb8)).Message.ShouldBe("kaputt");
        Should.Throw<NvidiaApiException>(() => new SimulatedNvidia(_sim.Hardware, available: false).Set(aoc, Rgb8)).Message.ShouldBe("Kein NVIDIA-Treiber gefunden.");
        Should.Throw<ArgumentNullException>(() => nvidia.Set(aoc, null!));
        nvidia.SetCalls.ShouldBe(5);
    }

    [Fact]
    public void Display_extras_refuse_hdr_and_scaling_for_unknown_or_unsupported_targets()
    {
        var hw = _sim.Hardware;
        var aoc = _sim.Monitor("Q27G2SG4");

        Should.Throw<DisplayApiException>(() => hw.SetHdr(aoc.Adapter, 9999, true));
        Should.Throw<DisplayApiException>(() => hw.SetDpiScale(aoc.Adapter, 9999, 0));
        hw.GetDpiScale(aoc.Adapter, 9999).ShouldBeNull();

        hw.SetHdr(aoc.Adapter, aoc.TargetId, true);
        _sim.Monitor("Q27G2SG4").Hdr.Enabled.ShouldBeTrue();

        hw.ExtrasErrorCode = 87;
        Should.Throw<DisplayApiException>(() => hw.SetHdr(aoc.Adapter, aoc.TargetId, true)).ErrorCode.ShouldBe(87);
    }

    [Fact]
    public void Hdr_support_can_be_set_per_monitor()
    {
        _sim.Hardware.SetHdrSupport("LG TV SSCR2", supported: true);
        _sim.Hardware.SetHdrSupport("LG ULTRAGEAR", supported: false);

        _sim.Monitor("LG TV SSCR2").Hdr.Supported.ShouldBeTrue();
        _sim.Monitor("LG TV SSCR2").Hdr.Enabled.ShouldBeFalse();
        _sim.Monitor("LG ULTRAGEAR").Hdr.Supported.ShouldBeFalse();
        Should.Throw<ArgumentException>(() => _sim.Hardware.SetHdrSupport("Fremd", true));
    }

    [Fact]
    public void Display_extras_use_windows_like_scaling_ranges()
    {
        _sim.SwitchToTv();
        var source = ProfileMonitors.SourceOf(_sim.Hardware, _sim.Monitor("LG TV SSCR2"))!.Value;

        _sim.Hardware.GetDpiScale(source.Adapter, source.SourceId).ShouldBe(new RawDpiScale(-2, 0, 5));
        _sim.Hardware.SetDpiScale(source.Adapter, source.SourceId, 99);
        _sim.Hardware.GetDpiScale(source.Adapter, source.SourceId)!.CurrentRelative.ShouldBe(5);
    }
}
