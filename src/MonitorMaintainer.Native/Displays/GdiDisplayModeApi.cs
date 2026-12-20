using System.Runtime.InteropServices;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Native.Interop;

namespace MonitorMaintainer.Native.Displays;

/// <summary>Real <see cref="IDisplayModeApi"/> backed by <c>EnumDisplaySettingsEx</c>.</summary>
public sealed class GdiDisplayModeApi : IDisplayModeApi
{
    public RawDisplayMode? GetCurrentMode(string gdiDeviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gdiDeviceName);
        var mode = NewDevMode();
        if (!GdiNative.EnumDisplaySettingsEx(gdiDeviceName, GdiNative.EnumCurrentSettings, ref mode, 0) || mode.PelsWidth == 0)
        {
            return null;
        }

        return ToRaw(mode);
    }

    public IReadOnlyList<RawDisplayMode> GetSupportedModes(string gdiDeviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gdiDeviceName);
        var result = new List<RawDisplayMode>();
        for (var index = 0; ; index++)
        {
            var mode = NewDevMode();
            if (!GdiNative.EnumDisplaySettingsEx(gdiDeviceName, index, ref mode, 0))
            {
                break;
            }

            result.Add(ToRaw(mode));
        }

        return result;
    }

    private static GdiNative.DevMode NewDevMode() => new() { Size = (ushort)Marshal.SizeOf<GdiNative.DevMode>() };

    private static RawDisplayMode ToRaw(GdiNative.DevMode m) => new(
        (int)m.PelsWidth,
        (int)m.PelsHeight,
        (int)m.DisplayFrequency,
        (int)m.BitsPerPel,
        m.PositionX,
        m.PositionY,
        (int)m.DisplayOrientation);
}
