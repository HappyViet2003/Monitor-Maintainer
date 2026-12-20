using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Simulation;

/// <summary>
/// Simulated NVIDIA color control. Mirrors the RTX 2080 limits: over HDMI 2.0b, 4K above 60 Hz only works with
/// YCbCr 4:2:0 and 8 bit; RGB and 4:4:4 allow up to 10 bit, 4:2:2 up to 12 bit.
/// </summary>
public sealed class SimulatedNvidia(SimulatedDisplayHardware display, bool available = true) : INvidiaColorApi
{
    private static readonly NvidiaColorSettings Default = new(8, NvidiaDynamicRange.Full, NvidiaColorFormat.Rgb) { DriverDefault = true };

    private readonly Dictionary<string, NvidiaColorSettings> _settings = new(StringComparer.OrdinalIgnoreCase);

    public bool IsAvailable { get; } = available;

    /// <summary>When set, <see cref="Set"/> fails with this message.</summary>
    public string? SetError { get; set; }

    /// <summary>When true, <see cref="Set"/> is accepted but has no effect (read-back mismatch).</summary>
    public bool IgnoreSet { get; set; }

    public int SetCalls { get; private set; }

    public NvidiaColorSettings? Get(string gdiDeviceName) =>
        IsAvailable && display.GetCurrentMode(gdiDeviceName) is not null ? _settings.GetValueOrDefault(gdiDeviceName, Default) : null;

    public bool IsSupported(string gdiDeviceName, NvidiaColorSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.DriverDefault)
        {
            return true;
        }

        if (display.GetCurrentMode(gdiDeviceName) is not { } mode)
        {
            return false;
        }

        if (mode.Width >= 3840 && mode.RefreshHz > 60)
        {
            return settings is { Format: NvidiaColorFormat.YCbCr420, BitsPerColor: 8 };
        }

        return settings.Format switch
        {
            NvidiaColorFormat.YCbCr422 => settings.BitsPerColor <= 12,
            NvidiaColorFormat.YCbCr420 => settings.BitsPerColor <= 12,
            _ => settings.BitsPerColor <= 10,
        };
    }

    public void Set(string gdiDeviceName, NvidiaColorSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        SetCalls++;
        if (!IsAvailable || SetError is not null)
        {
            throw new NvidiaApiException(SetError ?? "Kein NVIDIA-Treiber gefunden.");
        }

        if (!IsSupported(gdiDeviceName, settings))
        {
            throw new NvidiaApiException("NVAPI Farbe setzen: Fehler -104.");
        }

        if (!IgnoreSet)
        {
            _settings[gdiDeviceName] = settings.DriverDefault ? Default : settings;
        }
    }
}
