using System.Runtime.InteropServices;

namespace MonitorMaintainer.Native.Nvidia;

/// <summary>
/// Minimal NVAPI access. nvapi64.dll exports only <c>nvapi_QueryInterface</c>; every function is fetched by its
/// id from the public NVAPI headers (github.com/NVIDIA/nvapi).
/// </summary>
internal static unsafe class NvApiNative
{
    public const int Ok = 0;

    public const uint InitializeId = 0x0150E828;
    public const uint GetDisplayIdByDisplayNameId = 0xAE457190;
    public const uint ColorControlId = 0x92F9D80D;

    public const byte CmdGet = 1;
    public const byte CmdSet = 2;
    public const byte CmdIsSupportedColor = 3;
    public const byte CmdGetDefault = 4;

    public const byte FormatDefault = 0xFE;
    public const byte FormatAuto = 0xFF;
    public const byte ColorimetryDefault = 0xFE;
    public const byte ColorimetryAuto = 0xFF;
    public const byte DynamicRangeAuto = 0xFF;
    public const uint BpcDefault = 0;
    public const uint PolicyUser = 0;
    public const uint PolicyBestQuality = 1;
    public const uint DesktopDepthDefault = 0;

    public static readonly uint ColorDataV5Version = (uint)sizeof(ColorDataV5) | (5u << 16);

    /// <summary>NV_COLOR_DATA_V5. The nested <c>data</c> struct is 4-byte aligned and starts at offset 8.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    public struct ColorDataV5
    {
        [FieldOffset(0)]
        public uint Version;

        [FieldOffset(4)]
        public ushort Size;

        [FieldOffset(6)]
        public byte Cmd;

        [FieldOffset(8)]
        public byte ColorFormat;

        [FieldOffset(9)]
        public byte Colorimetry;

        [FieldOffset(10)]
        public byte DynamicRange;

        [FieldOffset(12)]
        public uint Bpc;

        [FieldOffset(16)]
        public uint SelectionPolicy;

        [FieldOffset(20)]
        public uint Depth;
    }
}
