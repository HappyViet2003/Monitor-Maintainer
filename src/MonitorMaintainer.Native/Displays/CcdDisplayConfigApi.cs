using System.Runtime.InteropServices;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Native.Interop;

namespace MonitorMaintainer.Native.Displays;

/// <summary>Real <see cref="IDisplayConfigApi"/> backed by the Windows CCD API.</summary>
public sealed class CcdDisplayConfigApi : IDisplayConfigApi
{
    private const int MaxQueryAttempts = 5;

    public IReadOnlyList<RawDisplayPath> QueryPaths(bool activeOnly)
    {
        var flags = activeOnly ? CcdNative.QdcOnlyActivePaths : CcdNative.QdcAllPaths;

        for (var attempt = 0; attempt < MaxQueryAttempts; attempt++)
        {
            var rc = CcdNative.GetDisplayConfigBufferSizes(flags, out var pathCount, out var modeCount);
            if (rc != CcdNative.ErrorSuccess)
            {
                throw new DisplayApiException("GetDisplayConfigBufferSizes", rc);
            }

            var paths = new CcdNative.PathInfo[pathCount];
            var modes = new CcdNative.ModeInfo[modeCount];
            rc = CcdNative.QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);

            if (rc == CcdNative.ErrorInsufficientBuffer)
            {
                continue; // Topology changed between the two calls.
            }

            if (rc != CcdNative.ErrorSuccess)
            {
                throw new DisplayApiException("QueryDisplayConfig", rc);
            }

            return [.. paths.Take((int)pathCount).Select(ToRaw)];
        }

        throw new DisplayApiException("QueryDisplayConfig", CcdNative.ErrorInsufficientBuffer);
    }

    public RawTargetName? GetTargetName(AdapterId adapter, uint targetId)
    {
        var request = new CcdNative.TargetDeviceName
        {
            Header = Header<CcdNative.TargetDeviceName>(CcdNative.DeviceInfoGetTargetName, adapter, targetId),
        };

        if (CcdNative.DisplayConfigGetDeviceInfo(ref request) != CcdNative.ErrorSuccess)
        {
            return null;
        }

        return new RawTargetName(
            request.MonitorFriendlyDeviceName ?? string.Empty,
            request.MonitorDevicePath ?? string.Empty,
            request.EdidManufactureId,
            request.EdidProductCodeId,
            request.ConnectorInstance,
            request.OutputTechnology);
    }

    public string? GetSourceGdiName(AdapterId adapter, uint sourceId)
    {
        var request = new CcdNative.SourceDeviceName
        {
            Header = Header<CcdNative.SourceDeviceName>(CcdNative.DeviceInfoGetSourceName, adapter, sourceId),
        };

        return CcdNative.DisplayConfigGetDeviceInfo(ref request) == CcdNative.ErrorSuccess
            && !string.IsNullOrEmpty(request.ViewGdiDeviceName)
            ? request.ViewGdiDeviceName
            : null;
    }

    public RawAdvancedColor? GetAdvancedColor(AdapterId adapter, uint targetId)
    {
        var request = new CcdNative.AdvancedColorInfo
        {
            Header = Header<CcdNative.AdvancedColorInfo>(CcdNative.DeviceInfoGetAdvancedColorInfo, adapter, targetId),
        };

        if (CcdNative.DisplayConfigGetDeviceInfo(ref request) != CcdNative.ErrorSuccess)
        {
            return null;
        }

        return new RawAdvancedColor(
            Supported: (request.Value & 0x1) != 0,
            Enabled: (request.Value & 0x2) != 0,
            BitsPerColorChannel: (int)request.BitsPerColorChannel);
    }

    private static CcdNative.DeviceInfoHeader Header<T>(uint type, AdapterId adapter, uint id) => new()
    {
        Type = type,
        Size = (uint)Marshal.SizeOf<T>(),
        AdapterId = new CcdNative.Luid { LowPart = adapter.LowPart, HighPart = adapter.HighPart },
        Id = id,
    };

    private static RawDisplayPath ToRaw(CcdNative.PathInfo p) => new(
        new AdapterId(p.SourceInfo.AdapterId.LowPart, p.SourceInfo.AdapterId.HighPart),
        p.SourceInfo.Id,
        new AdapterId(p.TargetInfo.AdapterId.LowPart, p.TargetInfo.AdapterId.HighPart),
        p.TargetInfo.Id,
        (p.Flags & CcdNative.PathActive) != 0,
        p.TargetInfo.TargetAvailable != 0,
        p.TargetInfo.RefreshRate.Numerator,
        p.TargetInfo.RefreshRate.Denominator,
        p.TargetInfo.OutputTechnology);
}
