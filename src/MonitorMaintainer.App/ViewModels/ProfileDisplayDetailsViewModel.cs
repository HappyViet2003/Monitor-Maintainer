using System.Globalization;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.ViewModels;

/// <summary>One monitor of the selected profile in the main window: a labelled card and a tile in the layout preview.</summary>
public sealed class ProfileDisplayDetailsViewModel
{
    public const string Unchanged = "unverändert";

    public ProfileDisplayDetailsViewModel(ProfileDisplay display, LayoutFit fit, double margin)
    {
        ArgumentNullException.ThrowIfNull(display);
        Name = display.Monitor.Name;
        IsPrimary = display.IsPrimary;
        Resolution = string.Create(CultureInfo.InvariantCulture, $"{display.Width} × {display.Height}");
        Refresh = string.Create(CultureInfo.InvariantCulture, $"{display.RefreshHz} Hz");
        Position = string.Create(CultureInfo.InvariantCulture, $"{display.X}, {display.Y}");
        Scale = display.ScalePercent is { } scale ? string.Create(CultureInfo.InvariantCulture, $"{scale} %") : Unchanged;
        Hdr = display.Hdr switch
        {
            true => "an",
            false => "aus",
            null => Unchanged,
        };
        Color = display.Color?.ToString() ?? Unchanged;

        CanvasLeft = margin + ((display.X - fit.OriginX) * fit.Scale);
        CanvasTop = margin + ((display.Y - fit.OriginY) * fit.Scale);
        CanvasWidth = display.Width * fit.Scale;
        CanvasHeight = display.Height * fit.Scale;
    }

    public string Name { get; }

    public bool IsPrimary { get; }

    public string Resolution { get; }

    public string Refresh { get; }

    public string Position { get; }

    public string Scale { get; }

    public string Hdr { get; }

    public string Color { get; }

    public double CanvasLeft { get; }

    public double CanvasTop { get; }

    public double CanvasWidth { get; }

    public double CanvasHeight { get; }
}
