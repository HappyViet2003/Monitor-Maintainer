using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;
using MonitorMaintainer.Simulation;
using NSubstitute;

namespace MonitorMaintainer.Core.Tests.Diagnostics;

public class SelfTestTests
{
    private const string Speakers = "{0.0.0.00000000}.{sim-realtek-speakers}";
    private readonly Sim _sim = new();
    private readonly FakeTimeProvider _time = new();
    private readonly SafetyStore _safety = new(new AppPaths(@"C:\mm"), new MockFileSystem());
    private SimulatedAudio? _audio;
    private SimulatedNvidia? _nvidia;

    private SimulatedAudio Audio => _audio ??= SimulatedAudio.ForFixture(_sim.Hardware);

    private SimulatedNvidia Nvidia => _nvidia ??= new SimulatedNvidia(_sim.Hardware);

    private SelfTest Create(IDisplayExtrasApi? extras = null, INvidiaColorApi? nvidia = null, IAudioEndpointApi? audio = null) =>
        new(_sim.Hardware, _sim.Hardware, extras ?? _sim.Hardware, nvidia ?? Nvidia, audio ?? Audio, _safety, _time);

    private Task<SelfTestReport> Run(SelfTest? test = null) =>
        FakeTime.RunAsync(_time, TimeSpan.FromMilliseconds(250), () => (test ?? Create()).RunAsync(TestContext.Current.CancellationToken));

    private static SelfTestCheck Check(SelfTestReport report, string name) => report.Checks.Single(c => c.Name == name);

    private int ScaleOf(string name)
    {
        var source = ProfileMonitors.SourceOf(_sim.Hardware, _sim.Monitor(name))!.Value;
        return DpiScale.Describe(_sim.Hardware.GetDpiScale(source.Adapter, source.SourceId)!).Current;
    }

    [Fact]
    public async Task Switches_everything_once_and_leaves_the_pc_as_it_was()
    {
        var report = await Run();

        report.Passed.ShouldBeTrue();
        report.Checks.Select(c => (c.Name, c.Status)).ShouldBe(
        [
            ("Bildschirme lesen", SelfTestStatus.Passed),
            ("Konfiguration erneut anwenden", SelfTestStatus.Passed),
            ("Skalierung", SelfTestStatus.Passed),
            ("HDR", SelfTestStatus.Passed),
            ("NVIDIA-Farbe", SelfTestStatus.Passed),
            ("Sound", SelfTestStatus.Passed),
        ]);
        Check(report, "Skalierung").Detail.ShouldBe("„Q27G2SG4“ 125 % → 150 % → 125 %");
        Check(report, "HDR").Detail.ShouldBe("„Q27G2SG4“ aus → an → aus");

        ScaleOf("Q27G2SG4").ShouldBe(125);
        _sim.Monitor("Q27G2SG4").Hdr.Enabled.ShouldBeFalse();
        Nvidia.Get(_sim.Monitor("Q27G2SG4").GdiDeviceName!)!.DriverDefault.ShouldBeTrue();
        Audio.GetDefaultOutput()!.Id.ShouldBe(Speakers);
        _safety.LoadPending().ShouldBeNull();
        Audio.SetDefaultCalls.ShouldBe(2);
    }

    [Fact]
    public async Task Highest_scaling_is_tested_one_step_down()
    {
        var source = ProfileMonitors.SourceOf(_sim.Hardware, _sim.Monitor("Q27G2SG4"))!.Value;
        _sim.Hardware.SetDpiScale(source.Adapter, source.SourceId, 2);

        Check(await Run(), "Skalierung").Detail.ShouldBe("„Q27G2SG4“ 175 % → 150 % → 175 %");
        ScaleOf("Q27G2SG4").ShouldBe(175);
    }

    [Fact]
    public async Task Hdr_is_skipped_without_an_hdr_monitor_like_on_the_real_pc()
    {
        _sim.Hardware.SetHdrSupport("Q27G2SG4", supported: false);
        _sim.Hardware.SetHdrSupport("LG ULTRAGEAR", supported: false);

        var report = await Run();

        Check(report, "HDR").ShouldBe(new SelfTestCheck("HDR", SelfTestStatus.Skipped, "kein eingeschalteter Bildschirm mit HDR"));
        report.Passed.ShouldBeTrue();
        report.Format().ShouldContain("  [--]     HDR: kein eingeschalteter Bildschirm mit HDR");
        report.Format().ShouldContain("Ergebnis: bestanden (5 bestanden, 1 übersprungen, 0 fehlgeschlagen)");
    }

    [Fact]
    public async Task Color_is_skipped_without_nvidia_or_nvidia_monitor()
    {
        Check(await Run(Create(nvidia: new SimulatedNvidia(_sim.Hardware, available: false))), "NVIDIA-Farbe").Detail.ShouldBe("kein NVIDIA-Treiber gefunden");

        var noDisplays = Substitute.For<INvidiaColorApi>();
        noDisplays.IsAvailable.Returns(true);
        Check(await Run(Create(nvidia: noDisplays)), "NVIDIA-Farbe").Detail.ShouldBe("kein Bildschirm an der NVIDIA-Grafikkarte");
    }

    [Fact]
    public async Task Color_is_skipped_when_the_tv_mode_allows_no_other_range()
    {
        _sim.SwitchToTv();

        var check = Check(await Run(), "NVIDIA-Farbe");

        check.Status.ShouldBe(SelfTestStatus.Skipped);
        check.Detail.ShouldBe("„LG TV SSCR2“ unterstützt RGB, 8 bit, Begrenzt nicht");
    }

    [Fact]
    public async Task Sound_is_skipped_with_one_device_or_without_default()
    {
        var single = new SimulatedAudio([new SimulatedAudioDevice("a", "Lautsprecher")]);
        Check(await Run(Create(audio: single)), "Sound").Detail.ShouldBe("nur ein Sound-Ausgang vorhanden");

        var none = new SimulatedAudio([]);
        Check(await Run(Create(audio: none)), "Sound").Detail.ShouldBe("kein Standard-Sound-Ausgang");
    }

    [Fact]
    public async Task Scaling_is_skipped_when_unreadable_or_fixed()
    {
        _sim.Hardware.SetHdrSupport("Q27G2SG4", supported: false);
        _sim.Hardware.SetHdrSupport("LG ULTRAGEAR", supported: false);
        var unreadable = Substitute.For<IDisplayExtrasApi>();
        unreadable.GetDpiScale(Arg.Any<AdapterId>(), Arg.Any<uint>()).Returns((RawDpiScale?)null);
        Check(await Run(Create(extras: unreadable)), "Skalierung").Detail.ShouldBe("Skalierung ist bei keinem Bildschirm lesbar");

        var fixedScale = Substitute.For<IDisplayExtrasApi>();
        fixedScale.GetDpiScale(Arg.Any<AdapterId>(), Arg.Any<uint>()).Returns(new RawDpiScale(0, 0, 0));
        Check(await Run(Create(extras: fixedScale)), "Skalierung").Detail.ShouldBe("„Q27G2SG4“ erlaubt nur 100 %");
    }

    [Fact]
    public async Task Refused_changes_fail_the_test()
    {
        _sim.Hardware.ExtrasErrorCode = 5;

        var report = await Run();

        report.Passed.ShouldBeFalse();
        Check(report, "Skalierung").Status.ShouldBe(SelfTestStatus.Failed);
        Check(report, "Skalierung").Detail.ShouldStartWith("Skalierung von „Q27G2SG4“ konnte nicht gesetzt werden:");
        Check(report, "HDR").Status.ShouldBe(SelfTestStatus.Failed);
        report.Format().ShouldContain("  [FEHLER] Skalierung:");
        report.Format().ShouldContain("Ergebnis: nicht bestanden");
    }

    [Fact]
    public async Task Change_without_effect_fails_the_test()
    {
        _sim.Hardware.IgnoreScalingChanges = true;

        Check(await Run(), "Skalierung").ShouldBe(new SelfTestCheck("Skalierung", SelfTestStatus.Failed, "Skalierung von „Q27G2SG4“ ist 125 % statt 150 %."));
    }

    [Fact]
    public async Task Failed_restore_is_reported_as_such()
    {
        var audio = new OneWayAudio();

        Check(await Run(Create(audio: audio)), "Sound").Detail.ShouldStartWith("Zurücksetzen fehlgeschlagen: Sound-Ausgang „A“ konnte nicht gesetzt werden: gesperrt");
    }

    [Fact]
    public async Task Pending_revert_protects_the_changes_while_the_test_runs()
    {
        var audio = new OneWayAudio { OnSet = () => _safety.LoadPending() };

        await Run(Create(audio: audio));

        audio.PendingSeen!.State.Audio!.Name.ShouldBe("A");
        _safety.LoadPending().ShouldBeNull();
    }

    [Fact]
    public async Task Older_pending_revert_is_left_for_the_next_app_start()
    {
        var older = new SafetySnapshot(null, new Profile { Name = "Älter" }, _time.GetLocalNow());
        _safety.SavePending(older);

        await Run();

        _safety.LoadPending()!.State.Name.ShouldBe("Älter");
    }

    [Fact]
    public async Task Works_without_safety_store()
    {
        var test = new SelfTest(_sim.Hardware, _sim.Hardware, _sim.Hardware, Nvidia, Audio, time: _time);

        (await Run(test)).Passed.ShouldBeTrue();
    }

    [Fact]
    public async Task Refused_display_change_fails_the_reapply_check()
    {
        _sim.Hardware.ApplyModesErrorCode = 31;

        var check = Check(await Run(), "Konfiguration erneut anwenden");

        check.Status.ShouldBe(SelfTestStatus.Failed);
        check.Detail.ShouldContain("Der vorherige Zustand wurde wiederhergestellt.");
    }

    [Fact]
    public async Task Unreadable_displays_stop_the_test()
    {
        _sim.Hardware.QueryErrorCode = 5;

        var report = await Run();

        report.Checks.ShouldHaveSingleItem().Name.ShouldBe("Windows-Anzeige");
        report.Passed.ShouldBeFalse();
        _safety.LoadPending().ShouldBeNull();
    }

    [Fact]
    public void Empty_report_has_not_passed_and_arguments_are_required()
    {
        new SelfTestReport([]).Passed.ShouldBeFalse();
        Should.Throw<ArgumentNullException>(() => new SelfTest(null!, _sim.Hardware, _sim.Hardware, Nvidia, Audio));
        Should.Throw<ArgumentNullException>(() => new SelfTest(_sim.Hardware, null!, _sim.Hardware, Nvidia, Audio));
        Should.Throw<ArgumentNullException>(() => new SelfTest(_sim.Hardware, _sim.Hardware, null!, Nvidia, Audio));
        Should.Throw<ArgumentNullException>(() => new SelfTest(_sim.Hardware, _sim.Hardware, _sim.Hardware, null!, Audio));
        Should.Throw<ArgumentNullException>(() => new SelfTest(_sim.Hardware, _sim.Hardware, _sim.Hardware, Nvidia, null!));
        SelfTest.Warning.ShouldContain("stellt alles sofort zurück");
    }

    /// <summary>Two outputs; switching away works, switching back is refused.</summary>
    private sealed class OneWayAudio : IAudioEndpointApi
    {
        private string _default = "a";
        private int _sets;

        public Func<SafetySnapshot?>? OnSet { get; init; }

        public SafetySnapshot? PendingSeen { get; private set; }

        public IReadOnlyList<AudioEndpoint> ListOutputs(bool includeInactive = false) => [new("a", "A"), new("b", "B")];

        public AudioEndpoint? GetDefaultOutput() => _default == "a" ? new("a", "A") : new("b", "B");

        public void SetDefaultOutput(string endpointId)
        {
            PendingSeen ??= OnSet?.Invoke();
            if (++_sets > 1)
            {
                throw new AudioApiException("gesperrt");
            }

            _default = endpointId;
        }
    }
}
