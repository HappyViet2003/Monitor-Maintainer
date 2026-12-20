using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Displays;

/// <summary>Builds a <see cref="DisplayInventory"/> from the raw Windows display APIs.</summary>
public sealed class DisplayEnumerator
{
    private const int TrueColorBitsPerPixel = 32;

    private readonly IDisplayConfigApi _config;
    private readonly IDisplayModeApi _modes;

    public DisplayEnumerator(IDisplayConfigApi config, IDisplayModeApi modes)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modes);
        _config = config;
        _modes = modes;
    }

    /// <exception cref="DisplayApiException">The display configuration could not be queried.</exception>
    public DisplayInventory Enumerate()
    {
        var paths = _config.QueryPaths(activeOnly: false);
        var monitors = new List<MonitorInfo>();

        foreach (var group in paths.GroupBy(p => (p.TargetAdapter, p.TargetId)))
        {
            var active = group.FirstOrDefault(p => p.IsActive);
            if (active is null && !group.Any(p => p.TargetAvailable))
            {
                continue; // Stale target: nothing is plugged in.
            }

            var representative = active ?? group.First();
            var name = _config.GetTargetName(group.Key.TargetAdapter, group.Key.TargetId);
            if (name is null || string.IsNullOrEmpty(name.DevicePath))
            {
                continue; // Without a device path the monitor cannot be identified reliably.
            }

            monitors.Add(Describe(group.Key.TargetAdapter, group.Key.TargetId, representative, active, name));
        }

        return new DisplayInventory(
        [
            .. monitors
                .OrderByDescending(m => m.IsActive)
                .ThenBy(m => m.Position?.X ?? int.MaxValue)
                .ThenBy(m => m.Position?.Y ?? int.MaxValue)
                .ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase),
        ]);
    }

    private MonitorInfo Describe(AdapterId adapter, uint targetId, RawDisplayPath representative, RawDisplayPath? active, RawTargetName name)
    {
        var identity = new MonitorIdentity(
            name.DevicePath,
            MonitorIdentity.FormatEdidId(name.EdidManufacturerId, name.EdidProductCodeId),
            name.ConnectorInstance,
            string.IsNullOrWhiteSpace(name.FriendlyName) ? "Unbekannter Bildschirm" : name.FriendlyName);

        string? gdiName = null;
        RawDisplayMode? current = null;
        IReadOnlyList<DisplayMode> supported = [];

        if (active is not null)
        {
            gdiName = _config.GetSourceGdiName(active.SourceAdapter, active.SourceId);
            if (gdiName is not null)
            {
                current = _modes.GetCurrentMode(gdiName);
                supported = Normalize(_modes.GetSupportedModes(gdiName));
            }
        }

        var position = current is null ? (DesktopPosition?)null : new DesktopPosition(current.PositionX, current.PositionY);

        return new MonitorInfo(
            identity,
            adapter,
            targetId,
            OutputTechnologyExtensions.FromRaw(representative.OutputTechnology),
            active is not null,
            gdiName,
            current is null ? null : new DisplayMode(current.Width, current.Height, current.RefreshHz),
            position,
            position == DesktopPosition.Origin,
            supported,
            HdrInfo.From(_config.GetAdvancedColor(adapter, targetId)));
    }

    private static List<DisplayMode> Normalize(IReadOnlyList<RawDisplayMode> raw)
    {
        var trueColor = raw.Where(m => m.BitsPerPixel == TrueColorBitsPerPixel && m.Orientation == 0).ToList();
        var source = trueColor.Count > 0 ? trueColor : raw;
        return [.. source
            .Select(m => new DisplayMode(m.Width, m.Height, m.RefreshHz))
            .Distinct()
            .OrderDescending()];
    }
}
