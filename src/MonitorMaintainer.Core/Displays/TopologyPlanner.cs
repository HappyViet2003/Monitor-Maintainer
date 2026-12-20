using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Displays;

/// <summary>Chooses a GPU source (desktop) for every monitor that should be switched on.</summary>
public static class TopologyPlanner
{
    /// <summary>
    /// Assigns a distinct source to each target. Prefers the source a monitor already uses,
    /// then free sources, and re-arranges earlier choices if necessary (bipartite matching).
    /// </summary>
    /// <returns>The paths to activate, in target order, or <c>null</c> if the GPU cannot drive all targets at once.</returns>
    public static IReadOnlyList<PathSelection>? Plan(IReadOnlyList<RawDisplayPath> allPaths, IReadOnlyList<(AdapterId Adapter, uint TargetId)> targets)
    {
        ArgumentNullException.ThrowIfNull(allPaths);
        ArgumentNullException.ThrowIfNull(targets);

        var candidates = targets
            .Select(t => allPaths
                .Where(p => p.TargetAdapter == t.Adapter && p.TargetId == t.TargetId)
                .OrderByDescending(p => p.IsActive)
                .ThenBy(p => p.SourceId)
                .ToList())
            .ToList();

        var owner = new Dictionary<(AdapterId, uint), int>();
        for (var target = 0; target < targets.Count; target++)
        {
            if (!TryAssign(target, candidates, owner, []))
            {
                return null;
            }
        }

        var chosen = owner.ToDictionary(kv => kv.Value, kv => kv.Key);
        return [.. targets.Select((t, i) => new PathSelection(chosen[i].Item1, chosen[i].Item2, t.Adapter, t.TargetId))];
    }

    /// <summary>True when exactly these paths are active already, so no topology change is needed.</summary>
    public static bool IsCurrent(IReadOnlyList<RawDisplayPath> allPaths, IReadOnlyList<PathSelection> selections)
    {
        ArgumentNullException.ThrowIfNull(allPaths);
        ArgumentNullException.ThrowIfNull(selections);

        var active = allPaths
            .Where(p => p.IsActive)
            .Select(p => new PathSelection(p.SourceAdapter, p.SourceId, p.TargetAdapter, p.TargetId))
            .ToHashSet();
        return active.SetEquals(selections);
    }

    private static bool TryAssign(int target, List<List<RawDisplayPath>> candidates, Dictionary<(AdapterId, uint), int> owner, HashSet<(AdapterId, uint)> visited)
    {
        foreach (var path in candidates[target])
        {
            var source = (path.SourceAdapter, path.SourceId);
            if (!owner.ContainsKey(source))
            {
                owner[source] = target;
                return true;
            }
        }

        foreach (var path in candidates[target])
        {
            var source = (path.SourceAdapter, path.SourceId);
            if (visited.Add(source) && TryAssign(owner[source], candidates, owner, visited))
            {
                owner[source] = target;
                return true;
            }
        }

        return false;
    }
}
