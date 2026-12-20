using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;
using NSubstitute;

namespace MonitorMaintainer.Core.Tests.Displays;

public class ScalingStepTests
{
    private readonly Sim _sim = new();

    private ScalingStep Step => new(_sim.Hardware, _sim.Hardware);

    private Profile AocAt(int percent) => _sim.With(_sim.ProfileOf("Q27G2SG4", "LG ULTRAGEAR"), "Q27G2SG4", d => d with { ScalePercent = percent });

    private Task<IReadOnlyList<string>> Apply(Profile profile, ScalingStep? step = null) =>
        (step ?? Step).ApplyAsync(profile, _sim.Inventory, CancellationToken.None);

    private int CurrentPercent(string name)
    {
        var source = ProfileMonitors.SourceOf(_sim.Hardware, _sim.Monitor(name))!.Value;
        return DpiScale.Describe(_sim.Hardware.GetDpiScale(source.Adapter, source.SourceId)!).Current;
    }

    [Fact]
    public void Capture_stores_the_current_scaling()
    {
        var profile = Step.Capture(_sim.ProfileOf("Q27G2SG4", "LG ULTRAGEAR", "LG TV SSCR2"), _sim.Inventory);

        profile.Displays.Select(d => d.ScalePercent).ShouldBe([125, 100, null]);
    }

    [Fact]
    public async Task Sets_an_allowed_scaling()
    {
        (await Apply(AocAt(150))).ShouldBeEmpty();
        CurrentPercent("Q27G2SG4").ShouldBe(150);
        CurrentPercent("LG ULTRAGEAR").ShouldBe(100);
    }

    [Fact]
    public async Task Current_scaling_is_not_set_again()
    {
        var extras = Substitute.For<IDisplayExtrasApi>();
        extras.GetDpiScale(Arg.Any<AdapterId>(), Arg.Any<uint>()).Returns(new RawDpiScale(-1, 0, 2));

        (await Apply(AocAt(125), new ScalingStep(_sim.Hardware, extras))).ShouldBeEmpty();
        extras.DidNotReceive().SetDpiScale(Arg.Any<AdapterId>(), Arg.Any<uint>(), Arg.Any<int>());
    }

    [Theory]
    [InlineData(300)]
    [InlineData(110)]
    public async Task Scaling_outside_the_allowed_range_is_refused(int percent)
    {
        (await Apply(AocAt(percent))).ShouldBe([$"Skalierung {percent} % ist für „Q27G2SG4“ nicht möglich (erlaubt 100–175 %)."]);
        CurrentPercent("Q27G2SG4").ShouldBe(125);
    }

    [Fact]
    public async Task Refused_change_is_reported()
    {
        _sim.Hardware.ExtrasErrorCode = 5;

        (await Apply(AocAt(150))).Single().ShouldStartWith("Skalierung von „Q27G2SG4“ konnte nicht gesetzt werden:");
    }

    [Fact]
    public async Task Change_without_effect_is_caught_by_the_read_back()
    {
        _sim.Hardware.IgnoreScalingChanges = true;

        (await Apply(AocAt(150))).ShouldBe(["Skalierung von „Q27G2SG4“ ist 125 % statt 150 %."]);
    }

    [Fact]
    public async Task Unreadable_scaling_is_reported()
    {
        var extras = Substitute.For<IDisplayExtrasApi>();
        extras.GetDpiScale(Arg.Any<AdapterId>(), Arg.Any<uint>()).Returns((RawDpiScale?)null);

        (await Apply(AocAt(150), new ScalingStep(_sim.Hardware, extras))).ShouldBe(["Skalierung von „Q27G2SG4“ ist nicht lesbar."]);
    }

    [Fact]
    public async Task Scaling_that_disappears_after_the_change_is_reported_as_unknown()
    {
        var extras = Substitute.For<IDisplayExtrasApi>();
        extras.GetDpiScale(Arg.Any<AdapterId>(), Arg.Any<uint>()).Returns(new RawDpiScale(-1, 0, 2), (RawDpiScale?)null);

        (await Apply(AocAt(150), new ScalingStep(_sim.Hardware, extras))).ShouldBe(["Skalierung von „Q27G2SG4“ ist unbekannt statt 150 %."]);
    }

    [Fact]
    public async Task Monitors_that_are_off_are_skipped()
    {
        var tv = _sim.With(_sim.ProfileOf("LG TV SSCR2"), "LG TV SSCR2", d => d with { ScalePercent = 200 });

        (await Apply(tv)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Requires_a_profile()
    {
        Should.Throw<ArgumentNullException>(() => Step.Capture(null!, _sim.Inventory));
        await Should.ThrowAsync<ArgumentNullException>(() => Step.ApplyAsync(null!, _sim.Inventory, CancellationToken.None));
    }
}
