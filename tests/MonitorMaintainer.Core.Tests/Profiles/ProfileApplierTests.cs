using System.IO.Abstractions.TestingHelpers;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Core.Tests.Support;

namespace MonitorMaintainer.Core.Tests.Profiles;

public class ProfileApplierTests
{
    private readonly Sim _sim = new();
    private readonly MockFileSystem _fs = new();
    private readonly SafetyStore _safety;
    private readonly RecordingStep _step = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ProfileApplierTests() => _safety = new SafetyStore(new AppPaths(@"C:\mm"), _fs);

    private readonly Microsoft.Extensions.Time.Testing.FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));

    private ProfileApplier Applier => new(_sim.Hardware, _sim.Hardware, [_step], _safety, _time);

    private Profile Tv => new()
    {
        Name = "TV",
        Displays = [new ProfileDisplay(MonitorRef.From(_sim.Monitor("LG TV SSCR2")), 3840, 2160, 120, 0, 0, true)],
    };

    private string[] Active => [.. _sim.Inventory.Active.Select(m => m.Name)];

    [Fact]
    public void Requires_arguments()
    {
        Should.Throw<ArgumentNullException>(() => new ProfileApplier(null!, _sim.Hardware, [], _safety));
        Should.Throw<ArgumentNullException>(() => new ProfileApplier(_sim.Hardware, null!, [], _safety));
        Should.Throw<ArgumentNullException>(() => new ProfileApplier(_sim.Hardware, _sim.Hardware, null!, _safety));
        Should.Throw<ArgumentNullException>(() => new ProfileApplier(_sim.Hardware, _sim.Hardware, [], null!));
    }

    [Fact]
    public async Task Apply_saves_the_previous_state_before_switching()
    {
        var result = await Applier.ApplyAsync(Tv, Ct);

        result.Outcome.ShouldBe(ApplyOutcome.Applied);
        result.Revert!.State.Displays.Select(d => d.Monitor.Name).ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
        result.Revert.CreatedAt.ShouldBe(_time.GetLocalNow());
        _safety.LoadPending().ShouldNotBeNull();
        Active.ShouldBe(["LG TV SSCR2"]);
        _step.Applied.Single().Name.ShouldBe("TV");
    }

    [Fact]
    public async Task Step_hints_make_the_result_partial()
    {
        _step.Messages = ["Sound-Gerät fehlt."];

        var result = await Applier.ApplyAsync(Tv, Ct);

        result.Outcome.ShouldBe(ApplyOutcome.PartiallyApplied);
        result.Messages.ShouldBe(["Sound-Gerät fehlt."]);
    }

    [Fact]
    public async Task Confirm_makes_the_new_state_the_emergency_target()
    {
        var applier = Applier;
        await applier.ApplyAsync(Tv, Ct);

        applier.Confirm();

        _safety.LoadPending().ShouldBeNull();
        _safety.LoadLastConfirmed()!.Displays.Single().Monitor.Name.ShouldBe("LG TV SSCR2");
    }

    [Fact]
    public async Task Revert_restores_the_exact_previous_state()
    {
        var applier = Applier;
        var result = await applier.ApplyAsync(Tv, Ct);

        var messages = await applier.RevertAsync(result.Revert!, Ct);

        messages.ShouldBeEmpty();
        Active.ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
        _safety.LoadPending().ShouldBeNull();
        _step.Applied.Last().Name.ShouldBe("Vorheriger Zustand");
    }

    [Fact]
    public async Task Revert_after_a_reboot_falls_back_to_the_description()
    {
        var applier = Applier;
        var result = await applier.ApplyAsync(Tv, Ct);
        _sim.Hardware.SimulateReboot();

        (await applier.RevertAsync(result.Revert!, Ct)).ShouldBeEmpty();
        Active.ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
        _sim.Monitor("Q27G2SG4").IsPrimary.ShouldBeTrue();
    }

    [Fact]
    public async Task Revert_without_exact_snapshot_uses_the_description()
    {
        var applier = Applier;
        var result = await applier.ApplyAsync(Tv, Ct);

        await applier.RevertAsync(result.Revert! with { Display = null }, Ct);

        Active.ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
        await Should.ThrowAsync<ArgumentNullException>(() => applier.RevertAsync(null!, Ct));
        await Should.ThrowAsync<ArgumentNullException>(() => applier.ApplyAsync(null!, Ct));
    }

    [Fact]
    public async Task Unsupported_mode_changes_nothing_and_leaves_no_pending_state()
    {
        var profile = Tv with { Displays = [Tv.Displays[0] with { Monitor = MonitorRef.From(_sim.Monitor("LG ULTRAGEAR")), RefreshHz = 240 }] };

        var result = await Applier.ApplyAsync(profile, Ct);

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Revert.ShouldBeNull();
        _safety.LoadPending().ShouldBeNull();
        _step.Applied.ShouldBeEmpty();
    }

    [Fact]
    public async Task Failure_that_could_not_be_undone_keeps_the_snapshot()
    {
        _sim.Hardware.ApplyModesErrorCode = 31;
        _sim.Hardware.RestoreErrorCode = 31;

        var result = await Applier.ApplyAsync(Tv, Ct);

        result.Outcome.ShouldBe(ApplyOutcome.Failed);
        result.Revert.ShouldNotBeNull();
        _safety.LoadPending().ShouldNotBeNull();
    }

    [Fact]
    public async Task Identical_monitors_need_an_assignment()
    {
        _sim.Hardware.AddIdenticalMonitor("LG ULTRAGEAR");
        var lg = _sim.Inventory.Monitors.First(m => m.Name == "LG ULTRAGEAR");
        var profile = new Profile { Name = "LG", Displays = [Sim.DisplayOf(lg) with { Monitor = MonitorRef.From(lg) with { DevicePath = "umgesteckt" }, IsPrimary = true, X = 0 }] };

        var result = await Applier.ApplyAsync(profile, Ct);

        result.Outcome.ShouldBe(ApplyOutcome.NeedsAssignment);
        result.Ambiguous.Single().Candidates.Count.ShouldBe(2);
        _safety.LoadPending().ShouldBeNull();
    }

    [Fact]
    public async Task Pending_change_from_a_crash_is_undone_at_the_next_start()
    {
        (await Applier.RecoverPendingAsync(Ct)).ShouldBeNull();
        await Applier.ApplyAsync(Tv, Ct); // App "crashes" during the countdown.

        var messages = await Applier.RecoverPendingAsync(Ct);

        messages.ShouldNotBeNull();
        Active.ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
        _safety.LoadPending().ShouldBeNull();
    }

    [Fact]
    public async Task Emergency_restores_the_last_confirmed_state()
    {
        var applier = Applier;
        (await applier.RestoreLastConfirmedAsync(Ct)).ShouldBeNull();
        applier.Confirm(); // Monitors confirmed.
        await applier.ApplyAsync(Tv, Ct);

        var result = await applier.RestoreLastConfirmedAsync(Ct);

        result!.Outcome.ShouldBe(ApplyOutcome.Applied);
        Active.ShouldBe(["Q27G2SG4", "LG ULTRAGEAR"]);
        _safety.LoadPending().ShouldBeNull();
    }

    [Fact]
    public void Capture_includes_the_steps()
    {
        _step.CaptureHdr = true;

        var profile = Applier.Capture.Capture("Jetzt");

        profile.Name.ShouldBe("Jetzt");
        profile.Displays.ShouldAllBe(d => d.Hdr == true);
    }

    [Fact]
    public void Active_profile_is_found_by_monitors_modes_and_positions()
    {
        var current = Applier.Capture.Capture("Monitore");
        var other = Tv;
        var inventory = _sim.Inventory;

        ActiveProfile.Find([other, current], inventory).ShouldBeSameAs(current);
        ActiveProfile.Matches(other, inventory).ShouldBeFalse();
        ActiveProfile.Matches(current with { Displays = [current.Displays[0]] }, inventory).ShouldBeFalse();
        ActiveProfile.Matches(current with { Displays = [current.Displays[0] with { RefreshHz = 60 }, current.Displays[1]] }, inventory).ShouldBeFalse();
        ActiveProfile.Matches(current with { Displays = [current.Displays[0] with { RefreshHz = 119 }, current.Displays[1]] }, inventory).ShouldBeTrue();
        Should.Throw<ArgumentNullException>(() => ActiveProfile.Find(null!, inventory));
        Should.Throw<ArgumentNullException>(() => ActiveProfile.Find([], null!));
        Should.Throw<ArgumentNullException>(() => ActiveProfile.Matches(null!, inventory));
        Should.Throw<ArgumentNullException>(() => ActiveProfile.Matches(current, null!));
    }

    private sealed class RecordingStep : IProfileStep
    {
        public List<Profile> Applied { get; } = [];

        public IReadOnlyList<string> Messages { get; set; } = [];

        public bool CaptureHdr { get; set; }

        public Profile Capture(Profile profile, DisplayInventory inventory) =>
            CaptureHdr ? profile with { Displays = [.. profile.Displays.Select(d => d with { Hdr = true })] } : profile;

        public Task<IReadOnlyList<string>> ApplyAsync(Profile profile, DisplayInventory inventory, CancellationToken cancellationToken)
        {
            Applied.Add(profile);
            return Task.FromResult(Messages);
        }
    }
}
