namespace MonitorMaintainer.Core.Displays;

/// <summary>A setup entry resolved to a connected monitor.</summary>
public sealed record MonitorAssignment(DisplaySetupEntry Entry, MonitorInfo Monitor);

/// <summary>A setup entry that fits several identical monitors; the user has to choose.</summary>
public sealed record AmbiguousMonitor(DisplaySetupEntry Entry, IReadOnlyList<MonitorInfo> Candidates);

/// <summary>Result of resolving a setup against the connected monitors.</summary>
public sealed record MonitorMatch(
    IReadOnlyList<MonitorAssignment> Assigned,
    IReadOnlyList<DisplaySetupEntry> Missing,
    IReadOnlyList<AmbiguousMonitor> Ambiguous);

/// <summary>
/// Resolves setup entries to connected monitors: exact device path first (same connector),
/// then a unique EDID id (monitor moved to another connector). Never guesses between identical monitors.
/// </summary>
public static class MonitorMatcher
{
    public static MonitorMatch Match(DisplaySetup setup, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(inventory);

        var used = new HashSet<MonitorInfo>(ReferenceEqualityComparer.Instance);
        var byPath = new Dictionary<DisplaySetupEntry, MonitorInfo>(ReferenceEqualityComparer.Instance);

        foreach (var entry in setup.Displays)
        {
            var monitor = inventory.FindByDevicePath(entry.Monitor.DevicePath);
            if (monitor is not null && used.Add(monitor))
            {
                byPath[entry] = monitor;
            }
        }

        var assigned = new List<MonitorAssignment>();
        var missing = new List<DisplaySetupEntry>();
        var ambiguous = new List<AmbiguousMonitor>();

        foreach (var entry in setup.Displays)
        {
            if (byPath.TryGetValue(entry, out var exact))
            {
                assigned.Add(new MonitorAssignment(entry, exact));
                continue;
            }

            var candidates = string.IsNullOrWhiteSpace(entry.Monitor.EdidId)
                ? []
                : inventory.Monitors
                    .Where(m => !used.Contains(m) && string.Equals(m.Identity.EdidId, entry.Monitor.EdidId, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            switch (candidates.Count)
            {
                case 0:
                    missing.Add(entry);
                    break;
                case 1:
                    used.Add(candidates[0]);
                    assigned.Add(new MonitorAssignment(entry, candidates[0]));
                    break;
                default:
                    ambiguous.Add(new AmbiguousMonitor(entry, candidates));
                    break;
            }
        }

        return new MonitorMatch(assigned, missing, ambiguous);
    }
}
