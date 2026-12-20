using System.IO.Abstractions;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Displays;

/// <summary>
/// Remembers the modes of monitors while they are active, so profiles for a monitor that is switched off
/// (e.g. the TV) can still offer its real resolutions and refresh rates.
/// </summary>
public sealed class ModeCache(AppPaths paths, IFileSystem fileSystem)
{
    /// <summary>Offered when a monitor was never seen active.</summary>
    public static IReadOnlyList<DisplayMode> StandardModes { get; } =
    [
        new(3840, 2160, 120), new(3840, 2160, 60), new(3840, 2160, 30),
        new(2560, 1440, 144), new(2560, 1440, 120), new(2560, 1440, 60),
        new(1920, 1080, 144), new(1920, 1080, 120), new(1920, 1080, 60),
        new(1280, 720, 60),
    ];

    private Dictionary<string, List<DisplayMode>> _modes = new(StringComparer.OrdinalIgnoreCase);

    public void Load()
    {
        try
        {
            var stored = JsonFile.Read<Dictionary<string, List<DisplayMode>>>(fileSystem, paths.ModesCacheFile);
            _modes = new Dictionary<string, List<DisplayMode>>(stored ?? [], StringComparer.OrdinalIgnoreCase);
        }
        catch (InvalidDataException)
        {
            _modes = new(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Stores the modes of all active monitors; returns true when something changed.</summary>
    public bool Update(DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var changed = false;
        foreach (var monitor in inventory.Active.Where(m => m.SupportedModes.Count > 0))
        {
            var key = monitor.Identity.DevicePath;
            if (!_modes.TryGetValue(key, out var known) || !known.SequenceEqual(monitor.SupportedModes))
            {
                _modes[key] = [.. monitor.SupportedModes];
                changed = true;
            }
        }

        return changed;
    }

    public void Save() => JsonFile.WriteAtomic(fileSystem, paths.ModesCacheFile, _modes);

    /// <summary>Modes of a monitor: live when active, else remembered, else <c>null</c>.</summary>
    public IReadOnlyList<DisplayMode>? Get(MonitorInfo monitor)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        if (monitor.SupportedModes.Count > 0)
        {
            return monitor.SupportedModes;
        }

        return _modes.TryGetValue(monitor.Identity.DevicePath, out var known) ? known : null;
    }
}
