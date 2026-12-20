using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace MonitorMaintainer.Native.Interop;

/// <summary>P/Invoke signatures and structures of the GDI display mode API. Pure declarations, no logic.</summary>
[ExcludeFromCodeCoverage(Justification = "Reine extern-Signaturen und Struct-Layouts.")]
internal static class GdiNative
{
    public const int EnumCurrentSettings = -1;
    public const int DispChangeSuccessful = 0;
    public const uint DmPosition = 0x20;
    public const uint DmPelsWidth = 0x80000;
    public const uint DmPelsHeight = 0x100000;
    public const uint DmDisplayFrequency = 0x400000;
    public const uint CdsUpdateRegistry = 0x1;
    public const uint CdsSetPrimary = 0x10;
    public const uint CdsNoReset = 0x10000000;

    /// <summary>DEVMODEW, display variant of the union.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;

        public ushort SpecVersion;
        public ushort DriverVersion;
        public ushort Size;
        public ushort DriverExtra;
        public uint Fields;
        public int PositionX;
        public int PositionY;
        public uint DisplayOrientation;
        public uint DisplayFixedOutput;
        public short Color;
        public short Duplex;
        public short YResolution;
        public short TTOption;
        public short Collate;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string FormName;

        public ushort LogPixels;
        public uint BitsPerPel;
        public uint PelsWidth;
        public uint PelsHeight;
        public uint DisplayFlags;
        public uint DisplayFrequency;
        public uint IcmMethod;
        public uint IcmIntent;
        public uint MediaType;
        public uint DitherType;
        public uint Reserved1;
        public uint Reserved2;
        public uint PanningWidth;
        public uint PanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumDisplaySettingsEx(string deviceName, int modeNum, ref DevMode devMode, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int ChangeDisplaySettingsEx(string deviceName, ref DevMode devMode, IntPtr hwnd, uint flags, IntPtr param);

    /// <summary>Commits all changes made with CDS_NORESET.</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int ChangeDisplaySettingsEx(string? deviceName, IntPtr devMode, IntPtr hwnd, uint flags, IntPtr param);
}
