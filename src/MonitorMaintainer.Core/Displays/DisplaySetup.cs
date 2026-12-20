namespace MonitorMaintainer.Core.Displays;

/// <summary>How a setup refers to a monitor: device path first, EDID id as fallback, name for display only.</summary>
public sealed record MonitorRef(string DevicePath, string EdidId, string Name)
{
    public static MonitorRef From(MonitorInfo monitor)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        return new MonitorRef(monitor.Identity.DevicePath, monitor.Identity.EdidId, monitor.Name);
    }

    public override string ToString() => Name;
}

/// <summary>One monitor that is switched on in a setup.</summary>
public sealed record DisplaySetupEntry(MonitorRef Monitor, int Width, int Height, int RefreshHz, int X, int Y, bool IsPrimary)
{
    public DisplayMode Mode => new(Width, Height, RefreshHz);

    public DesktopPosition Position => new(X, Y);
}

/// <summary>The display part of a profile. Monitors that are not listed are switched off.</summary>
public sealed record DisplaySetup(IReadOnlyList<DisplaySetupEntry> Displays)
{
    /// <summary>Captures the active monitors of an inventory as a setup.</summary>
    public static DisplaySetup FromInventory(DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return new DisplaySetup(
        [
            .. inventory.Active
                .Where(m => m.CurrentMode is not null && m.Position is not null)
                .Select(m => new DisplaySetupEntry(
                    MonitorRef.From(m),
                    m.CurrentMode!.Width,
                    m.CurrentMode.Height,
                    m.CurrentMode.RefreshHz,
                    m.Position!.Value.X,
                    m.Position.Value.Y,
                    m.IsPrimary)),
        ]);
    }

    /// <summary>
    /// Makes exactly one entry primary (the marked one, else the one at the origin, else the first)
    /// and shifts all positions so that the primary monitor sits at the origin, as Windows requires.
    /// </summary>
    public static IReadOnlyList<DisplaySetupEntry> NormalizeLayout(IReadOnlyList<DisplaySetupEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
        {
            return [];
        }

        var primary = IndexOf(entries, e => e.IsPrimary);
        if (primary < 0)
        {
            primary = Math.Max(0, IndexOf(entries, e => e.Position == DesktopPosition.Origin));
        }

        var dx = -entries[primary].X;
        var dy = -entries[primary].Y;
        return [.. entries.Select((e, i) => e with { X = e.X + dx, Y = e.Y + dy, IsPrimary = i == primary })];
    }

    private static int IndexOf(IReadOnlyList<DisplaySetupEntry> entries, Func<DisplaySetupEntry, bool> predicate)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (predicate(entries[i]))
            {
                return i;
            }
        }

        return -1;
    }
}
