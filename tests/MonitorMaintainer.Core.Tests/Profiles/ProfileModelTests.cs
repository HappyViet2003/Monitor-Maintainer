using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Tests.Profiles;

public class ProfileModelTests
{
    private static readonly MonitorRef Aoc = new(@"\\?\DISPLAY#AOC2702#1", "AOC2702", "Q27G2SG4");
    private static readonly NvidiaColorSettings Rgb8 = new(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb);

    [Fact]
    public void Driver_default_is_satisfied_only_by_the_driver_default()
    {
        var driver = Rgb8 with { DriverDefault = true };

        driver.Satisfies(driver).ShouldBeTrue();
        (driver with { BitsPerColor = 10 }).Satisfies(driver).ShouldBeTrue();
        Rgb8.Satisfies(driver).ShouldBeFalse();
    }

    [Fact]
    public void Own_settings_must_match_exactly_and_not_be_the_driver_default()
    {
        Rgb8.Satisfies(Rgb8).ShouldBeTrue();
        (Rgb8 with { DriverDefault = true }).Satisfies(Rgb8).ShouldBeFalse();
        (Rgb8 with { BitsPerColor = 10 }).Satisfies(Rgb8).ShouldBeFalse();
        (Rgb8 with { Range = NvidiaDynamicRange.Limited }).Satisfies(Rgb8).ShouldBeFalse();
        (Rgb8 with { Format = NvidiaColorFormat.YCbCr444 }).Satisfies(Rgb8).ShouldBeFalse();
        Should.Throw<ArgumentNullException>(() => Rgb8.Satisfies(null!));
    }

    [Fact]
    public void Colors_have_german_names()
    {
        Rgb8.ToString().ShouldBe("RGB, 8 bit, Voll");
        (Rgb8 with { DriverDefault = true }).ToString().ShouldBe("NVIDIA-Standard (RGB, 8 bit, Voll)");
        NvidiaDynamicRange.Limited.ToDisplayName().ShouldBe("Begrenzt");
        NvidiaColorFormat.YCbCr422.ToDisplayName().ShouldBe("YCbCr 4:2:2");
        NvidiaColorFormat.YCbCr444.ToDisplayName().ShouldBe("YCbCr 4:4:4");
        NvidiaColorFormat.YCbCr420.ToDisplayName().ShouldBe("YCbCr 4:2:0");
    }

    [Fact]
    public void Profile_converts_to_a_display_setup_and_prints_its_name()
    {
        var profile = new Profile { Name = "TV", Displays = [new ProfileDisplay(Aoc, 2560, 1440, 120, 0, 0, true) { ScalePercent = 125 }] };

        profile.ToString().ShouldBe("TV");
        profile.ToDisplaySetup().Displays.ShouldBe([new DisplaySetupEntry(Aoc, 2560, 1440, 120, 0, 0, true)]);
        profile.Displays[0].Mode.ShouldBe(new DisplayMode(2560, 1440, 120));
        new AudioTarget("id", "Lautsprecher").ToString().ShouldBe("Lautsprecher");
    }

    [Fact]
    public void Description_lists_everything_a_profile_sets()
    {
        var display = new ProfileDisplay(Aoc, 2560, 1440, 120, 0, 0, true)
        {
            Hdr = true,
            ScalePercent = 125,
            Color = Rgb8,
        };
        var profile = new Profile { Name = "Monitore", Displays = [display], Audio = new AudioTarget("id", "Lautsprecher") };

        ProfileDescription.Short(profile).ShouldBe("Q27G2SG4 · Lautsprecher");
        ProfileDescription.Lines(profile).ShouldBe(
        [
            "Q27G2SG4: 2560x1440 @ 120 Hz · Position (0, 0) · Hauptbildschirm · HDR an · Skalierung 125 % · RGB, 8 bit, Voll",
            "Sound: Lautsprecher",
        ]);
    }

    [Fact]
    public void Description_of_minimal_profiles()
    {
        var display = new ProfileDisplay(Aoc, 1920, 1080, 60, 2560, 0, false) { Hdr = false };

        ProfileDescription.Short(new Profile { Name = "leer" }).ShouldBe("keine Bildschirme");
        ProfileDescription.Describe(display).ShouldBe("Q27G2SG4: 1920x1080 @ 60 Hz · Position (2560, 0) · HDR aus");
        ProfileDescription.Lines(new Profile { Name = "x", Displays = [display] })[1].ShouldBe("Sound: unverändert");
        Should.Throw<ArgumentNullException>(() => ProfileDescription.Short(null!));
        Should.Throw<ArgumentNullException>(() => ProfileDescription.Lines(null!));
        Should.Throw<ArgumentNullException>(() => ProfileDescription.Describe(null!));
    }
}
