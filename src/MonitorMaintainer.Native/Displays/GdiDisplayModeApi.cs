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

    public void ApplyModes(IReadOnlyList<ModeChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Count == 0)
        {
            return;
        }

        // Collect every change with CDS_NORESET, then commit them together so Windows never sees overlapping monitors.
        foreach (var change in changes)
        {
            var mode = NewDevMode();
            if (!GdiNative.EnumDisplaySettingsEx(change.GdiDeviceName, GdiNative.EnumCurrentSettings, ref mode, 0))
            {
                throw new DisplayApiException("EnumDisplaySettingsEx", Marshal.GetLastPInvokeError());
            }

            mode.PelsWidth = (uint)change.Width;
            mode.PelsHeight = (uint)change.Height;
            mode.DisplayFrequency = (uint)change.RefreshHz;
            mode.PositionX = change.PositionX;
            mode.PositionY = change.PositionY;
            mode.Fields = GdiNative.DmPelsWidth | GdiNative.DmPelsHeight | GdiNative.DmDisplayFrequency | GdiNative.DmPosition;

            var flags = GdiNative.CdsUpdateRegistry | GdiNative.CdsNoReset | (change.IsPrimary ? GdiNative.CdsSetPrimary : 0);
            var rc = GdiNative.ChangeDisplaySettingsEx(change.GdiDeviceName, ref mode, IntPtr.Zero, flags, IntPtr.Zero);
            if (rc != GdiNative.DispChangeSuccessful)
            {
                throw new DisplayApiException("ChangeDisplaySettingsEx", rc);
            }
        }

        var commit = GdiNative.ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        if (commit != GdiNative.DispChangeSuccessful)
        {
            throw new DisplayApiException("ChangeDisplaySettingsEx", commit);
        }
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
