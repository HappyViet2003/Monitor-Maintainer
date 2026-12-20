using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>Finds the profile that matches what is currently on screen.</summary>
public static class ActiveProfile
{
    public static Profile? Find(IEnumerable<Profile> profiles, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(inventory);
        return profiles.FirstOrDefault(p => Matches(p, inventory));
    }

    public static bool Matches(Profile profile, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(inventory);

        var match = MonitorMatcher.Match(profile.ToDisplaySetup(), inventory);
        if (match.Missing.Count > 0 || match.Ambiguous.Count > 0 || match.Assigned.Count != inventory.Active.Count())
        {
            return false;
        }

        var normalized = DisplaySetup.NormalizeLayout([.. match.Assigned.Select(a => a.Entry)]);
        return match.Assigned.Select((a, i) => (a.Monitor, Entry: normalized[i])).All(x =>
            x.Monitor.IsActive
            && x.Monitor.CurrentMode is { } mode
            && mode.Width == x.Entry.Width
            && mode.Height == x.Entry.Height
            && Math.Abs(mode.RefreshHz - x.Entry.RefreshHz) <= 1
            && x.Monitor.Position == x.Entry.Position);
    }
}
