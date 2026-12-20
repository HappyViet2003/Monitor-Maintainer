using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>A profile display resolved to a connected monitor.</summary>
public sealed record ResolvedDisplay(ProfileDisplay Display, MonitorInfo Monitor);

/// <summary>Helpers for profile steps that work per monitor.</summary>
public static class ProfileMonitors
{
    /// <summary>Profile displays whose monitor is connected (identical monitors that cannot be told apart are left out).</summary>
    public static IReadOnlyList<ResolvedDisplay> Resolve(Profile profile, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(inventory);
        var match = MonitorMatcher.Match(profile.ToDisplaySetup(), inventory);
        return
        [
            .. profile.Displays
                .Select(d => (Display: d, Assignment: match.Assigned.FirstOrDefault(a => a.Entry.Monitor == d.Monitor)))
                .Where(x => x.Assignment is not null)
                .Select(x => new ResolvedDisplay(x.Display, x.Assignment!.Monitor)),
        ];
    }

    /// <summary>Replaces the display entry of <paramref name="monitor"/> with <paramref name="update"/>.</summary>
    public static Profile Update(Profile profile, MonitorRef monitor, Func<ProfileDisplay, ProfileDisplay> update)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(update);
        return profile with { Displays = [.. profile.Displays.Select(d => d.Monitor == monitor ? update(d) : d)] };
    }

    /// <summary>The source (GPU output) currently driving an active monitor.</summary>
    public static (AdapterId Adapter, uint SourceId)? SourceOf(IDisplayConfigApi config, MonitorInfo monitor)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(monitor);
        var path = config.QueryPaths(activeOnly: true)
            .FirstOrDefault(p => p.TargetAdapter == monitor.Adapter && p.TargetId == monitor.TargetId);
        return path is null ? null : (path.SourceAdapter, path.SourceId);
    }
}
