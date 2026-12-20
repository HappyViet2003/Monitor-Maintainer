using System.Text.RegularExpressions;
using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Diagnostics;

/// <summary>Records the raw display API answers of the current machine.</summary>
public static partial class HardwareFixtureRecorder
{
    private const int TrueColorBitsPerPixel = 32;

    public static HardwareFixture Record(IDisplayConfigApi config, IDisplayModeApi modes, string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modes);

        var paths = config.QueryPaths(activeOnly: false);

        var targets = paths
            .Select(p => (p.TargetAdapter, p.TargetId))
            .Distinct()
            .Select(t => new FixtureTarget(t.TargetAdapter, t.TargetId, config.GetTargetName(t.TargetAdapter, t.TargetId), config.GetAdvancedColor(t.TargetAdapter, t.TargetId)))
            .ToList();

        var activeSources = paths.Where(p => p.IsActive).Select(p => (p.SourceAdapter, p.SourceId)).ToHashSet();
        var sources = paths
            .Select(p => (p.SourceAdapter, p.SourceId))
            .Distinct()
            .Select(s =>
            {
                var gdi = config.GetSourceGdiName(s.SourceAdapter, s.SourceId);
                var isActive = activeSources.Contains(s);
                return new FixtureSource(
                    s.SourceAdapter,
                    s.SourceId,
                    gdi,
                    isActive && gdi is not null ? modes.GetCurrentMode(gdi) : null,
                    isActive && gdi is not null
                        ? [.. modes.GetSupportedModes(gdi).Where(m => m.BitsPerPixel == TrueColorBitsPerPixel && m.Orientation == 0).Distinct()]
                        : []);
            })
            .ToList();

        return new HardwareFixture(HardwareFixture.CurrentSchemaVersion, notes, paths, targets, sources, []);
    }

    /// <summary>
    /// Removes machine-specific values before a fixture is committed: adapter LUIDs are renumbered
    /// and the PnP instance part of device paths is replaced (connector UIDs are kept).
    /// </summary>
    public static HardwareFixture Sanitize(HardwareFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        var adapters = fixture.Paths.SelectMany(p => new[] { p.SourceAdapter, p.TargetAdapter })
            .Concat(fixture.Targets.Select(t => t.Adapter))
            .Concat(fixture.Sources.Select(s => s.Adapter))
            .Distinct()
            .Select((adapter, index) => (adapter, replacement: new AdapterId((uint)index + 1, 0)))
            .ToDictionary(x => x.adapter, x => x.replacement);

        return fixture with
        {
            Paths = [.. fixture.Paths.Select(p => p with { SourceAdapter = adapters[p.SourceAdapter], TargetAdapter = adapters[p.TargetAdapter] })],
            Targets = [.. fixture.Targets.Select(t => t with
            {
                Adapter = adapters[t.Adapter],
                Name = t.Name is null ? null : t.Name with { DevicePath = SanitizeDevicePath(t.Name.DevicePath) },
            })],
            Sources = [.. fixture.Sources.Select(s => s with { Adapter = adapters[s.Adapter] })],
            InactiveMonitorModes = [.. fixture.InactiveMonitorModes.Select(m => m with { DevicePath = SanitizeDevicePath(m.DevicePath) })],
        };
    }

    /// <summary><c>\\?\DISPLAY#AOC2702#5&amp;1609dba8&amp;0&amp;UID37123#{...}</c> → <c>...#0&amp;00000000&amp;0&amp;UID37123#...</c></summary>
    public static string SanitizeDevicePath(string devicePath) =>
        InstancePattern().Replace(devicePath, "#0&00000000&0&$1#");

    [GeneratedRegex(@"#[0-9A-Fa-f]+&[0-9A-Fa-f]+&[0-9A-Fa-f]+&(UID\d+)#", RegexOptions.CultureInvariant)]
    private static partial Regex InstancePattern();
}
