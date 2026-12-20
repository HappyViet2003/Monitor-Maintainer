using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace MonitorMaintainer.Core.Tests.Displays;

public class HdrStepTests
{
    private readonly Sim _sim = new();
    private readonly FakeTimeProvider _time = new();

    private HdrStep Step => new(_sim.Hardware, _sim.Hardware, _time);

    private Task<IReadOnlyList<string>> Apply(HdrStep step, Profile profile, DisplayInventory inventory) =>
        FakeTime.RunAsync(_time, HdrStep.SettleDelay, () => step.ApplyAsync(profile, inventory, CancellationToken.None));

    [Fact]
    public void Capture_stores_the_hdr_state_of_capable_monitors()
    {
        var profile = Step.Capture(_sim.ProfileOf("Q27G2SG4", "LG ULTRAGEAR"), _sim.Inventory);

        profile.Displays.Select(d => d.Hdr).ShouldBe([false, false]);
    }

    [Fact]
    public void Capture_skips_monitors_with_unknown_hdr()
    {
        _sim.Hardware.HideAdvancedColor = true;

        Step.Capture(_sim.ProfileOf("Q27G2SG4"), _sim.Inventory).Displays[0].Hdr.ShouldBeNull();
    }

    [Fact]
    public async Task Switches_hdr_on_and_reads_it_back()
    {
        var profile = _sim.With(_sim.ProfileOf("Q27G2SG4", "LG ULTRAGEAR"), "Q27G2SG4", d => d with { Hdr = true });

        var messages = await Apply(Step, profile, _sim.Inventory);

        messages.ShouldBeEmpty();
        _sim.Monitor("Q27G2SG4").Hdr.Enabled.ShouldBeTrue();
        _sim.Monitor("LG ULTRAGEAR").Hdr.Enabled.ShouldBeFalse();
    }

    [Fact]
    public async Task Unchanged_or_unset_hdr_is_left_alone()
    {
        var extras = Substitute.For<IDisplayExtrasApi>();
        var step = new HdrStep(_sim.Hardware, extras, _time);
        var profile = _sim.With(_sim.ProfileOf("Q27G2SG4", "LG ULTRAGEAR"), "Q27G2SG4", d => d with { Hdr = false });

        (await Apply(step, profile, _sim.Inventory)).ShouldBeEmpty();
        extras.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Monitors_that_are_off_are_skipped()
    {
        var extras = Substitute.For<IDisplayExtrasApi>();
        var profile = _sim.With(_sim.ProfileOf("LG TV SSCR2"), "LG TV SSCR2", d => d with { Hdr = true });

        (await Apply(new HdrStep(_sim.Hardware, extras, _time), profile, _sim.Inventory)).ShouldBeEmpty();
        extras.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Hdr_on_a_monitor_without_hdr_is_reported_but_off_is_fine()
    {
        var fake = new FakeDisplayApi().AddMonitor(1, "SDR", active: true, sourceId: 0);
        fake.Hdr[1] = new RawAdvancedColor(false, false, 8);
        var inventory = new DisplayEnumerator(fake, fake).Enumerate();
        var extras = Substitute.For<IDisplayExtrasApi>();
        var step = new HdrStep(fake, extras, _time);
        var display = Sim.DisplayOf(inventory.Monitors[0]);

        (await Apply(step, new Profile { Name = "x", Displays = [display with { Hdr = true }] }, inventory)).ShouldBe(["„SDR“ unterstützt kein HDR."]);
        (await Apply(step, new Profile { Name = "x", Displays = [display with { Hdr = false }] }, inventory)).ShouldBeEmpty();
        extras.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Refused_switch_is_reported()
    {
        _sim.Hardware.ExtrasErrorCode = 5;
        var on = _sim.With(_sim.ProfileOf("Q27G2SG4"), "Q27G2SG4", d => d with { Hdr = true });

        var messages = await Apply(Step, on, _sim.Inventory);

        messages.Single().ShouldStartWith("HDR für „Q27G2SG4“ konnte nicht eingeschaltet werden:");
    }

    [Fact]
    public async Task Switch_without_effect_is_caught_by_the_read_back()
    {
        var extras = Substitute.For<IDisplayExtrasApi>();
        var on = _sim.With(_sim.ProfileOf("Q27G2SG4"), "Q27G2SG4", d => d with { Hdr = true });

        (await Apply(new HdrStep(_sim.Hardware, extras, _time), on, _sim.Inventory)).ShouldBe(["HDR von „Q27G2SG4“ ist noch aus."]);
        extras.Received(1).SetHdr(Arg.Any<AdapterId>(), Arg.Any<uint>(), true);
    }

    [Fact]
    public async Task Switching_off_reports_its_own_texts()
    {
        var monitor = _sim.Monitor("Q27G2SG4");
        _sim.Hardware.SetHdr(monitor.Adapter, monitor.TargetId, true);
        var off = _sim.With(_sim.ProfileOf("Q27G2SG4"), "Q27G2SG4", d => d with { Hdr = false });
        var refusing = Substitute.For<IDisplayExtrasApi>();
        refusing.When(e => e.SetHdr(Arg.Any<AdapterId>(), Arg.Any<uint>(), false)).Throw(new DisplayApiException("SetHdr", 5));

        (await Apply(new HdrStep(_sim.Hardware, refusing, _time), off, _sim.Inventory)).Single().ShouldStartWith("HDR für „Q27G2SG4“ konnte nicht ausgeschaltet werden:");
        (await Apply(new HdrStep(_sim.Hardware, Substitute.For<IDisplayExtrasApi>(), _time), off, _sim.Inventory)).ShouldBe(["HDR von „Q27G2SG4“ ist noch an."]);
        (await Apply(Step, off, _sim.Inventory)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Requires_a_profile()
    {
        Should.Throw<ArgumentNullException>(() => Step.Capture(null!, _sim.Inventory));
        await Should.ThrowAsync<ArgumentNullException>(() => Step.ApplyAsync(null!, _sim.Inventory, CancellationToken.None));
    }
}
