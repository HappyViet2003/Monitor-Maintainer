namespace MonitorMaintainer.Core.Displays;

/// <summary>Connector type of a monitor (subset of <c>DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY</c>).</summary>
public enum OutputTechnology
{
    Other = -1,
    Vga = 0,
    Dvi = 4,
    Hdmi = 5,
    Internal = 6,
    DisplayPort = 10,
    DisplayPortEmbedded = 11,
    Miracast = 15,
    Indirect = 16,
    Virtual = 17,
}

public static class OutputTechnologyExtensions
{
    /// <summary>Maps a raw Windows value; unknown values become <see cref="OutputTechnology.Other"/>.</summary>
    public static OutputTechnology FromRaw(int raw) => raw switch
    {
        0 => OutputTechnology.Vga,
        4 => OutputTechnology.Dvi,
        5 => OutputTechnology.Hdmi,
        6 or int.MinValue => OutputTechnology.Internal,
        10 => OutputTechnology.DisplayPort,
        11 => OutputTechnology.DisplayPortEmbedded,
        15 => OutputTechnology.Miracast,
        16 => OutputTechnology.Indirect,
        17 => OutputTechnology.Virtual,
        _ => OutputTechnology.Other,
    };

    public static string ToDisplayName(this OutputTechnology output) => output switch
    {
        OutputTechnology.Vga => "VGA",
        OutputTechnology.Dvi => "DVI",
        OutputTechnology.Hdmi => "HDMI",
        OutputTechnology.Internal => "Intern",
        OutputTechnology.DisplayPort => "DisplayPort",
        OutputTechnology.DisplayPortEmbedded => "DisplayPort (eingebaut)",
        OutputTechnology.Miracast => "Miracast",
        OutputTechnology.Indirect => "Indirekt",
        OutputTechnology.Virtual => "Virtuell",
        _ => "Sonstiger Anschluss",
    };
}
