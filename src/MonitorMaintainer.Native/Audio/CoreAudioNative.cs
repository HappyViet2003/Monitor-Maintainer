using System.Runtime.InteropServices;

namespace MonitorMaintainer.Native.Audio;

#pragma warning disable SA1201, SA1600, CA1707 // COM declarations mirror the Windows SDK.

internal static class CoreAudioNative
{
    public const int DeviceStateActive = 1;

    /// <summary>Active, not present and unplugged (disabled devices are left out).</summary>
    public const int DeviceStateKnown = 1 | 4 | 8;
    public const int StgmRead = 0;
    public const ushort VtLpwstr = 31;

    public static readonly Guid MMDeviceEnumeratorClsid = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    public static readonly Guid PolicyConfigClsid = new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");

    public static PropertyKey FriendlyName => new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);

    [DllImport("ole32.dll")]
    public static extern int PropVariantClear(ref PropVariant value);
}

internal enum DataFlow
{
    Render = 0,
}

internal enum Role
{
    Console = 0,
    Multimedia = 1,
    Communications = 2,
}

[StructLayout(LayoutKind.Sequential)]
internal struct PropertyKey(Guid formatId, int propertyId)
{
    public Guid FormatId = formatId;
    public int PropertyId = propertyId;
}

[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct PropVariant
{
    [FieldOffset(0)]
    public ushort VarType;

    [FieldOffset(8)]
    public IntPtr Pointer;
}

[ComImport]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    [PreserveSig]
    int EnumAudioEndpoints(DataFlow dataFlow, int stateMask, out IMMDeviceCollection devices);

    [PreserveSig]
    int GetDefaultAudioEndpoint(DataFlow dataFlow, Role role, out IMMDevice device);

    [PreserveSig]
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
}

[ComImport]
[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceCollection
{
    [PreserveSig]
    int GetCount(out int count);

    [PreserveSig]
    int Item(int index, out IMMDevice device);
}

[ComImport]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    [PreserveSig]
    int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);

    [PreserveSig]
    int OpenPropertyStore(int access, out IPropertyStore store);

    [PreserveSig]
    int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);

    [PreserveSig]
    int GetState(out int state);
}

[ComImport]
[Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore
{
    [PreserveSig]
    int GetCount(out int count);

    [PreserveSig]
    int GetAt(int index, out PropertyKey key);

    [PreserveSig]
    int GetValue(ref PropertyKey key, out PropVariant value);
}

/// <summary>Undocumented but stable since Windows 7; used by the Windows sound settings and tools like SoundSwitch.</summary>
[ComImport]
[Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    [PreserveSig]
    int GetMixFormat(IntPtr a, IntPtr b);

    [PreserveSig]
    int GetDeviceFormat(IntPtr a, int b, IntPtr c);

    [PreserveSig]
    int ResetDeviceFormat(IntPtr a);

    [PreserveSig]
    int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);

    [PreserveSig]
    int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);

    [PreserveSig]
    int SetProcessingPeriod(IntPtr a, IntPtr b);

    [PreserveSig]
    int GetShareMode(IntPtr a, IntPtr b);

    [PreserveSig]
    int SetShareMode(IntPtr a, IntPtr b);

    [PreserveSig]
    int GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);

    [PreserveSig]
    int SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);

    [PreserveSig]
    int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, Role role);
}
#pragma warning restore SA1201, SA1600, CA1707
