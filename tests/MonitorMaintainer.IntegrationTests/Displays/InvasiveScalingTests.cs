using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.IntegrationTests.Displays;

/// <summary>Changes the real Windows scaling of one monitor and always restores it.</summary>
[Trait(TestCategories.Name, TestCategories.Invasive)]
public class InvasiveScalingTests
{
    [Fact]
    public async Task Scaling_step_changes_a_monitor_to_another_allowed_value_and_back()
    {
        using var session = new RealDisplaySession(TestCategories.InvasiveVariable);
        var inventory = session.Inventory();
        var monitor = inventory.Active.OrderBy(m => m.IsPrimary).First();
        var source = ProfileMonitors.SourceOf(session.Config, monitor)!.Value;
        var before = session.Config.GetDpiScale(source.Adapter, source.SourceId)!;
        var info = DpiScale.Describe(before);
        var target = info.Allowed.FirstOrDefault(p => p != info.Current);
        Assert.SkipWhen(target == 0, $"{monitor.Name} erlaubt nur {info.Current} %.");

        var step = new ScalingStep(session.Config, session.Config);
        var profile = new Profile
        {
            Name = "Skalierung",
            Displays = [ProfileDisplayOf(monitor) with { ScalePercent = target }],
        };

        try
        {
            var messages = await step.ApplyAsync(profile, inventory, TestContext.Current.CancellationToken);

            messages.ShouldBeEmpty();
            DpiScale.Describe(session.Config.GetDpiScale(source.Adapter, source.SourceId)!).Current.ShouldBe(target);
        }
        finally
        {
            session.Config.SetDpiScale(source.Adapter, source.SourceId, before.CurrentRelative);
        }

        session.Config.GetDpiScale(source.Adapter, source.SourceId)!.CurrentRelative.ShouldBe(before.CurrentRelative);
    }

    private static ProfileDisplay ProfileDisplayOf(MonitorInfo monitor) => new(
        MonitorRef.From(monitor),
        monitor.CurrentMode!.Width,
        monitor.CurrentMode.Height,
        monitor.CurrentMode.RefreshHz,
        monitor.Position!.Value.X,
        monitor.Position.Value.Y,
        monitor.IsPrimary);
}
