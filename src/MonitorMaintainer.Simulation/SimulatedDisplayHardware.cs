using System.Text.Json;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;

namespace MonitorMaintainer.Simulation;

/// <summary>
/// Replays a <see cref="HardwareFixture"/> through the display API abstractions and simulates
/// topology and mode changes like Windows does. Faults can be injected to exercise error handling.
/// </summary>
/// <remarks>
/// State is kept with the fixture's adapter ids; <see cref="SimulateReboot"/> only changes the ids seen from outside.
/// </remarks>
public sealed class SimulatedDisplayHardware : IDisplayConfigApi, IDisplayModeApi, IDisplayExtrasApi
{
    public const string SnapshotFormat = "simulation-v1";

    private const int ErrorInvalidParameter = 87;
    private const int DispChangeBadMode = -2;
    private const int TrueColor = 32;

    private readonly object _gate = new();
    private readonly List<RawDisplayPath> _paths;
    private readonly Dictionary<(AdapterId, uint), FixtureTarget> _targets;
    private readonly Dictionary<(AdapterId, uint), FixtureSource> _sources;
    private readonly Dictionary<(AdapterId, uint), RawDisplayMode> _currentModes = [];
    private readonly Dictionary<string, IReadOnlyList<RawDisplayMode>> _monitorModes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(AdapterId, uint), int> _dpiRelative = [];
    private int _rebootCount;

    public SimulatedDisplayHardware(HardwareFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        Fixture = fixture;
        _paths = [.. fixture.Paths];
        _targets = fixture.Targets.ToDictionary(t => (t.Adapter, t.TargetId));
        _sources = fixture.Sources.ToDictionary(s => (s.Adapter, s.SourceId));

        foreach (var path in _paths.Where(p => p.IsActive))
        {
            var source = _sources.GetValueOrDefault((path.SourceAdapter, path.SourceId));
            if (source?.CurrentMode is { } mode)
            {
                _currentModes[(path.SourceAdapter, path.SourceId)] = mode;
            }

            if (DevicePathOf(path.TargetAdapter, path.TargetId) is { } devicePath && source is not null)
            {
                _monitorModes[devicePath] = source.SupportedModes;
            }
        }

        foreach (var inactive in fixture.InactiveMonitorModes)
        {
            _monitorModes.TryAdd(inactive.DevicePath, inactive.SupportedModes);
        }
    }

    public HardwareFixture Fixture { get; }

    /// <summary>When set, <see cref="QueryPaths"/> fails like a denied Windows call.</summary>
    public int? QueryErrorCode { get; set; }

    /// <summary>When true, HDR information cannot be read.</summary>
    public bool HideAdvancedColor { get; set; }

    /// <summary>When set, <see cref="SetActivePaths"/> fails with this error code.</summary>
    public int? SetPathsErrorCode { get; set; }

    /// <summary>When set, <see cref="ApplyModes"/> fails with this error code.</summary>
    public int? ApplyModesErrorCode { get; set; }

    /// <summary>When set, <see cref="RestoreConfig"/> fails with this error code.</summary>
    public int? RestoreErrorCode { get; set; }

    /// <summary>Simulates a driver that accepts resolution and position but keeps the old refresh rate.</summary>
    public bool IgnoreRefreshRateChanges { get; set; }

    /// <summary>Number of topology changes (to verify that nothing flickers needlessly).</summary>
    public int SetActivePathsCalls { get; private set; }

    /// <summary>Number of mode commits.</summary>
    public int ApplyModesCalls { get; private set; }

    private uint Shift => (uint)(_rebootCount * 0x1000);

    /// <summary>Simulates a reboot: every adapter gets a new LUID, device paths and state stay the same.</summary>
    public void SimulateReboot()
    {
        lock (_gate)
        {
            _rebootCount++;
        }
    }

    /// <summary>Connects a second monitor of the same model (same EDID id) next to an existing one.</summary>
    /// <returns>The device path of the new monitor.</returns>
    /// <summary>Sets whether a monitor supports HDR (HDR starts switched off), e.g. to model the TV whose recording has no HDR data.</summary>
    public void SetHdrSupport(string friendlyName, bool supported)
    {
        lock (_gate)
        {
            var original = _targets.Values.FirstOrDefault(t => string.Equals(t.Name?.FriendlyName, friendlyName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"Kein Bildschirm \"{friendlyName}\" in der Aufnahme.", nameof(friendlyName));
            _targets[(original.Adapter, original.TargetId)] = original with { AdvancedColor = new RawAdvancedColor(supported, false, supported ? 10 : 8) };
        }
    }

    public string AddIdenticalMonitor(string friendlyName)
    {
        lock (_gate)
        {
            var original = _targets.Values.FirstOrDefault(t => string.Equals(t.Name?.FriendlyName, friendlyName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"Kein Bildschirm \"{friendlyName}\" in der Aufnahme.", nameof(friendlyName));
            var name = original.Name!;
            var newId = _targets.Keys.Where(k => k.Item1 == original.Adapter).Max(k => k.Item2) + 1;
            var devicePath = name.DevicePath.Replace($"UID{original.TargetId}", $"UID{newId}", StringComparison.OrdinalIgnoreCase);

            _targets[(original.Adapter, newId)] = original with
            {
                TargetId = newId,
                Name = name with { DevicePath = devicePath, ConnectorInstance = name.ConnectorInstance + 1 },
            };

            foreach (var sourceId in _sources.Keys.Where(k => k.Item1 == original.Adapter).Select(k => k.Item2))
            {
                _paths.Add(new RawDisplayPath(original.Adapter, sourceId, original.Adapter, newId, false, true, 0, 0, name.OutputTechnology));
            }

            if (_monitorModes.TryGetValue(name.DevicePath, out var modes))
            {
                _monitorModes[devicePath] = modes;
            }

            return devicePath;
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

            return [.. _paths
                .Where(p => !activeOnly || p.IsActive)
                .Select(p => p with { SourceAdapter = Out(p.SourceAdapter), TargetAdapter = Out(p.TargetAdapter) })];
        }
    }

    public RawTargetName? GetTargetName(AdapterId adapter, uint targetId)
    {
        lock (_gate)
        {
            return _targets.TryGetValue((In(adapter), targetId), out var target) ? target.Name : null;
        }
    }

    public string? GetSourceGdiName(AdapterId adapter, uint sourceId)
    {
        lock (_gate)
        {
            return _sources.TryGetValue((In(adapter), sourceId), out var source) ? source.GdiDeviceName : null;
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

            return _targets.TryGetValue((In(adapter), targetId), out var target) ? target.AdvancedColor : null;
        }
    }

    public RawDisplayMode? GetCurrentMode(string gdiDeviceName)
    {
        lock (_gate)
        {
            return FindSource(gdiDeviceName) is { } key ? _currentModes.GetValueOrDefault(key) : null;
        }
    }

    public IReadOnlyList<RawDisplayMode> GetSupportedModes(string gdiDeviceName)
    {
        lock (_gate)
        {
            return FindSource(gdiDeviceName) is { } key ? ModesOfSource(key) : [];
        }
    }

    public RawDisplayConfig CaptureConfig()
    {
        lock (_gate)
        {
            var snapshot = new SimulationSnapshot(
                _rebootCount,
                [.. _paths.Where(p => p.IsActive).Select(p => new PathSelection(p.SourceAdapter, p.SourceId, p.TargetAdapter, p.TargetId))],
                [.. _currentModes.Select(kv => new SourceMode(kv.Key.Item1, kv.Key.Item2, kv.Value))]);
            return new RawDisplayConfig(SnapshotFormat, JsonSerializer.SerializeToUtf8Bytes(snapshot));
        }
    }

    public void RestoreConfig(RawDisplayConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        SimulationSnapshot snapshot;
        try
        {
            snapshot = config.Format == SnapshotFormat
                ? JsonSerializer.Deserialize<SimulationSnapshot>(config.Data) ?? throw new JsonException()
                : throw new ArgumentException($"Unbekanntes Snapshot-Format \"{config.Format}\".", nameof(config));
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Der Snapshot ist beschädigt.", nameof(config), ex);
        }

        lock (_gate)
        {
            if (RestoreErrorCode is { } code)
            {
                throw new DisplayApiException("SetDisplayConfig", code);
            }

            if (snapshot.RebootCount != _rebootCount)
            {
                throw new DisplayApiException("SetDisplayConfig", ErrorInvalidParameter); // Stale adapter LUIDs.
            }

            var active = snapshot.Active.ToHashSet();
            for (var i = 0; i < _paths.Count; i++)
            {
                var p = _paths[i];
                _paths[i] = p with { IsActive = active.Contains(new PathSelection(p.SourceAdapter, p.SourceId, p.TargetAdapter, p.TargetId)) };
            }

            _currentModes.Clear();
            foreach (var mode in snapshot.Modes)
            {
                _currentModes[(mode.Adapter, mode.SourceId)] = mode.Mode;
            }
        }
    }

    public void SetActivePaths(IReadOnlyList<PathSelection> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        lock (_gate)
        {
            if (SetPathsErrorCode is { } code)
            {
                throw new DisplayApiException("SetDisplayConfig", code);
            }

            var wanted = paths.Select(p => p with { SourceAdapter = In(p.SourceAdapter), TargetAdapter = In(p.TargetAdapter) }).ToList();
            var valid = wanted.Count > 0
                && wanted.Select(p => (p.SourceAdapter, p.SourceId)).Distinct().Count() == wanted.Count
                && wanted.Select(p => (p.TargetAdapter, p.TargetId)).Distinct().Count() == wanted.Count
                && wanted.All(w => _paths.Any(p => p.TargetAvailable && Same(p, w)));
            if (!valid)
            {
                throw new DisplayApiException("SetDisplayConfig", ErrorInvalidParameter);
            }

            var previousTargets = _paths.Where(p => p.IsActive).ToDictionary(p => (p.SourceAdapter, p.SourceId), p => (p.TargetAdapter, p.TargetId));
            for (var i = 0; i < _paths.Count; i++)
            {
                _paths[i] = _paths[i] with { IsActive = wanted.Any(w => Same(_paths[i], w)) };
            }

            var kept = new Dictionary<(AdapterId, uint), RawDisplayMode>();
            var added = new List<PathSelection>();
            foreach (var path in wanted)
            {
                var source = (path.SourceAdapter, path.SourceId);
                if (previousTargets.GetValueOrDefault(source) == (path.TargetAdapter, path.TargetId) && _currentModes.TryGetValue(source, out var mode))
                {
                    kept[source] = mode;
                }
                else
                {
                    added.Add(path);
                }
            }

            _currentModes.Clear();
            foreach (var (source, mode) in kept)
            {
                _currentModes[source] = mode;
            }

            foreach (var path in added)
            {
                var right = _currentModes.Values.Select(m => m.PositionX + m.Width).DefaultIfEmpty(0).Max();
                var mode = DefaultMode(DevicePathOf(path.TargetAdapter, path.TargetId));
                _currentModes[(path.SourceAdapter, path.SourceId)] = mode with { PositionX = right, PositionY = 0 };
            }

            EnsurePrimaryAtOrigin();
            SetActivePathsCalls++;
        }
    }

    public void ApplyModes(IReadOnlyList<ModeChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        lock (_gate)
        {
            if (ApplyModesErrorCode is { } code)
            {
                throw new DisplayApiException("ChangeDisplaySettingsEx", code);
            }

            var resolved = new List<((AdapterId, uint) Source, ModeChange Change)>();
            foreach (var change in changes)
            {
                var source = FindSource(change.GdiDeviceName);
                if (source is not { } key
                    || !_currentModes.ContainsKey(key)
                    || !ModesOfSource(key).Any(m => m.Width == change.Width && m.Height == change.Height && m.RefreshHz == change.RefreshHz))
                {
                    throw new DisplayApiException("ChangeDisplaySettingsEx", DispChangeBadMode);
                }

                resolved.Add((key, change));
            }

            foreach (var (source, change) in resolved)
            {
                var hz = IgnoreRefreshRateChanges ? _currentModes[source].RefreshHz : change.RefreshHz;
                _currentModes[source] = new RawDisplayMode(change.Width, change.Height, hz, TrueColor, change.PositionX, change.PositionY, 0);
            }

            EnsurePrimaryAtOrigin();
            ApplyModesCalls++;
        }
    }

    private static bool Same(RawDisplayPath p, PathSelection s) =>
        p.SourceAdapter == s.SourceAdapter && p.SourceId == s.SourceId && p.TargetAdapter == s.TargetAdapter && p.TargetId == s.TargetId;

    private AdapterId Out(AdapterId adapter) => new(unchecked(adapter.LowPart + Shift), adapter.HighPart);

    private AdapterId In(AdapterId adapter) => new(unchecked(adapter.LowPart - Shift), adapter.HighPart);

    private string? DevicePathOf(AdapterId adapter, uint targetId) =>
        _targets.GetValueOrDefault((adapter, targetId))?.Name?.DevicePath;

    private (AdapterId, uint)? FindSource(string gdiDeviceName)
    {
        foreach (var (key, source) in _sources)
        {
            if (string.Equals(source.GdiDeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
            {
                return key;
            }
        }

        return null;
    }

    private IReadOnlyList<RawDisplayMode> ModesOfSource((AdapterId, uint) source)
    {
        var path = _paths.FirstOrDefault(p => p.IsActive && (p.SourceAdapter, p.SourceId) == source);
        var devicePath = path is null ? null : DevicePathOf(path.TargetAdapter, path.TargetId);
        return devicePath is not null && _monitorModes.TryGetValue(devicePath, out var modes) ? modes : [];
    }

    /// <summary>Like Windows: the native (largest) resolution, at 60 Hz when offered.</summary>
    private RawDisplayMode DefaultMode(string? devicePath)
    {
        var modes = devicePath is not null && _monitorModes.TryGetValue(devicePath, out var known)
            ? known.Where(m => m.BitsPerPixel == TrueColor).ToList()
            : [];
        if (modes.Count == 0)
        {
            return new RawDisplayMode(1024, 768, 60, TrueColor, 0, 0, 0);
        }

        var native = modes.MaxBy(m => (long)m.Width * m.Height)!;
        var atNative = modes.Where(m => m.Width == native.Width && m.Height == native.Height).ToList();
        return atNative.FirstOrDefault(m => m.RefreshHz == 60) ?? atNative.MaxBy(m => m.RefreshHz)!;
    }

    private void EnsurePrimaryAtOrigin()
    {
        if (_currentModes.Count == 0 || _currentModes.Values.Any(m => m.PositionX == 0 && m.PositionY == 0))
        {
            return;
        }

        var anchor = _currentModes.OrderBy(kv => kv.Key.Item2).First().Value;
        foreach (var key in _currentModes.Keys.ToList())
        {
            var mode = _currentModes[key];
            _currentModes[key] = mode with { PositionX = mode.PositionX - anchor.PositionX, PositionY = mode.PositionY - anchor.PositionY };
        }
    }

    /// <summary>When set, HDR and scaling changes fail with this error code.</summary>
    public int? ExtrasErrorCode { get; set; }

    /// <summary>When true, scaling changes are accepted but have no effect (read-back mismatch).</summary>
    public bool IgnoreScalingChanges { get; set; }

    public void SetHdr(AdapterId adapter, uint targetId, bool enabled)
    {
        lock (_gate)
        {
            var key = (In(adapter), targetId);
            if (ExtrasErrorCode is not null || !_targets.TryGetValue(key, out var target) || target.AdvancedColor is not { Supported: true } color)
            {
                throw new DisplayApiException("DisplayConfigSetDeviceInfo(HDR)", ExtrasErrorCode ?? ErrorInvalidParameter);
            }

            _targets[key] = target with { AdvancedColor = color with { Enabled = enabled } };
        }
    }

    public RawDpiScale? GetDpiScale(AdapterId adapter, uint sourceId)
    {
        lock (_gate)
        {
            var key = (In(adapter), sourceId);
            if (!_currentModes.TryGetValue(key, out var mode))
            {
                return null;
            }

            var (min, max) = DpiRange(mode.Width);
            return new RawDpiScale(min, _dpiRelative.GetValueOrDefault(key), max);
        }
    }

    public void SetDpiScale(AdapterId adapter, uint sourceId, int relative)
    {
        lock (_gate)
        {
            var key = (In(adapter), sourceId);
            if (ExtrasErrorCode is not null || !_currentModes.TryGetValue(key, out var mode))
            {
                throw new DisplayApiException("DisplayConfigSetDeviceInfo(Skalierung)", ExtrasErrorCode ?? ErrorInvalidParameter);
            }

            var (min, max) = DpiRange(mode.Width);
            if (!IgnoreScalingChanges)
            {
                _dpiRelative[key] = Math.Clamp(relative, min, max);
            }
        }
    }

    /// <summary>Windows-like ranges: recommended 150 % for 4K, 125 % for 1440p, 100 % below; larger screens allow more.</summary>
    private static (int Min, int Max) DpiRange(int width) => width switch
    {
        >= 3840 => (-2, 5),
        >= 2560 => (-1, 2),
        _ => (0, 1),
    };

    internal sealed record SimulationSnapshot(int RebootCount, List<PathSelection> Active, List<SourceMode> Modes);

    internal sealed record SourceMode(AdapterId Adapter, uint SourceId, RawDisplayMode Mode);
}
