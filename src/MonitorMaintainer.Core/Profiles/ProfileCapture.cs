using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>Describes the current state of all monitors and steps as a profile.</summary>
public sealed class ProfileCapture(IDisplayConfigApi config, IDisplayModeApi modes, IReadOnlyList<IProfileStep> steps)
{
    public Profile Capture(string name)
    {
        var inventory = new DisplayEnumerator(config, modes).Enumerate();
        var setup = DisplaySetup.FromInventory(inventory);
        var profile = new Profile
        {
            Name = name,
            Displays = [.. setup.Displays.Select(d => new ProfileDisplay(d.Monitor, d.Width, d.Height, d.RefreshHz, d.X, d.Y, d.IsPrimary))],
        };

        return steps.Aggregate(profile, (current, step) => step.Capture(current, inventory));
    }
}
