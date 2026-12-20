using System.Runtime.CompilerServices;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.IntegrationTests.Displays;
using MonitorMaintainer.Native.Displays;
using MonitorMaintainer.Native.Nvidia;

namespace MonitorMaintainer.IntegrationTests.Nvidia;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class NvidiaColorReadTests
{
    private readonly NvidiaColorApi _api = new();

    [Fact]
    public void Color_data_has_the_v5_layout()
    {
        Unsafe.SizeOf<NvApiNative.ColorDataV5>().ShouldBe(24);
        var data = new NvApiNative.ColorDataV5 { ColorFormat = 0xAA, DynamicRange = 0xBB, Bpc = 0xCC };
        var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(new ReadOnlySpan<NvApiNative.ColorDataV5>(ref data));
        bytes[8].ShouldBe((byte)0xAA);
        bytes[10].ShouldBe((byte)0xBB);
        bytes[12].ShouldBe((byte)0xCC);
        NvApiNative.ColorDataV5Version.ShouldBe(0x50018u);
    }

    [Fact]
    public void Reads_the_color_of_every_active_nvidia_display_and_the_current_value_is_supported()
    {
        Assert.SkipUnless(_api.IsAvailable, "Kein NVIDIA-Treiber.");
        var config = new CcdDisplayConfigApi();
        NativeHardware.RequireActiveDisplay(config);
        var inventory = new DisplayEnumerator(config, new GdiDisplayModeApi()).Enumerate();
        var lines = new List<string>();

        foreach (var monitor in inventory.Active)
        {
            var color = _api.Get(monitor.GdiDeviceName!);
            color.ShouldNotBeNull($"Farbe von {monitor.Name}");
            _api.IsSupported(monitor.GdiDeviceName!, color with { DriverDefault = false }).ShouldBeTrue();
            lines.Add($"{monitor.Name}: {color}");
        }

        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "mm-nvidia.txt"), lines);
    }

    [Fact]
    public void Unknown_display_names_are_not_nvidia_displays()
    {
        Assert.SkipUnless(_api.IsAvailable, "Kein NVIDIA-Treiber.");

        _api.Get(@"\\.\DISPLAY99").ShouldBeNull();
    }
}
