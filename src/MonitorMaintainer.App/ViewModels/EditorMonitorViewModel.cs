using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.ViewModels;

/// <summary>A choice in a combo box; <see cref="Value"/> <c>null</c> means "unverändert".</summary>
public sealed record Choice<T>(string Label, T? Value)
{
    public override string ToString() => Label;
}

/// <summary>One monitor in the profile editor.</summary>
public sealed partial class EditorMonitorViewModel : ObservableObject
{
    private readonly IReadOnlyList<DisplayMode> _modes;

    public EditorMonitorViewModel(MonitorRef monitor, IReadOnlyList<DisplayMode>? modes, bool isConnected, bool isActiveNow, bool? hdrSupported, ProfileDisplay? stored)
    {
        Monitor = monitor;
        IsConnected = isConnected;
        IsActiveNow = isActiveNow;
        ModesAreGuessed = modes is null || modes.Count == 0;
        _modes = ModesAreGuessed ? ModeCache.StandardModes : modes!;
        HdrAvailable = hdrSupported != false;

        Resolutions = [.. _modes.Select(m => (m.Width, m.Height)).Distinct().OrderByDescending(r => (long)r.Width * r.Height).Select(r => $"{r.Width}x{r.Height}")];
        HdrChoices = [new("Unverändert", null), new("An", true), new("Aus", false)];
        ScaleChoices = [new("Unverändert", null), .. DpiScale.Percentages.Select(p => new Choice<int?>(string.Create(CultureInfo.CurrentCulture, $"{p} %"), p))];
        ColorModes = ["Unverändert", "NVIDIA-Standard", "Eigene Einstellung"];
        ColorFormats = [.. Enum.GetValues<NvidiaColorFormat>().Select(f => new Choice<NvidiaColorFormat?>(f.ToDisplayName(), f))];
        ColorBits = [6, 8, 10, 12];
        ColorRanges = [.. Enum.GetValues<NvidiaDynamicRange>().Select(r => new Choice<NvidiaDynamicRange?>(r.ToDisplayName(), r))];

        var best = _modes.Max()!;
        _isEnabled = stored is not null;
        _isPrimary = stored?.IsPrimary ?? false;
        _x = stored?.X ?? 0;
        _y = stored?.Y ?? 0;
        _selectedResolution = stored is null ? $"{best.Width}x{best.Height}" : $"{stored.Width}x{stored.Height}";
        if (!Resolutions.Contains(_selectedResolution))
        {
            Resolutions = [_selectedResolution, .. Resolutions];
        }

        _refreshRates = RatesFor(_selectedResolution, stored?.RefreshHz);
        _selectedRefresh = stored?.RefreshHz ?? _refreshRates.FirstOrDefault();
        _selectedHdr = HdrChoices.First(c => c.Value == stored?.Hdr);
        _selectedScale = ScaleChoices.FirstOrDefault(c => c.Value == stored?.ScalePercent) ?? ScaleChoices[0];
        var color = stored?.Color;
        _colorMode = color is null ? 0 : color.DriverDefault ? 1 : 2;
        _selectedColorFormat = ColorFormats.First(c => c.Value == (color?.Format ?? NvidiaColorFormat.Rgb));
        _selectedColorBits = color?.BitsPerColor ?? 8;
        _selectedColorRange = ColorRanges.First(c => c.Value == (color?.Range ?? NvidiaDynamicRange.Full));
    }

    public MonitorRef Monitor { get; }

    public string Name => Monitor.Name;

    public bool IsConnected { get; }

    public bool IsActiveNow { get; }

    /// <summary>True when the monitor was never seen active: the modes are a standard list, not the monitor's own.</summary>
    public bool ModesAreGuessed { get; }

    public bool HdrAvailable { get; }

    public string State => !IsConnected ? "nicht angeschlossen" : IsActiveNow ? "gerade an" : "gerade aus";

    public IReadOnlyList<string> Resolutions { get; }

    public IReadOnlyList<Choice<bool?>> HdrChoices { get; }

    public IReadOnlyList<Choice<int?>> ScaleChoices { get; }

    public IReadOnlyList<string> ColorModes { get; }

    public IReadOnlyList<Choice<NvidiaColorFormat?>> ColorFormats { get; }

    public IReadOnlyList<int> ColorBits { get; }

    public IReadOnlyList<Choice<NvidiaDynamicRange?>> ColorRanges { get; }

    public bool IsCustomColor => ColorMode == 2;

    public int Width => Parse(SelectedResolution).Width;

    public int Height => Parse(SelectedResolution).Height;

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private bool _isPrimary;

    [ObservableProperty]
    private int _x;

    [ObservableProperty]
    private int _y;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Width), nameof(Height))]
    private string _selectedResolution;

    [ObservableProperty]
    private IReadOnlyList<int> _refreshRates;

    [ObservableProperty]
    private int _selectedRefresh;

    [ObservableProperty]
    private Choice<bool?> _selectedHdr;

    [ObservableProperty]
    private Choice<int?> _selectedScale;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomColor))]
    private int _colorMode;

    [ObservableProperty]
    private Choice<NvidiaColorFormat?> _selectedColorFormat;

    [ObservableProperty]
    private int _selectedColorBits;

    [ObservableProperty]
    private Choice<NvidiaDynamicRange?> _selectedColorRange;

    // Position and size of the tile on the arrangement canvas (set by the editor).
    [ObservableProperty]
    private double _canvasLeft;

    [ObservableProperty]
    private double _canvasTop;

    [ObservableProperty]
    private double _canvasWidth;

    [ObservableProperty]
    private double _canvasHeight;

    public LayoutRect Rect => new(X, Y, Width, Height);

    public ProfileDisplay ToProfileDisplay() => new(Monitor, Width, Height, SelectedRefresh, X, Y, IsPrimary)
    {
        Hdr = SelectedHdr.Value,
        ScalePercent = SelectedScale.Value,
        Color = ColorMode switch
        {
            1 => new NvidiaColorSettings(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb) { DriverDefault = true },
            2 => new NvidiaColorSettings(SelectedColorBits, SelectedColorRange.Value ?? NvidiaDynamicRange.Full, SelectedColorFormat.Value ?? NvidiaColorFormat.Rgb),
            _ => null,
        },
    };

    partial void OnSelectedResolutionChanged(string value)
    {
        RefreshRates = RatesFor(value, SelectedRefresh);
        if (!RefreshRates.Contains(SelectedRefresh))
        {
            SelectedRefresh = RefreshRates.FirstOrDefault();
        }
    }

    private static (int Width, int Height) Parse(string resolution)
    {
        var parts = resolution.Split('x');
        return (int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private List<int> RatesFor(string resolution, int? keep)
    {
        var (width, height) = Parse(resolution);
        var rates = _modes.Where(m => m.Width == width && m.Height == height).Select(m => m.RefreshHz).Distinct().OrderDescending().ToList();
        if (keep is { } hz && !rates.Contains(hz))
        {
            rates.Insert(0, hz);
        }

        return rates.Count == 0 ? [60] : rates;
    }
}
