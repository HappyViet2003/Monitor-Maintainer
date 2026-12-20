using System.Globalization;
using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Displays;

/// <summary>How applying a setup ended.</summary>
public enum ApplyOutcome
{
    /// <summary>Everything was applied and verified.</summary>
    Applied,

    /// <summary>Applied, but something was skipped or Windows chose different values.</summary>
    PartiallyApplied,

    /// <summary>Nothing changed: identical monitors have to be assigned by the user first.</summary>
    NeedsAssignment,

    /// <summary>Nothing changed (or the previous state was restored).</summary>
    Failed,
}

/// <summary>Result of applying a setup.</summary>
/// <param name="Previous">
/// The state before the change, for the safety countdown. <c>null</c> when nothing is left changed.
/// </param>
public sealed record DisplayApplyResult(
    ApplyOutcome Outcome,
    IReadOnlyList<string> Messages,
    RawDisplayConfig? Previous,
    IReadOnlyList<AmbiguousMonitor> Ambiguous);

/// <summary>
/// Applies a <see cref="DisplaySetup"/>: resolve monitors, check modes, capture the current state,
/// switch the topology, set modes and positions, read back. Any failure restores the captured state.
/// </summary>
public sealed class DisplaySetupApplier
{
    private const int RefreshToleranceHz = 1;

    private readonly IDisplayConfigApi _config;
    private readonly IDisplayModeApi _modes;
    private readonly DisplayEnumerator _enumerator;

    public DisplaySetupApplier(IDisplayConfigApi config, IDisplayModeApi modes)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modes);
        _config = config;
        _modes = modes;
        _enumerator = new DisplayEnumerator(config, modes);
    }

    /// <exception cref="DisplayApiException">The current configuration could not be read; nothing was changed.</exception>
    public DisplayApplyResult Apply(DisplaySetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        var before = _enumerator.Enumerate();
        var match = MonitorMatcher.Match(setup, before);

        if (match.Ambiguous.Count > 0)
        {
            return new DisplayApplyResult(
                ApplyOutcome.NeedsAssignment,
                [.. match.Ambiguous.Select(a => Text($"Mehrere baugleiche Bildschirme passen zu „{a.Entry.Monitor.Name}“. Bitte zuordnen."))],
                null,
                match.Ambiguous);
        }

        var warnings = match.Missing
            .Select(m => Text($"„{m.Monitor.Name}“ ist nicht angeschlossen und wurde übersprungen."))
            .ToList();

        if (match.Assigned.Count == 0)
        {
            return Failed([.. warnings, "Keiner der Bildschirme des Setups ist angeschlossen."]);
        }

        foreach (var assignment in match.Assigned)
        {
            if (Unsupported(assignment.Monitor, assignment.Entry.Mode) is { } problem)
            {
                return Failed([problem]);
            }
        }

        var selections = TopologyPlanner.Plan(
            _config.QueryPaths(activeOnly: false),
            [.. match.Assigned.Select(a => (a.Monitor.Adapter, a.Monitor.TargetId))]);
        if (selections is null)
        {
            return Failed(["Die Grafikkarte kann diese Bildschirme nicht gleichzeitig ansteuern."]);
        }

        var normalized = Normalize(match.Assigned);
        var snapshot = _config.CaptureConfig();

        try
        {
            if (!TopologyPlanner.IsCurrent(_config.QueryPaths(activeOnly: false), selections))
            {
                _config.SetActivePaths(selections);
            }

            var changes = PlanModes(normalized);
            if (changes.Count > 0)
            {
                _modes.ApplyModes(changes);
            }
        }
        catch (Exception ex) when (ex is DisplayApiException or ApplyAbortedException)
        {
            return Rollback(snapshot, ex is DisplayApiException
                ? Text($"Umschalten fehlgeschlagen: {ex.Message}")
                : ex.Message);
        }

        warnings.AddRange(Verify(_enumerator.Enumerate(), normalized));
        return new DisplayApplyResult(
            warnings.Count == 0 ? ApplyOutcome.Applied : ApplyOutcome.PartiallyApplied,
            warnings,
            snapshot,
            []);
    }

    /// <summary>Restores a state returned in <see cref="DisplayApplyResult.Previous"/>.</summary>
    /// <exception cref="DisplayApiException">Windows rejected the configuration (e.g. after a reboot).</exception>
    public void Restore(RawDisplayConfig previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        _config.RestoreConfig(previous);
    }

    private static List<MonitorAssignment> Normalize(IReadOnlyList<MonitorAssignment> assigned)
    {
        var entries = DisplaySetup.NormalizeLayout([.. assigned.Select(a => a.Entry)]);
        return [.. assigned.Select((a, i) => a with { Entry = entries[i] })];
    }

    private List<ModeChange> PlanModes(List<MonitorAssignment> assignments)
    {
        var afterTopology = _enumerator.Enumerate();
        var changes = new List<ModeChange>();

        foreach (var (entry, planned) in assignments)
        {
            var monitor = afterTopology.FindByDevicePath(planned.Identity.DevicePath);
            if (monitor?.GdiDeviceName is null)
            {
                throw new ApplyAbortedException(Text($"„{entry.Monitor.Name}“ konnte nicht eingeschaltet werden."));
            }

            if (Unsupported(monitor, entry.Mode) is { } problem)
            {
                throw new ApplyAbortedException(problem);
            }

            if (IsInPlace(monitor, entry))
            {
                // Every mode commit makes the monitor go black for a moment, even with identical values.
                continue;
            }

            changes.Add(new ModeChange(monitor.GdiDeviceName, entry.Width, entry.Height, entry.RefreshHz, entry.X, entry.Y, entry.IsPrimary));
        }

        // Windows wants the primary monitor first.
        return [.. changes.OrderByDescending(c => c.IsPrimary)];
    }

    /// <summary>
    /// True when the monitor already shows exactly this mode at this position (after the topology change
    /// Windows often restores the saved mode by itself). Refresh rates must match exactly: GDI lists
    /// e.g. 59 and 60 Hz as different modes.
    /// </summary>
    private static bool IsInPlace(MonitorInfo monitor, DisplaySetupEntry entry) =>
        monitor.CurrentMode == entry.Mode
        && monitor.Position == entry.Position
        && monitor.IsPrimary == entry.IsPrimary;

    private static string? Unsupported(MonitorInfo monitor, DisplayMode mode) =>
        monitor.SupportedModes.Count > 0 && !monitor.SupportedModes.Contains(mode)
            ? Text($"„{monitor.Name}“ unterstützt {mode} nicht.")
            : null;

    private static List<string> Verify(DisplayInventory after, List<MonitorAssignment> expected)
    {
        var problems = new List<string>();
        var wanted = expected.Select(a => a.Monitor.Identity.DevicePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

        problems.AddRange(after.Active
            .Where(m => !wanted.Contains(m.Identity.DevicePath))
            .Select(m => Text($"„{m.Name}“ ist noch eingeschaltet.")));

        foreach (var (entry, planned) in expected)
        {
            var actual = after.FindByDevicePath(planned.Identity.DevicePath);
            if (actual is not { IsActive: true, CurrentMode: not null })
            {
                problems.Add(Text($"„{entry.Monitor.Name}“ ist nicht eingeschaltet."));
                continue;
            }

            var mode = actual.CurrentMode;
            if (mode.Width != entry.Width || mode.Height != entry.Height)
            {
                problems.Add(Text($"„{entry.Monitor.Name}“: {mode.Width}x{mode.Height} statt {entry.Width}x{entry.Height}."));
            }

            if (Math.Abs(mode.RefreshHz - entry.RefreshHz) > RefreshToleranceHz)
            {
                problems.Add(Text($"„{entry.Monitor.Name}“: {mode.RefreshHz} Hz statt {entry.RefreshHz} Hz."));
            }

            if (actual.Position != entry.Position)
            {
                problems.Add(Text($"„{entry.Monitor.Name}“: Position {actual.Position} statt {entry.Position}."));
            }

            if (entry.IsPrimary && !actual.IsPrimary)
            {
                problems.Add(Text($"„{entry.Monitor.Name}“ ist nicht der Hauptbildschirm."));
            }
        }

        return problems;
    }

    private DisplayApplyResult Rollback(RawDisplayConfig snapshot, string reason)
    {
        try
        {
            _config.RestoreConfig(snapshot);
            return Failed([reason, "Der vorherige Zustand wurde wiederhergestellt."]);
        }
        catch (DisplayApiException ex)
        {
            return new DisplayApplyResult(
                ApplyOutcome.Failed,
                [reason, Text($"Der vorherige Zustand konnte nicht wiederhergestellt werden: {ex.Message}")],
                snapshot,
                []);
        }
    }

    private static DisplayApplyResult Failed(IReadOnlyList<string> messages) =>
        new(ApplyOutcome.Failed, messages, null, []);

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private sealed class ApplyAbortedException(string message) : Exception(message);
}
