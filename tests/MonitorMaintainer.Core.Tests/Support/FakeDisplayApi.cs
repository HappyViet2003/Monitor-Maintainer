using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Tests.Support;

/// <summary>Minimal hand-built display API for edge cases the real fixture does not contain.</summary>
internal sealed class FakeDisplayApi : IDisplayConfigApi, IDisplayModeApi
{
    public static readonly AdapterId Gpu = new(1, 0);

    public List<RawDisplayPath> Paths { get; } = [];

    public Dictionary<uint, RawTargetName?> Targets { get; } = [];

    public Dictionary<uint, string?> Sources { get; } = [];

    public Dictionary<uint, RawAdvancedColor?> Hdr { get; } = [];

    public Dictionary<string, RawDisplayMode?> CurrentModes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, List<RawDisplayMode>> SupportedModes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Exception? QueryException { get; set; }

    public Exception? RestoreException { get; set; }

    public List<IReadOnlyList<PathSelection>> SetPathsCalls { get; } = [];

    public List<IReadOnlyList<ModeChange>> ApplyModesCalls { get; } = [];

    public int RestoreCalls { get; private set; }

    /// <summary>Optional reaction to a mode commit; by default nothing changes (a driver that ignores everything).</summary>
    public Action<IReadOnlyList<ModeChange>>? OnApplyModes { get; set; }

    public FakeDisplayApi AddMonitor(uint targetId, string name, bool active, uint sourceId, int x = 0, int width = 1920, int height = 1080, int hz = 60, bool available = true, int output = 10)
    {
        Paths.Add(new RawDisplayPath(Gpu, sourceId, Gpu, targetId, active, available, (uint)hz * 1000, 1000, output));
        Targets[targetId] = new RawTargetName(name, $@"\\?\DISPLAY#TST{targetId:X4}#0&00000000&0&UID{targetId}#{{guid}}", 0x2D4C, (ushort)targetId, targetId, output);
        var gdi = $@"\\.\DISPLAY{sourceId + 1}";
        Sources[sourceId] = gdi;
        Hdr[targetId] = new RawAdvancedColor(true, false, 8);
        if (active)
        {
            CurrentModes[gdi] = new RawDisplayMode(width, height, hz, 32, x, 0, 0);
            SupportedModes[gdi] = [new RawDisplayMode(width, height, hz, 32, 0, 0, 0)];
        }

        return this;
    }

    public IReadOnlyList<RawDisplayPath> QueryPaths(bool activeOnly)
    {
        if (QueryException is not null)
        {
            throw QueryException;
        }

        return activeOnly ? [.. Paths.Where(p => p.IsActive)] : Paths;
    }

    public RawTargetName? GetTargetName(AdapterId adapter, uint targetId) => Targets.GetValueOrDefault(targetId);

    public string? GetSourceGdiName(AdapterId adapter, uint sourceId) => Sources.GetValueOrDefault(sourceId);

    public RawAdvancedColor? GetAdvancedColor(AdapterId adapter, uint targetId) => Hdr.GetValueOrDefault(targetId);

    public RawDisplayMode? GetCurrentMode(string gdiDeviceName) => CurrentModes.GetValueOrDefault(gdiDeviceName);

    public IReadOnlyList<RawDisplayMode> GetSupportedModes(string gdiDeviceName) =>
        SupportedModes.TryGetValue(gdiDeviceName, out var modes) ? modes : [];

    public RawDisplayConfig CaptureConfig() => new("fake", [1]);

    public void RestoreConfig(RawDisplayConfig config)
    {
        RestoreCalls++;
        if (RestoreException is not null)
        {
            throw RestoreException;
        }
    }

    public void SetActivePaths(IReadOnlyList<PathSelection> paths) => SetPathsCalls.Add(paths);

    public void ApplyModes(IReadOnlyList<ModeChange> changes)
    {
        ApplyModesCalls.Add(changes);
        OnApplyModes?.Invoke(changes);
    }
}
