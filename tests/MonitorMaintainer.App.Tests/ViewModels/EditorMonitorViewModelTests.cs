using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Tests.ViewModels;

public class EditorMonitorViewModelTests
{
    private static readonly MonitorRef Lg = new(@"\\?\DISPLAY#GSM5B73#1", "GSM5B73", "LG ULTRAGEAR");

    private static readonly DisplayMode[] Modes =
    [
        new(1920, 1080, 144), new(1920, 1080, 60), new(1280, 720, 60), new(2560, 1440, 60),
    ];

    private static EditorMonitorViewModel Create(ProfileDisplay? stored = null, IReadOnlyList<DisplayMode>? modes = null, bool? hdr = true) =>
        new(Lg, modes ?? Modes, isConnected: true, isActiveNow: true, hdr, stored);

    [Fact]
    public void New_monitor_offers_its_modes_starting_with_the_best()
    {
        var vm = Create();

        vm.IsEnabled.ShouldBeFalse();
        vm.ModesAreGuessed.ShouldBeFalse();
        vm.Resolutions.ShouldBe(["2560x1440", "1920x1080", "1280x720"]);
        vm.SelectedResolution.ShouldBe("2560x1440");
        vm.RefreshRates.ShouldBe([60]);
        (vm.Width, vm.Height).ShouldBe((2560, 1440));
        vm.Rect.ShouldBe(new LayoutRect(0, 0, 2560, 1440));
        vm.HdrAvailable.ShouldBeTrue();
        vm.ScaleChoices.Count.ShouldBe(13);
    }

    [Fact]
    public void Changing_the_resolution_updates_the_refresh_rates()
    {
        var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.SelectedResolution = "1920x1080";

        vm.RefreshRates.ShouldBe([144, 60]);
        vm.SelectedRefresh.ShouldBe(60); // 60 Hz is still offered, so it is kept.
        vm.SelectedRefresh = 144;
        vm.SelectedResolution = "1280x720";
        vm.SelectedRefresh.ShouldBe(144);
        vm.RefreshRates.ShouldBe([144, 60]);
        changed.ShouldContain(nameof(vm.Width));
    }

    [Fact]
    public void Monitor_without_known_modes_gets_the_standard_list()
    {
        var vm = new EditorMonitorViewModel(Lg, null, isConnected: true, isActiveNow: false, hdrSupported: null, stored: null);

        vm.ModesAreGuessed.ShouldBeTrue();
        vm.Resolutions[0].ShouldBe("3840x2160");
        vm.RefreshRates.ShouldBe([120, 60, 30]);
        vm.HdrAvailable.ShouldBeTrue();
        vm.State.ShouldBe("gerade aus");
        Create(modes: []).ModesAreGuessed.ShouldBeTrue();
    }

    [Fact]
    public void Stored_values_are_shown_even_when_the_monitor_no_longer_offers_them()
    {
        var stored = new ProfileDisplay(Lg, 3440, 1440, 100, 2560, 0, true) { Hdr = false, ScalePercent = 125 };

        var vm = Create(stored, hdr: false);

        vm.IsEnabled.ShouldBeTrue();
        vm.IsPrimary.ShouldBeTrue();
        vm.Resolutions[0].ShouldBe("3440x1440");
        vm.RefreshRates.ShouldBe([100]);
        vm.SelectedRefresh.ShouldBe(100);
        vm.SelectedHdr.Label.ShouldBe("Aus");
        vm.SelectedScale.Value.ShouldBe(125);
        vm.HdrAvailable.ShouldBeFalse();
        vm.ToProfileDisplay().ShouldBe(stored);
    }

    [Fact]
    public void Color_modes_become_profile_settings()
    {
        var vm = Create(new ProfileDisplay(Lg, 1920, 1080, 144, 0, 0, true) { Color = new NvidiaColorSettings(10, NvidiaDynamicRange.Limited, NvidiaColorFormat.YCbCr444) });

        vm.ColorMode.ShouldBe(2);
        vm.IsCustomColor.ShouldBeTrue();
        vm.ToProfileDisplay().Color.ShouldBe(new NvidiaColorSettings(10, NvidiaDynamicRange.Limited, NvidiaColorFormat.YCbCr444));

        vm.ColorMode = 1;
        vm.IsCustomColor.ShouldBeFalse();
        vm.ToProfileDisplay().Color!.DriverDefault.ShouldBeTrue();

        vm.ColorMode = 0;
        vm.ToProfileDisplay().Color.ShouldBeNull();

        var driver = Create(new ProfileDisplay(Lg, 1920, 1080, 60, 0, 0, true) { Color = new NvidiaColorSettings(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb) { DriverDefault = true } });
        driver.ColorMode.ShouldBe(1);
        driver.ColorModes.ShouldBe(["Unverändert", "NVIDIA-Standard", "Eigene Einstellung"]);
        driver.ColorFormats.Select(c => c.Label).ShouldContain("YCbCr 4:2:0");
        driver.ColorRanges.Select(c => c.Label).ShouldBe(["Voll", "Begrenzt"]);
        driver.ColorBits.ShouldBe([6, 8, 10, 12]);
    }

    [Fact]
    public void Custom_color_without_choices_falls_back_to_rgb_full()
    {
        var vm = Create();
        vm.ColorMode = 2;
        vm.SelectedColorFormat = new Choice<NvidiaColorFormat?>("?", null);
        vm.SelectedColorRange = new Choice<NvidiaDynamicRange?>("?", null);

        vm.ToProfileDisplay().Color.ShouldBe(new NvidiaColorSettings(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb));
    }

    [Fact]
    public void Disconnected_monitor_says_so()
    {
        new EditorMonitorViewModel(Lg, Modes, isConnected: false, isActiveNow: false, hdrSupported: null, stored: null).State.ShouldBe("nicht angeschlossen");
        Create().Name.ShouldBe("LG ULTRAGEAR");
        Create().Monitor.ShouldBe(Lg);
    }
}
