using System.Globalization;
using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Displays;

/// <summary>Resolution and refresh rate.</summary>
public sealed record DisplayMode(int Width, int Height, int RefreshHz) : IComparable<DisplayMode>
{
    public int CompareTo(DisplayMode? other)
    {
        if (other is null)
        {
            return 1;
        }

        var byPixels = ((long)Width * Height).CompareTo((long)other.Width * other.Height);
        if (byPixels != 0)
        {
            return byPixels;
        }

        var byWidth = Width.CompareTo(other.Width);
        return byWidth != 0 ? byWidth : RefreshHz.CompareTo(other.RefreshHz);
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height} @ {RefreshHz} Hz");
}

/// <summary>Top-left corner of a monitor on the virtual desktop.</summary>
public readonly record struct DesktopPosition(int X, int Y)
{
    public static DesktopPosition Origin { get; } = new(0, 0);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"({X}, {Y})");
}

/// <summary>HDR state of a monitor.</summary>
public sealed record HdrInfo(bool IsKnown, bool Supported, bool Enabled, int BitsPerColorChannel)
{
    public static HdrInfo Unknown { get; } = new(false, false, false, 0);

    public static HdrInfo From(RawAdvancedColor? raw) =>
        raw is null ? Unknown : new HdrInfo(true, raw.Supported, raw.Enabled, raw.BitsPerColorChannel);
}

/// <summary>
/// Stable identity of a monitor. <see cref="DevicePath"/> is stable per connector,
/// <see cref="EdidId"/> (PnP id such as <c>AOC2702</c>) identifies the model.
/// </summary>
public sealed record MonitorIdentity(string DevicePath, string EdidId, uint ConnectorInstance, string FriendlyName)
{
    /// <summary>Formats the PnP id from the byte-swapped EDID manufacturer id and product code reported by CCD.</summary>
    public static string FormatEdidId(ushort edidManufacturerId, ushort edidProductCode)
    {
        // CCD reports the EDID bytes in wire order; the 3 letters are packed big-endian, 5 bits each.
        var packed = (ushort)((edidManufacturerId >> 8) | (edidManufacturerId << 8));
        Span<char> letters =
        [
            ToLetter((packed >> 10) & 0x1F),
            ToLetter((packed >> 5) & 0x1F),
            ToLetter(packed & 0x1F),
        ];
        return string.Create(CultureInfo.InvariantCulture, $"{letters}{edidProductCode:X4}");
    }

    private static char ToLetter(int value) => value is >= 1 and <= 26 ? (char)('A' + value - 1) : '?';
}

/// <summary>Everything the app knows about one connected monitor.</summary>
public sealed record MonitorInfo(
    MonitorIdentity Identity,
    AdapterId Adapter,
    uint TargetId,
    OutputTechnology Output,
    bool IsActive,
    string? GdiDeviceName,
    DisplayMode? CurrentMode,
    DesktopPosition? Position,
    bool IsPrimary,
    IReadOnlyList<DisplayMode> SupportedModes,
    HdrInfo Hdr)
{
    public string Name => Identity.FriendlyName;

    /// <summary>Refresh rates offered for a resolution, highest first.</summary>
    public IReadOnlyList<int> RefreshRatesFor(int width, int height) =>
        [.. SupportedModes.Where(m => m.Width == width && m.Height == height)
            .Select(m => m.RefreshHz)
            .Distinct()
            .OrderDescending()];
}

/// <summary>Snapshot of all connected monitors.</summary>
public sealed record DisplayInventory(IReadOnlyList<MonitorInfo> Monitors)
{
    public IEnumerable<MonitorInfo> Active => Monitors.Where(m => m.IsActive);

    public MonitorInfo? Primary => Monitors.FirstOrDefault(m => m.IsPrimary);

    public MonitorInfo? FindByDevicePath(string devicePath) =>
        Monitors.FirstOrDefault(m => string.Equals(m.Identity.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase));

    public MonitorInfo? FindByName(string friendlyName) =>
        Monitors.FirstOrDefault(m => string.Equals(m.Name, friendlyName, StringComparison.OrdinalIgnoreCase));
}
