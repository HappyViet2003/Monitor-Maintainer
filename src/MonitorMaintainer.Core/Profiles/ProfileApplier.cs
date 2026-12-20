using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>Result of applying a profile.</summary>
/// <param name="Revert">State before the change; <c>null</c> when nothing was changed.</param>
public sealed record ProfileApplyResult(
    ApplyOutcome Outcome,
    IReadOnlyList<string> Messages,
    SafetySnapshot? Revert,
    IReadOnlyList<AmbiguousMonitor> Ambiguous);

/// <summary>
/// Applies whole profiles: saves the previous state first (crash-safe), switches the monitors,
/// then runs the optional steps. Also undoes changes and restores the last confirmed state.
/// </summary>
public sealed class ProfileApplier
{
    private readonly IDisplayConfigApi _config;
    private readonly IDisplayModeApi _modes;
    private readonly IReadOnlyList<IProfileStep> _steps;
    private readonly SafetyStore _safety;
    private readonly TimeProvider _time;
    private readonly DisplaySetupApplier _displays;
    private readonly ProfileCapture _capture;

    public ProfileApplier(IDisplayConfigApi config, IDisplayModeApi modes, IReadOnlyList<IProfileStep> steps, SafetyStore safety, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modes);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(safety);
        _config = config;
        _modes = modes;
        _steps = steps;
        _safety = safety;
        _time = time ?? TimeProvider.System;
        _displays = new DisplaySetupApplier(config, modes);
        _capture = new ProfileCapture(config, modes, steps);
    }

    public ProfileCapture Capture => _capture;

    /// <exception cref="DisplayApiException">The current state could not be read; nothing was changed.</exception>
    public async Task<ProfileApplyResult> ApplyAsync(Profile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var snapshot = new SafetySnapshot(_config.CaptureConfig(), _capture.Capture("Vorheriger Zustand"), _time.GetLocalNow());
        _safety.SavePending(snapshot);

        var display = _displays.Apply(profile.ToDisplaySetup());
        if (display.Outcome is ApplyOutcome.NeedsAssignment or ApplyOutcome.Failed)
        {
            if (display.Previous is null)
            {
                _safety.ClearPending(); // Nothing changed or the previous state is back.
            }

            return new ProfileApplyResult(display.Outcome, display.Messages, display.Previous is null ? null : snapshot, display.Ambiguous);
        }

        var messages = display.Messages.ToList();
        messages.AddRange(await RunStepsAsync(profile, cancellationToken).ConfigureAwait(false));

        return new ProfileApplyResult(
            messages.Count == 0 ? ApplyOutcome.Applied : ApplyOutcome.PartiallyApplied,
            messages,
            snapshot,
            []);
    }

    /// <summary>The user keeps the change: it becomes the target of the emergency hotkey.</summary>
    public void Confirm()
    {
        _safety.SaveLastConfirmed(_capture.Capture("Zuletzt bestätigt"));
        _safety.ClearPending();
    }

    /// <summary>Restores the state before a change, exactly if possible, otherwise as described in the snapshot.</summary>
    public async Task<IReadOnlyList<string>> RevertAsync(SafetySnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var messages = new List<string>();

        var restoredExactly = false;
        if (snapshot.Display is not null)
        {
            try
            {
                _displays.Restore(snapshot.Display);
                restoredExactly = true;
            }
            catch (Exception ex) when (ex is DisplayApiException or ArgumentException)
            {
                // E.g. after a reboot the adapter ids changed; fall back to the description.
            }
        }

        if (!restoredExactly)
        {
            var display = _displays.Apply(snapshot.State.ToDisplaySetup());
            messages.AddRange(display.Messages);
        }

        messages.AddRange(await RunStepsAsync(snapshot.State, cancellationToken).ConfigureAwait(false));
        _safety.ClearPending();
        return messages;
    }

    /// <summary>Undoes a change left unconfirmed by a crash. Returns <c>null</c> when there was none.</summary>
    public async Task<IReadOnlyList<string>?> RecoverPendingAsync(CancellationToken cancellationToken = default)
    {
        var pending = _safety.LoadPending();
        return pending is null ? null : await RevertAsync(pending, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Emergency: applies the last confirmed state without asking. Returns <c>null</c> when none is known.</summary>
    public async Task<ProfileApplyResult?> RestoreLastConfirmedAsync(CancellationToken cancellationToken = default)
    {
        var last = _safety.LoadLastConfirmed();
        if (last is null)
        {
            return null;
        }

        var result = await ApplyAsync(last, cancellationToken).ConfigureAwait(false);
        _safety.ClearPending();
        return result;
    }

    private async Task<List<string>> RunStepsAsync(Profile profile, CancellationToken cancellationToken)
    {
        var messages = new List<string>();
        var inventory = new DisplayEnumerator(_config, _modes).Enumerate();
        foreach (var step in _steps)
        {
            messages.AddRange(await step.ApplyAsync(profile, inventory, cancellationToken).ConfigureAwait(false));
        }

        return messages;
    }
}
