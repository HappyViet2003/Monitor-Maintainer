using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.IntegrationTests.Displays;

/// <summary>Changes the real configuration and reverts it. Only with MM_INVASIVE=1 (build/test.ps1 -Full).</summary>
[Trait(TestCategories.Name, TestCategories.Invasive)]
public class InvasiveDisplayTests
{
    [Fact]
    public void Restoring_a_fresh_snapshot_changes_nothing()
    {
        using var session = new RealDisplaySession(TestCategories.InvasiveVariable);

        session.Config.RestoreConfig(session.Config.CaptureConfig());

        session.State().ShouldBe(session.StateBefore);
    }

    [Fact]
    public void Reapplying_the_current_setup_is_a_verified_no_op()
    {
        using var session = new RealDisplaySession(TestCategories.InvasiveVariable);

        var result = session.Applier.Apply(DisplaySetup.FromInventory(session.Inventory()));

        result.Messages.ShouldBeEmpty();
        result.Outcome.ShouldBe(ApplyOutcome.Applied);
        session.State().ShouldBe(session.StateBefore);
    }

    [Fact]
    public void Refresh_rate_change_is_applied_and_reverted()
    {
        using var session = new RealDisplaySession(TestCategories.InvasiveVariable);
        var inventory = session.Inventory();
        var monitor = inventory.Active
            .OrderBy(m => m.IsPrimary)
            .FirstOrDefault(m => m.RefreshRatesFor(m.CurrentMode!.Width, m.CurrentMode.Height).Count > 1);
        Assert.SkipWhen(monitor is null, "Kein Bildschirm mit mehreren Bildwiederholraten.");
        var current = monitor!.CurrentMode!;
        var otherHz = monitor.RefreshRatesFor(current.Width, current.Height).First(hz => Math.Abs(hz - current.RefreshHz) > 1);
        var setup = DisplaySetup.FromInventory(inventory);
        setup = setup with
        {
            Displays = [.. setup.Displays.Select(d => d.Monitor.DevicePath == monitor.Identity.DevicePath ? d with { RefreshHz = otherHz } : d)],
        };

        var result = session.Applier.Apply(setup);

        result.Messages.ShouldBeEmpty();
        session.Inventory().FindByDevicePath(monitor.Identity.DevicePath)!.CurrentMode!.RefreshHz.ShouldBeInRange(otherHz - 1, otherHz + 1);

        session.Applier.Restore(result.Previous!);
        session.State().ShouldBe(session.StateBefore);
    }

    [Fact]
    public void Secondary_monitor_is_switched_off_and_restored()
    {
        using var session = new RealDisplaySession(TestCategories.InvasiveVariable);
        var inventory = session.Inventory();
        Assert.SkipWhen(inventory.Active.Count() < 2, "Mindestens zwei aktive Bildschirme nötig.");
        var setup = DisplaySetup.FromInventory(inventory);
        var primaryOnly = new DisplaySetup([setup.Displays.Single(d => d.IsPrimary)]);

        var result = session.Applier.Apply(primaryOnly);

        result.Messages.ShouldBeEmpty();
        session.Inventory().Active.Select(m => m.Identity.DevicePath).ShouldBe([primaryOnly.Displays[0].Monitor.DevicePath]);

        session.Applier.Restore(result.Previous!);
        session.State().ShouldBe(session.StateBefore);
    }

    [Fact]
    public void Monitors_come_back_in_their_saved_modes_whatever_their_order()
    {
        using var session = new RealDisplaySession(TestCategories.InvasiveVariable);
        Assert.SkipWhen(session.Inventory().Active.Count() < 2, "Mindestens zwei aktive Bildschirme nötig.");
        var setup = DisplaySetup.FromInventory(session.Inventory());
        var activePaths = session.Config.QueryPaths(activeOnly: true)
            .Select(p => new PathSelection(p.SourceAdapter, p.SourceId, p.TargetAdapter, p.TargetId))
            .ToList();
        session.Applier.Apply(new DisplaySetup([setup.Displays.Single(d => d.IsPrimary)])).Messages.ShouldBeEmpty();

        // Straight to the API: the applier would correct wrong modes with a second, visible mode change.
        session.Config.SetActivePaths([.. activePaths.AsEnumerable().Reverse()]);

        session.State().ShouldBe(session.StateBefore);
    }
}

/// <summary>Switches to the TV only. Only with MM_TV=1 and the TV switched on, with someone at the PC.</summary>
[Trait(TestCategories.Name, TestCategories.Tv)]
public class TvDisplayTests
{
    [Fact]
    public void Tv_only_is_applied_and_reverted()
    {
        using var session = new RealDisplaySession(TestCategories.TvVariable);
        var tv = session.Inventory().Monitors.FirstOrDefault(m => m.Output == OutputTechnology.Hdmi && !m.IsActive);
        Assert.SkipWhen(tv is null, "Kein ausgeschalteter HDMI-Bildschirm (TV) gefunden.");

        var result = session.Applier.Apply(new DisplaySetup([new DisplaySetupEntry(MonitorRef.From(tv!), 3840, 2160, 60, 0, 0, true)]));

        try
        {
            result.Messages.ShouldBeEmpty();
            session.Inventory().Active.Select(m => m.Name).ShouldBe([tv!.Name]);
        }
        finally
        {
            if (result.Previous is not null)
            {
                session.Applier.Restore(result.Previous);
            }
        }

        session.State().ShouldBe(session.StateBefore);
    }
}
