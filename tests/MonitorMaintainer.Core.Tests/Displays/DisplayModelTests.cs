using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Tests.Displays;

public class DisplayModelTests
{
    [Theory]
    [InlineData((ushort)0xE305, (ushort)0x2702, "AOC2702")]
    [InlineData((ushort)0x6D1E, (ushort)0x5B73, "GSM5B73")]
    [InlineData((ushort)0x6D1E, (ushort)0xC0C0, "GSMC0C0")]
    [InlineData((ushort)0x0000, (ushort)0x0001, "???0001")]
    public void Edid_id_is_decoded_from_ccd_values(ushort manufacturer, ushort product, string expected) =>
        MonitorIdentity.FormatEdidId(manufacturer, product).ShouldBe(expected);

    [Fact]
    public void Modes_are_ordered_by_pixels_then_width_then_refresh()
    {
        var modes = new[]
        {
            new DisplayMode(1920, 1080, 60),
            new DisplayMode(2560, 1440, 60),
            new DisplayMode(1920, 1080, 144),
            new DisplayMode(1440, 1440, 60), // same pixel count as 1920x1080, smaller width wins
        };

        modes.Order().ShouldBe(
        [
            new DisplayMode(1440, 1440, 60),
            new DisplayMode(1920, 1080, 60),
            new DisplayMode(1920, 1080, 144),
            new DisplayMode(2560, 1440, 60),
        ]);
    }

    [Fact]
    public void Mode_compares_greater_than_null() => new DisplayMode(1, 1, 1).CompareTo(null).ShouldBe(1);

    [Fact]
    public void Mode_and_position_have_readable_text()
    {
        new DisplayMode(2560, 1440, 155).ToString().ShouldBe("2560x1440 @ 155 Hz");
        new DesktopPosition(-1920, 0).ToString().ShouldBe("(-1920, 0)");
        DesktopPosition.Origin.ShouldBe(new DesktopPosition(0, 0));
    }

    [Fact]
    public void Adapter_id_text_is_hex()
    {
        new AdapterId(0x1A2B, 1).ToString().ShouldBe("0000000100001A2B");
    }

    [Fact]
    public void Hdr_info_maps_raw_values()
    {
        HdrInfo.From(null).ShouldBe(HdrInfo.Unknown);
        HdrInfo.From(new RawAdvancedColor(true, true, 10)).ShouldBe(new HdrInfo(true, true, true, 10));
    }

    [Theory]
    [InlineData(0, OutputTechnology.Vga, "VGA")]
    [InlineData(4, OutputTechnology.Dvi, "DVI")]
    [InlineData(5, OutputTechnology.Hdmi, "HDMI")]
    [InlineData(6, OutputTechnology.Internal, "Intern")]
    [InlineData(int.MinValue, OutputTechnology.Internal, "Intern")]
    [InlineData(10, OutputTechnology.DisplayPort, "DisplayPort")]
    [InlineData(11, OutputTechnology.DisplayPortEmbedded, "DisplayPort (eingebaut)")]
    [InlineData(15, OutputTechnology.Miracast, "Miracast")]
    [InlineData(16, OutputTechnology.Indirect, "Indirekt")]
    [InlineData(17, OutputTechnology.Virtual, "Virtuell")]
    [InlineData(99, OutputTechnology.Other, "Sonstiger Anschluss")]
    public void Output_technology_is_mapped(int raw, OutputTechnology expected, string text)
    {
        var output = OutputTechnologyExtensions.FromRaw(raw);
        output.ShouldBe(expected);
        output.ToDisplayName().ShouldBe(text);
    }

    [Fact]
    public void Refresh_rates_for_resolution_are_distinct_and_descending()
    {
        var monitor = new MonitorInfo(
            new MonitorIdentity("p", "AAA0001", 1, "M"), FakeAdapter, 1, OutputTechnology.Hdmi, true, null, null, null, false,
            [new DisplayMode(1920, 1080, 60), new DisplayMode(1920, 1080, 144), new DisplayMode(1920, 1080, 60), new DisplayMode(1280, 720, 75)],
            HdrInfo.Unknown);

        monitor.RefreshRatesFor(1920, 1080).ShouldBe([144, 60]);
        monitor.RefreshRatesFor(800, 600).ShouldBeEmpty();
        monitor.Name.ShouldBe("M");
    }

    [Fact]
    public void Inventory_finds_monitors_case_insensitively()
    {
        var m = new MonitorInfo(new MonitorIdentity(@"\\?\DISPLAY#X", "AAA0001", 1, "Monitor A"), FakeAdapter, 1, OutputTechnology.Hdmi, false, null, null, null, false, [], HdrInfo.Unknown);
        var inventory = new DisplayInventory([m]);

        inventory.FindByDevicePath(@"\\?\display#x").ShouldBe(m);
        inventory.FindByName("MONITOR A").ShouldBe(m);
        inventory.FindByName("fehlt").ShouldBeNull();
        inventory.Primary.ShouldBeNull();
        inventory.Active.ShouldBeEmpty();
    }

    private static AdapterId FakeAdapter => new(1, 0);
}
