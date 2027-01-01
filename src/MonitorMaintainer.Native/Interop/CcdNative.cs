using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace MonitorMaintainer.Native.Interop;

/// <summary>P/Invoke signatures and structures of the CCD API (wingdi.h). Pure declarations, no logic.</summary>
[ExcludeFromCodeCoverage(Justification = "Reine extern-Signaturen und Struct-Layouts.")]
internal static class CcdNative
{
    public const uint QdcAllPaths = 0x1;
    public const uint QdcOnlyActivePaths = 0x2;
    public const uint PathActive = 0x1;
    public const uint ModeIdxInvalid = 0xFFFFFFFF;
    public const uint SdcTopologySupplied = 0x10;
    public const uint SdcUseSuppliedDisplayConfig = 0x20;
    public const uint SdcApply = 0x80;
    public const uint SdcSaveToDatabase = 0x200;
    public const uint SdcAllowChanges = 0x400;
    public const uint SdcAllowPathOrderChanges = 0x2000;
    public const int ErrorInvalidParameter = 87;
    public const int ErrorSuccess = 0;
    public const int ErrorInsufficientBuffer = 122;

    public const uint DeviceInfoGetSourceName = 1;
    public const uint DeviceInfoGetTargetName = 2;
    public const uint DeviceInfoGetAdvancedColorInfo = 9;
    public const uint DeviceInfoSetAdvancedColorState = 10;
    public const uint DeviceInfoGetAdvancedColorInfo2 = 15;
    public const uint DeviceInfoSetHdrState = 16;
    public const uint DeviceInfoGetDpiScale = unchecked((uint)-3);
    public const uint DeviceInfoSetDpiScale = unchecked((uint)-4);

    [StructLayout(LayoutKind.Sequential)]
    public struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rational
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PathSourceInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PathTargetInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public int OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public Rational RefreshRate;
        public uint ScanLineOrdering;
        public int TargetAvailable;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PathInfo
    {
        public PathSourceInfo SourceInfo;
        public PathTargetInfo TargetInfo;
        public uint Flags;
    }

    /// <summary>DISPLAYCONFIG_MODE_INFO is a 64-byte union; only the header is interpreted.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    public struct ModeInfo
    {
        [FieldOffset(0)]
        public uint InfoType;

        [FieldOffset(4)]
        public uint Id;

        [FieldOffset(8)]
        public Luid AdapterId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DeviceInfoHeader
    {
        public uint Type;
        public uint Size;
        public Luid AdapterId;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct TargetDeviceName
    {
        public DeviceInfoHeader Header;
        public uint Flags;
        public int OutputTechnology;
        public ushort EdidManufactureId;
        public ushort EdidProductCodeId;
        public uint ConnectorInstance;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string MonitorFriendlyDeviceName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string MonitorDevicePath;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SourceDeviceName
    {
        public DeviceInfoHeader Header;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string ViewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct AdvancedColorInfo
    {
        public DeviceInfoHeader Header;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct AdvancedColorInfo2
    {
        public DeviceInfoHeader Header;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
        public uint ActiveColorMode;
    }

    /// <summary>Used for SET_HDR_STATE (16) and the older SET_ADVANCED_COLOR_STATE (10); bit 0 switches it on.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SetColorState
    {
        public DeviceInfoHeader Header;
        public uint Value;
    }

    /// <summary>Undocumented DISPLAYCONFIG_SOURCE_DPI_SCALE_GET (-3).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DpiScaleGet
    {
        public DeviceInfoHeader Header;
        public int MinScaleRel;
        public int CurScaleRel;
        public int MaxScaleRel;
    }

    /// <summary>Undocumented DISPLAYCONFIG_SOURCE_DPI_SCALE_SET (-4).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DpiScaleSet
    {
        public DeviceInfoHeader Header;
        public int ScaleRel;
    }

    [DllImport("user32.dll")]
    public static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    public static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] PathInfo[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] ModeInfo[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    public static extern int SetDisplayConfig(
        uint numPathArrayElements,
        [In] PathInfo[]? pathArray,
        uint numModeInfoArrayElements,
        [In] ModeInfo[]? modeInfoArray,
        uint flags);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref TargetDeviceName requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo2 requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DpiScaleGet requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigSetDeviceInfo(ref SetColorState setPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigSetDeviceInfo(ref DpiScaleSet setPacket);
}
