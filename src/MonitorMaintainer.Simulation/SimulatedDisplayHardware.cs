using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;

namespace MonitorMaintainer.Simulation;

/// <summary>
/// Replays a <see cref="HardwareFixture"/> through the display API abstractions.
/// Faults can be injected to exercise error handling.
/// </summary>
public sealed class SimulatedDisplayHardware : IDisplayConfigApi, IDisplayModeApi
{
    private readonly object _gate = new();
    private List<RawDisplayPath> _paths;
    private Dictionary<(AdapterId, uint), FixtureTarget> _targets;
    private Dictionary<(AdapterId, uint), FixtureSource> _sources;
    private int _rebootCount;

    public SimulatedDisplayHardware(HardwareFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        Fixture = fixture;
        _paths = [.. fixture.Paths];
        _targets = fixture.Targets.ToDictionary(t => (t.Adapter, t.TargetId));
        _sources = fixture.Sources.ToDictionary(s => (s.Adapter, s.SourceId));
    }

    public HardwareFixture Fixture { get; }

    /// <summary>When set, <see cref="QueryPaths"/> fails like a denied Windows call.</summary>
    public int? QueryErrorCode { get; set; }

    /// <summary>When true, HDR information cannot be read.</summary>
    public bool HideAdvancedColor { get; set; }

    /// <summary>Simulates a reboot: every adapter gets a new LUID, device paths stay the same.</summary>
    public void SimulateReboot()
    {
        lock (_gate)
        {
            _rebootCount++;
            var shift = (uint)(_rebootCount * 0x1000);
            AdapterId Map(AdapterId a) => new(a.LowPart + shift, a.HighPart);

            _paths = [.. Fixture.Paths.Select(p => p with { SourceAdapter = Map(p.SourceAdapter), TargetAdapter = Map(p.TargetAdapter) })];
            _targets = Fixture.Targets.Select(t => t with { Adapter = Map(t.Adapter) }).ToDictionary(t => (t.Adapter, t.TargetId));
            _sources = Fixture.Sources.Select(s => s with { Adapter = Map(s.Adapter) }).ToDictionary(s => (s.Adapter, s.SourceId));
        }
    }

    public IReadOnlyList<RawDisplayPath> QueryPaths(bool activeOnly)
    {
        lock (_gate)
        {
            if (QueryErrorCode is { } code)
            {
                throw new DisplayApiException("QueryDisplayConfig", code);
            }

            return activeOnly ? [.. _paths.Where(p => p.IsActive)] : [.. _paths];
        }
    }

    public RawTargetName? GetTargetName(AdapterId adapter, uint targetId)
    {
        lock (_gate)
        {
            return _targets.TryGetValue((adapter, targetId), out var target) ? target.Name : null;
        }
    }

    public string? GetSourceGdiName(AdapterId adapter, uint sourceId)
    {
        lock (_gate)
        {
            return _sources.TryGetValue((adapter, sourceId), out var source) ? source.GdiDeviceName : null;
        }
    }

    public RawAdvancedColor? GetAdvancedColor(AdapterId adapter, uint targetId)
    {
        lock (_gate)
        {
            if (HideAdvancedColor)
            {
                return null;
            }

            return _targets.TryGetValue((adapter, targetId), out var target) ? target.AdvancedColor : null;
        }
    }

    public RawDisplayMode? GetCurrentMode(string gdiDeviceName)
    {
        lock (_gate)
        {
            return FindSource(gdiDeviceName)?.CurrentMode;
        }
    }

    public IReadOnlyList<RawDisplayMode> GetSupportedModes(string gdiDeviceName)
    {
        lock (_gate)
        {
            return FindSource(gdiDeviceName)?.SupportedModes ?? [];
        }
    }

    private FixtureSource? FindSource(string gdiDeviceName) =>
        _sources.Values.FirstOrDefault(s => string.Equals(s.GdiDeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase));
}
