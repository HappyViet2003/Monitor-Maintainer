using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>A named set of display and sound settings that can be applied with one click.</summary>
public sealed record Profile
{
    public required string Name { get; init; }

    /// <summary>Monitors that are switched on; every other monitor is switched off.</summary>
    public IReadOnlyList<ProfileDisplay> Displays { get; init; } = [];

    /// <summary>Default playback device; <c>null</c> leaves the sound output unchanged.</summary>
    public AudioTarget? Audio { get; init; }

    public DisplaySetup ToDisplaySetup() =>
        new([.. Displays.Select(d => new DisplaySetupEntry(d.Monitor, d.Width, d.Height, d.RefreshHz, d.X, d.Y, d.IsPrimary))]);

    public override string ToString() => Name;
}

/// <summary>One monitor of a profile. Optional values are left unchanged when <c>null</c>.</summary>
public sealed record ProfileDisplay(MonitorRef Monitor, int Width, int Height, int RefreshHz, int X, int Y, bool IsPrimary)
{
    public bool? Hdr { get; init; }

    public int? ScalePercent { get; init; }

    public NvidiaColorSettings? Color { get; init; }

    public DisplayMode Mode => new(Width, Height, RefreshHz);
}

/// <summary>Playback device, identified by its endpoint id with the name as fallback.</summary>
public sealed record AudioTarget(string EndpointId, string Name)
{
    public override string ToString() => Name;
}

/// <summary>NVIDIA output color settings (as in the NVIDIA Control Panel).</summary>
public sealed record NvidiaColorSettings(int BitsPerColor, NvidiaDynamicRange Range, NvidiaColorFormat Format)
{
    /// <summary>
    /// "Standard-Farbeinstellungen verwenden" in the NVIDIA Control Panel: the driver picks the values.
    /// The other values then only describe what the driver chose.
    /// </summary>
    public bool DriverDefault { get; init; }

    /// <summary>True when applying <paramref name="wanted"/> would not change anything.</summary>
    public bool Satisfies(NvidiaColorSettings wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        return wanted.DriverDefault ? DriverDefault : !DriverDefault && BitsPerColor == wanted.BitsPerColor && Range == wanted.Range && Format == wanted.Format;
    }

    public override string ToString() => DriverDefault
        ? $"NVIDIA-Standard ({Format.ToDisplayName()}, {BitsPerColor} bit, {Range.ToDisplayName()})"
        : $"{Format.ToDisplayName()}, {BitsPerColor} bit, {Range.ToDisplayName()}";
}

public enum NvidiaDynamicRange
{
    Full,
    Limited,
}

public enum NvidiaColorFormat
{
    Rgb,
    YCbCr422,
    YCbCr444,
    YCbCr420,
}

public static class NvidiaColorNames
{
    public static string ToDisplayName(this NvidiaDynamicRange range) => range == NvidiaDynamicRange.Full ? "Voll" : "Begrenzt";

    public static string ToDisplayName(this NvidiaColorFormat format) => format switch
    {
        NvidiaColorFormat.YCbCr422 => "YCbCr 4:2:2",
        NvidiaColorFormat.YCbCr444 => "YCbCr 4:4:4",
        NvidiaColorFormat.YCbCr420 => "YCbCr 4:2:0",
        _ => "RGB",
    };
}
