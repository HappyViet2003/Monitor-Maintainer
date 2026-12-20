using System.Runtime.InteropServices;
using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Native.Audio;

/// <summary>Sound outputs via Core Audio; the default is set with IPolicyConfig like the Windows sound settings do.</summary>
public sealed class CoreAudioEndpointApi : IAudioEndpointApi
{
    private const int ElementNotFound = unchecked((int)0x80070490);

    public IReadOnlyList<AudioEndpoint> ListOutputs(bool includeInactive = false)
    {
        var enumerator = CreateEnumerator();
        try
        {
            Check(enumerator.EnumAudioEndpoints(DataFlow.Render, includeInactive ? CoreAudioNative.DeviceStateKnown : CoreAudioNative.DeviceStateActive, out var collection), "EnumAudioEndpoints");
            try
            {
                Check(collection.GetCount(out var count), "GetCount");
                var result = new List<AudioEndpoint>(count);
                for (var i = 0; i < count; i++)
                {
                    Check(collection.Item(i, out var device), "Item");
                    try
                    {
                        result.Add(Describe(device));
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(device);
                    }
                }

                return result;
            }
            finally
            {
                Marshal.ReleaseComObject(collection);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    public AudioEndpoint? GetDefaultOutput()
    {
        var enumerator = CreateEnumerator();
        try
        {
            var hr = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device);
            if (hr == ElementNotFound)
            {
                return null;
            }

            Check(hr, "GetDefaultAudioEndpoint");
            try
            {
                return Describe(device);
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    public void SetDefaultOutput(string endpointId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointId);
        var policy = Create<IPolicyConfig>(CoreAudioNative.PolicyConfigClsid);
        try
        {
            foreach (var role in new[] { Role.Console, Role.Multimedia, Role.Communications })
            {
                Check(policy.SetDefaultEndpoint(endpointId, role), "SetDefaultEndpoint");
            }
        }
        finally
        {
            Marshal.ReleaseComObject(policy);
        }
    }

    private static AudioEndpoint Describe(IMMDevice device)
    {
        Check(device.GetId(out var id), "GetId");
        Check(device.OpenPropertyStore(CoreAudioNative.StgmRead, out var store), "OpenPropertyStore");
        try
        {
            var key = CoreAudioNative.FriendlyName;
            var name = id;
            if (store.GetValue(ref key, out var value) == 0)
            {
                try
                {
                    if (value.VarType == CoreAudioNative.VtLpwstr && value.Pointer != IntPtr.Zero)
                    {
                        name = Marshal.PtrToStringUni(value.Pointer) ?? id;
                    }
                }
                finally
                {
                    _ = CoreAudioNative.PropVariantClear(ref value);
                }
            }

            var active = device.GetState(out var state) != 0 || state == CoreAudioNative.DeviceStateActive;
            return new AudioEndpoint(id, name, active);
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    private static IMMDeviceEnumerator CreateEnumerator() => Create<IMMDeviceEnumerator>(CoreAudioNative.MMDeviceEnumeratorClsid);

    private static T Create<T>(Guid clsid)
    {
        try
        {
            var type = Type.GetTypeFromCLSID(clsid, throwOnError: true)!;
            return (T)Activator.CreateInstance(type)!;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            throw new AudioApiException($"Windows-Sound-Schnittstelle nicht verfügbar ({ex.Message}).", ex);
        }
    }

    private static void Check(int hr, string function)
    {
        if (hr != 0)
        {
            throw new AudioApiException($"{function} meldet 0x{hr:X8}.");
        }
    }
}
