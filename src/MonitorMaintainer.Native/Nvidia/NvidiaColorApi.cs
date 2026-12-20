using System.Runtime.InteropServices;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Native.Nvidia;

/// <summary>NVIDIA output color via NVAPI (NvAPI_Disp_ColorControl).</summary>
public sealed unsafe class NvidiaColorApi : INvidiaColorApi
{
    private readonly Lazy<Functions?> _functions = new(Load);

    public bool IsAvailable => _functions.Value is not null;

    public NvidiaColorSettings? Get(string gdiDeviceName)
    {
        if (_functions.Value is not { } nv || DisplayId(nv, gdiDeviceName) is not { } id)
        {
            return null;
        }

        var data = NewData(NvApiNative.CmdGet);
        var status = nv.ColorControl(id, &data);
        return status == NvApiNative.Ok ? ToSettings(data) : null;
    }

    public bool IsSupported(string gdiDeviceName, NvidiaColorSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.DriverDefault)
        {
            return true;
        }

        var nv = Require();
        var id = DisplayId(nv, gdiDeviceName) ?? throw new NvidiaApiException($"{gdiDeviceName} hängt nicht an der NVIDIA-Grafikkarte.");
        var data = FromSettings(NvApiNative.CmdIsSupportedColor, settings);
        return nv.ColorControl(id, &data) == NvApiNative.Ok;
    }

    public void Set(string gdiDeviceName, NvidiaColorSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var nv = Require();
        var id = DisplayId(nv, gdiDeviceName) ?? throw new NvidiaApiException($"{gdiDeviceName} hängt nicht an der NVIDIA-Grafikkarte.");

        if (settings.DriverDefault)
        {
            SetDriverDefault(nv, id);
            return;
        }

        var data = FromSettings(NvApiNative.CmdSet, settings);
        Check(nv.ColorControl(id, &data), "Farbe setzen");
    }

    /// <summary>
    /// "Standard-Farbeinstellungen verwenden": the driver accepts this with DEFAULT or AUTO values depending
    /// on the driver version, so the variants are tried in order.
    /// </summary>
    private static void SetDriverDefault(Functions nv, uint id)
    {
        foreach (var (format, colorimetry) in new (byte, byte)[] { (NvApiNative.FormatDefault, NvApiNative.ColorimetryDefault), (NvApiNative.FormatAuto, NvApiNative.ColorimetryAuto) })
        {
            var data = NewData(NvApiNative.CmdSet);
            data.ColorFormat = format;
            data.Colorimetry = colorimetry;
            data.DynamicRange = NvApiNative.DynamicRangeAuto;
            data.Bpc = NvApiNative.BpcDefault;
            data.SelectionPolicy = NvApiNative.PolicyBestQuality;
            data.Depth = NvApiNative.DesktopDepthDefault;
            if (nv.ColorControl(id, &data) == NvApiNative.Ok)
            {
                return;
            }
        }

        var fallback = NewData(NvApiNative.CmdGetDefault);
        Check(nv.ColorControl(id, &fallback), "Standardfarbe lesen");
        fallback.Cmd = NvApiNative.CmdSet;
        fallback.SelectionPolicy = NvApiNative.PolicyBestQuality;
        Check(nv.ColorControl(id, &fallback), "Standardfarbe setzen");
    }

    internal static NvidiaColorSettings? ToSettings(NvApiNative.ColorDataV5 data)
    {
        var bits = data.Bpc switch
        {
            1 => 6,
            2 => 8,
            3 => 10,
            4 => 12,
            5 => 16,
            _ => 0,
        };
        var format = data.ColorFormat switch
        {
            0 => NvidiaColorFormat.Rgb,
            1 => NvidiaColorFormat.YCbCr422,
            2 => NvidiaColorFormat.YCbCr444,
            3 => NvidiaColorFormat.YCbCr420,
            _ => (NvidiaColorFormat?)null,
        };
        if (bits == 0 || format is null || data.DynamicRange > 1)
        {
            return null;
        }

        var range = data.DynamicRange == 1 ? NvidiaDynamicRange.Limited : NvidiaDynamicRange.Full;
        return new NvidiaColorSettings(bits, range, format.Value) { DriverDefault = data.SelectionPolicy == NvApiNative.PolicyBestQuality };
    }

    internal static NvApiNative.ColorDataV5 FromSettings(byte cmd, NvidiaColorSettings settings)
    {
        var data = NewData(cmd);
        data.ColorFormat = settings.Format switch
        {
            NvidiaColorFormat.YCbCr422 => 1,
            NvidiaColorFormat.YCbCr444 => 2,
            NvidiaColorFormat.YCbCr420 => 3,
            _ => 0,
        };
        data.Colorimetry = NvApiNative.ColorimetryAuto;
        data.DynamicRange = settings.Range == NvidiaDynamicRange.Limited ? (byte)1 : (byte)0;
        data.Bpc = settings.BitsPerColor switch
        {
            6 => 1u,
            8 => 2u,
            10 => 3u,
            12 => 4u,
            16 => 5u,
            _ => throw new NvidiaApiException($"{settings.BitsPerColor} bit pro Farbe gibt es nicht."),
        };
        data.SelectionPolicy = NvApiNative.PolicyUser;
        data.Depth = NvApiNative.DesktopDepthDefault;
        return data;
    }

    private static NvApiNative.ColorDataV5 NewData(byte cmd) => new()
    {
        Version = NvApiNative.ColorDataV5Version,
        Size = (ushort)sizeof(NvApiNative.ColorDataV5),
        Cmd = cmd,
    };

    private static uint? DisplayId(Functions nv, string gdiDeviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gdiDeviceName);
        var name = Marshal.StringToHGlobalAnsi(gdiDeviceName);
        try
        {
            uint id;
            return nv.GetDisplayIdByDisplayName((byte*)name, &id) == NvApiNative.Ok ? id : null;
        }
        finally
        {
            Marshal.FreeHGlobal(name);
        }
    }

    private static void Check(int status, string what)
    {
        if (status != NvApiNative.Ok)
        {
            throw new NvidiaApiException($"NVAPI {what}: Fehler {status}.");
        }
    }

    private static Functions? Load()
    {
        if (!NativeLibrary.TryLoad("nvapi64.dll", out var library)
            || !NativeLibrary.TryGetExport(library, "nvapi_QueryInterface", out var queryExport))
        {
            return null;
        }

        var query = (delegate* unmanaged[Cdecl]<uint, IntPtr>)queryExport;
        var initialize = query(NvApiNative.InitializeId);
        var byName = query(NvApiNative.GetDisplayIdByDisplayNameId);
        var colorControl = query(NvApiNative.ColorControlId);
        if (initialize == IntPtr.Zero || byName == IntPtr.Zero || colorControl == IntPtr.Zero)
        {
            return null;
        }

        return ((delegate* unmanaged[Cdecl]<int>)initialize)() == NvApiNative.Ok
            ? new Functions(byName, colorControl)
            : null;
    }

    private Functions Require() => _functions.Value ?? throw new NvidiaApiException("Kein NVIDIA-Treiber gefunden.");

    private sealed class Functions(IntPtr byName, IntPtr colorControl)
    {
        public int GetDisplayIdByDisplayName(byte* name, uint* id) =>
            ((delegate* unmanaged[Cdecl]<byte*, uint*, int>)byName)(name, id);

        public int ColorControl(uint displayId, NvApiNative.ColorDataV5* data) =>
            ((delegate* unmanaged[Cdecl]<uint, NvApiNative.ColorDataV5*, int>)colorControl)(displayId, data);
    }
}
