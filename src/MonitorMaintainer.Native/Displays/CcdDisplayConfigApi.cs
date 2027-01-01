using System.Buffers.Binary;
using System.Runtime.InteropServices;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Native.Interop;

namespace MonitorMaintainer.Native.Displays;

/// <summary>Real <see cref="IDisplayConfigApi"/> backed by the Windows CCD API.</summary>
public sealed class CcdDisplayConfigApi : IDisplayConfigApi, IDisplayExtrasApi
{
    public const string SnapshotFormat = "ccd-v1";

    private const int MaxQueryAttempts = 5;
    private const int HeaderSize = 8;

    public IReadOnlyList<RawDisplayPath> QueryPaths(bool activeOnly)
    {
        var (paths, _) = QueryRaw(activeOnly ? CcdNative.QdcOnlyActivePaths : CcdNative.QdcAllPaths);
        return [.. paths.Select(ToRaw)];
    }

    public RawDisplayConfig CaptureConfig()
    {
        var (paths, modes) = QueryRaw(CcdNative.QdcOnlyActivePaths);
        return new RawDisplayConfig(SnapshotFormat, Serialize(paths, modes));
    }

    public void RestoreConfig(RawDisplayConfig config)
    {
        var (paths, modes) = Deserialize(config);
        const uint Exact = CcdNative.SdcApply | CcdNative.SdcUseSuppliedDisplayConfig | CcdNative.SdcSaveToDatabase;

        var rc = CcdNative.SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, Exact);
        if (rc != CcdNative.ErrorSuccess)
        {
            rc = CcdNative.SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, Exact | CcdNative.SdcAllowChanges);
        }

        if (rc != CcdNative.ErrorSuccess)
        {
            throw new DisplayApiException("SetDisplayConfig", rc);
        }
    }

    public void SetActivePaths(IReadOnlyList<PathSelection> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var (all, _) = QueryRaw(CcdNative.QdcAllPaths);
        var selected = SelectPaths(all, paths);

        // First let Windows reuse the modes it remembers for this topology, otherwise let it choose. Without
        // AllowPathOrderChanges it only finds them when the monitors come in the order they were saved in.
        var rc = CcdNative.SetDisplayConfig(
            (uint)selected.Length,
            selected,
            0,
            null,
            CcdNative.SdcApply | CcdNative.SdcTopologySupplied | CcdNative.SdcAllowPathOrderChanges);
        if (rc != CcdNative.ErrorSuccess)
        {
            rc = CcdNative.SetDisplayConfig(
                (uint)selected.Length,
                selected,
                0,
                null,
                CcdNative.SdcApply | CcdNative.SdcUseSuppliedDisplayConfig | CcdNative.SdcAllowChanges | CcdNative.SdcSaveToDatabase);
        }

        if (rc != CcdNative.ErrorSuccess)
        {
            throw new DisplayApiException("SetDisplayConfig", rc);
        }
    }

    /// <summary>Picks the requested paths out of all possible paths and marks them active without fixed modes.</summary>
    internal static CcdNative.PathInfo[] SelectPaths(CcdNative.PathInfo[] all, IReadOnlyList<PathSelection> wanted)
    {
        if (wanted.Count == 0)
        {
            throw new DisplayApiException("SetDisplayConfig", CcdNative.ErrorInvalidParameter);
        }

        var result = new CcdNative.PathInfo[wanted.Count];
        for (var i = 0; i < wanted.Count; i++)
        {
            var w = wanted[i];
            var index = Array.FindIndex(all, p =>
                p.SourceInfo.Id == w.SourceId && p.TargetInfo.Id == w.TargetId
                && p.SourceInfo.AdapterId.LowPart == w.SourceAdapter.LowPart && p.SourceInfo.AdapterId.HighPart == w.SourceAdapter.HighPart
                && p.TargetInfo.AdapterId.LowPart == w.TargetAdapter.LowPart && p.TargetInfo.AdapterId.HighPart == w.TargetAdapter.HighPart);
            if (index < 0)
            {
                throw new DisplayApiException("SetDisplayConfig", CcdNative.ErrorInvalidParameter);
            }

            var path = all[index];
            path.Flags = CcdNative.PathActive;
            path.SourceInfo.ModeInfoIdx = CcdNative.ModeIdxInvalid;
            path.TargetInfo.ModeInfoIdx = CcdNative.ModeIdxInvalid;
            result[i] = path;
        }

        return result;
    }

    internal static byte[] Serialize(CcdNative.PathInfo[] paths, CcdNative.ModeInfo[] modes)
    {
        var pathBytes = MemoryMarshal.AsBytes(paths.AsSpan());
        var modeBytes = MemoryMarshal.AsBytes(modes.AsSpan());
        var data = new byte[HeaderSize + pathBytes.Length + modeBytes.Length];
        BinaryPrimitives.WriteInt32LittleEndian(data, paths.Length);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), modes.Length);
        pathBytes.CopyTo(data.AsSpan(HeaderSize));
        modeBytes.CopyTo(data.AsSpan(HeaderSize + pathBytes.Length));
        return data;
    }

    /// <exception cref="ArgumentException">The snapshot has another format or is damaged.</exception>
    internal static (CcdNative.PathInfo[] Paths, CcdNative.ModeInfo[] Modes) Deserialize(RawDisplayConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (config.Format != SnapshotFormat || config.Data.Length < HeaderSize)
        {
            throw new ArgumentException("Der Snapshot hat ein unbekanntes Format.", nameof(config));
        }

        var pathCount = BinaryPrimitives.ReadInt32LittleEndian(config.Data);
        var modeCount = BinaryPrimitives.ReadInt32LittleEndian(config.Data.AsSpan(4));
        var pathSize = Marshal.SizeOf<CcdNative.PathInfo>();
        var modeSize = Marshal.SizeOf<CcdNative.ModeInfo>();
        if (pathCount <= 0 || modeCount < 0 || config.Data.Length != HeaderSize + ((long)pathCount * pathSize) + ((long)modeCount * modeSize))
        {
            throw new ArgumentException("Der Snapshot ist beschädigt.", nameof(config));
        }

        var paths = MemoryMarshal.Cast<byte, CcdNative.PathInfo>(config.Data.AsSpan(HeaderSize, pathCount * pathSize)).ToArray();
        var modes = MemoryMarshal.Cast<byte, CcdNative.ModeInfo>(config.Data.AsSpan(HeaderSize + (pathCount * pathSize))).ToArray();
        return (paths, modes);
    }

    private static (CcdNative.PathInfo[] Paths, CcdNative.ModeInfo[] Modes) QueryRaw(uint flags)
    {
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

            return (paths[..(int)pathCount], modes[..(int)modeCount]);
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

    /// <summary>HDR state; uses ADVANCED_COLOR_INFO_2 (Windows 11 24H2+) and falls back to the older info.</summary>
    public RawAdvancedColor? GetAdvancedColor(AdapterId adapter, uint targetId)
    {
        var request2 = new CcdNative.AdvancedColorInfo2
        {
            Header = Header<CcdNative.AdvancedColorInfo2>(CcdNative.DeviceInfoGetAdvancedColorInfo2, adapter, targetId),
        };

        if (CcdNative.DisplayConfigGetDeviceInfo(ref request2) == CcdNative.ErrorSuccess)
        {
            return new RawAdvancedColor(
                Supported: (request2.Value & 0x10) != 0,
                Enabled: (request2.Value & 0x20) != 0,
                BitsPerColorChannel: (int)request2.BitsPerColorChannel);
        }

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

    public void SetHdr(AdapterId adapter, uint targetId, bool enabled)
    {
        var request = new CcdNative.SetColorState
        {
            Header = Header<CcdNative.SetColorState>(CcdNative.DeviceInfoSetHdrState, adapter, targetId),
            Value = enabled ? 1u : 0u,
        };

        var result = CcdNative.DisplayConfigSetDeviceInfo(ref request);
        if (result != CcdNative.ErrorSuccess)
        {
            // Before Windows 11 24H2 only the advanced color state exists.
            request.Header.Type = CcdNative.DeviceInfoSetAdvancedColorState;
            result = CcdNative.DisplayConfigSetDeviceInfo(ref request);
        }

        if (result != CcdNative.ErrorSuccess)
        {
            throw new DisplayApiException("DisplayConfigSetDeviceInfo(HDR)", result);
        }
    }

    public RawDpiScale? GetDpiScale(AdapterId adapter, uint sourceId)
    {
        var request = new CcdNative.DpiScaleGet
        {
            Header = Header<CcdNative.DpiScaleGet>(CcdNative.DeviceInfoGetDpiScale, adapter, sourceId),
        };

        return CcdNative.DisplayConfigGetDeviceInfo(ref request) == CcdNative.ErrorSuccess
            ? new RawDpiScale(request.MinScaleRel, request.CurScaleRel, request.MaxScaleRel)
            : null;
    }

    public void SetDpiScale(AdapterId adapter, uint sourceId, int relative)
    {
        var request = new CcdNative.DpiScaleSet
        {
            Header = Header<CcdNative.DpiScaleSet>(CcdNative.DeviceInfoSetDpiScale, adapter, sourceId),
            ScaleRel = relative,
        };

        var result = CcdNative.DisplayConfigSetDeviceInfo(ref request);
        if (result != CcdNative.ErrorSuccess)
        {
            throw new DisplayApiException("DisplayConfigSetDeviceInfo(Skalierung)", result);
        }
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
