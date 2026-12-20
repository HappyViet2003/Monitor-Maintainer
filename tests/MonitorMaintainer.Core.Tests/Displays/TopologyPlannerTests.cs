using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Tests.Displays;

public class TopologyPlannerTests
{
    private static readonly AdapterId Gpu = new(1, 0);

    [Fact]
    public void Keeps_the_source_a_monitor_already_uses()
    {
        var paths = new[] { Path(0, 10), Path(1, 10, active: true), Path(0, 11, active: true), Path(1, 11) };

        var plan = TopologyPlanner.Plan(paths, [(Gpu, 10), (Gpu, 11)]).ShouldNotBeNull();

        plan.ShouldBe([new PathSelection(Gpu, 1, Gpu, 10), new PathSelection(Gpu, 0, Gpu, 11)]);
        TopologyPlanner.IsCurrent(paths, plan).ShouldBeTrue();
    }

    [Fact]
    public void Prefers_free_sources_before_rearranging()
    {
        var paths = new[] { Path(0, 10), Path(1, 10), Path(0, 11), Path(1, 11) };

        TopologyPlanner.Plan(paths, [(Gpu, 10), (Gpu, 11)])!.Select(p => p.SourceId).ShouldBe([0u, 1u]);
    }

    [Fact]
    public void Rearranges_earlier_choices_when_needed()
    {
        // Target 11 can only use source 0, which target 10 took first.
        var paths = new[] { Path(0, 10), Path(1, 10), Path(0, 11) };

        TopologyPlanner.Plan(paths, [(Gpu, 10), (Gpu, 11)])!.Select(p => p.SourceId).ShouldBe([1u, 0u]);
    }

    [Fact]
    public void Returns_null_when_the_gpu_cannot_drive_all_targets()
    {
        var paths = new[] { Path(0, 10), Path(0, 11) };

        TopologyPlanner.Plan(paths, [(Gpu, 10), (Gpu, 11)]).ShouldBeNull();
        TopologyPlanner.Plan(paths, [(Gpu, 99)]).ShouldBeNull();
    }

    [Fact]
    public void Is_current_detects_differences()
    {
        var paths = new[] { Path(0, 10, active: true), Path(0, 11) };

        TopologyPlanner.IsCurrent(paths, [new PathSelection(Gpu, 0, Gpu, 11)]).ShouldBeFalse();
        TopologyPlanner.IsCurrent(paths, [new PathSelection(Gpu, 0, Gpu, 10), new PathSelection(Gpu, 1, Gpu, 11)]).ShouldBeFalse();
    }

    [Fact]
    public void Requires_arguments()
    {
        Should.Throw<ArgumentNullException>(() => TopologyPlanner.Plan(null!, []));
        Should.Throw<ArgumentNullException>(() => TopologyPlanner.Plan([], null!));
        Should.Throw<ArgumentNullException>(() => TopologyPlanner.IsCurrent(null!, []));
        Should.Throw<ArgumentNullException>(() => TopologyPlanner.IsCurrent([], null!));
    }

    private static RawDisplayPath Path(uint source, uint target, bool active = false) =>
        new(Gpu, source, Gpu, target, active, true, 60, 1, 10);
}
