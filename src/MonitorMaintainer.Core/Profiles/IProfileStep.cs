using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>
/// One optional part of a profile that is applied after the monitors are switched
/// (HDR, scaling, NVIDIA color, sound). Steps never throw for expected problems; they report them.
/// </summary>
public interface IProfileStep
{
    /// <summary>Adds the current values of this step to a profile captured from the current state.</summary>
    Profile Capture(Profile profile, DisplayInventory inventory);

    /// <summary>Applies the step after the monitors were switched.</summary>
    /// <returns>Hints about anything that could not be applied exactly.</returns>
    Task<IReadOnlyList<string>> ApplyAsync(Profile profile, DisplayInventory inventory, CancellationToken cancellationToken);
}
