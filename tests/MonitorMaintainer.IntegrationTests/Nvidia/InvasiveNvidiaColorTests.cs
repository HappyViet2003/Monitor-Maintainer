using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.IntegrationTests.Displays;
using MonitorMaintainer.Native.Nvidia;

namespace MonitorMaintainer.IntegrationTests.Nvidia;

/// <summary>Changes the real NVIDIA output color of one monitor and always restores it.</summary>
[Trait(TestCategories.Name, TestCategories.Invasive)]
public class InvasiveNvidiaColorTests
{
    [Fact]
    public async Task Color_step_switches_the_dynamic_range_and_back()
    {
        using var session = new RealDisplaySession(TestCategories.InvasiveVariable);
        var api = new NvidiaColorApi();
        Assert.SkipUnless(api.IsAvailable, "Kein NVIDIA-Treiber.");
        var inventory = session.Inventory();
        var monitor = inventory.Active.OrderBy(m => m.IsPrimary).First();
        var gdi = monitor.GdiDeviceName!;
        var before = api.Get(gdi)!;
        var wanted = before with
        {
            DriverDefault = false,
            Range = before.Range == NvidiaDynamicRange.Full ? NvidiaDynamicRange.Limited : NvidiaDynamicRange.Full,
        };
        var step = new NvidiaColorStep(api);
        var profile = ProfileFor(monitor, wanted);

        try
        {
            var messages = await step.ApplyAsync(profile, inventory, TestContext.Current.CancellationToken);

            messages.ShouldBeEmpty();
            api.Get(gdi)!.Satisfies(wanted).ShouldBeTrue();
            step.Capture(ProfileFor(monitor, null), inventory).Displays[0].Color.ShouldBe(wanted);
        }
        finally
        {
            api.Set(gdi, before);
        }

        api.Get(gdi)!.Satisfies(before).ShouldBeTrue();
    }

    private static Profile ProfileFor(MonitorInfo monitor, NvidiaColorSettings? color) => new()
    {
        Name = "Farbe",
        Displays =
        [
            new ProfileDisplay(
                MonitorRef.From(monitor),
                monitor.CurrentMode!.Width,
                monitor.CurrentMode.Height,
                monitor.CurrentMode.RefreshHz,
                monitor.Position!.Value.X,
                monitor.Position.Value.Y,
                monitor.IsPrimary) { Color = color },
        ],
    };
}
