using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Tests.ViewModels;

public class ProfileDisplayDetailsViewModelTests
{
    private static readonly MonitorRef Aoc = new(@"\\?\DISPLAY#AOC2702#1", "AOC2702", "Q27G2SG4");

    [Fact]
    public void Shows_every_value_with_the_editor_wording()
    {
        var display = new ProfileDisplay(Aoc, 2560, 1440, 120, -1920, 0, true)
        {
            Hdr = true,
            ScalePercent = 125,
            Color = new NvidiaColorSettings(10, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb),
        };

        var card = new ProfileDisplayDetailsViewModel(display, new LayoutFit(0.05, -1920, 0), 10);

        card.Name.ShouldBe("Q27G2SG4");
        card.IsPrimary.ShouldBeTrue();
        card.Resolution.ShouldBe("2560 × 1440");
        card.Refresh.ShouldBe("120 Hz");
        card.Position.ShouldBe("-1920, 0");
        card.Scale.ShouldBe("125 %");
        card.Hdr.ShouldBe("an");
        card.Color.ShouldBe("RGB, 10 bit, Voll");
        card.CanvasLeft.ShouldBe(10);
        card.CanvasTop.ShouldBe(10);
        card.CanvasWidth.ShouldBe(128);
        card.CanvasHeight.ShouldBe(72);
    }

    [Fact]
    public void Says_unchanged_for_values_the_profile_leaves_alone()
    {
        var card = new ProfileDisplayDetailsViewModel(new ProfileDisplay(Aoc, 1920, 1080, 60, 0, 0, false), new LayoutFit(0.05, 0, 0), 10);

        card.IsPrimary.ShouldBeFalse();
        card.Scale.ShouldBe("unverändert");
        card.Hdr.ShouldBe("unverändert");
        card.Color.ShouldBe("unverändert");
        new ProfileDisplayDetailsViewModel(new ProfileDisplay(Aoc, 1920, 1080, 60, 0, 0, false) { Hdr = false }, default, 0).Hdr.ShouldBe("aus");
        Should.Throw<ArgumentNullException>(() => new ProfileDisplayDetailsViewModel(null!, default, 0));
    }
}
