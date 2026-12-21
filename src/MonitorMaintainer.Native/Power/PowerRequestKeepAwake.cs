using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Native.Interop;

namespace MonitorMaintainer.Native.Power;

/// <summary>
/// Keeps the display on and the PC awake with a Windows power request. Unlike SetThreadExecutionState it does not
/// depend on the calling thread, and <c>powercfg /requests</c> lists it with <see cref="Reason"/>.
/// </summary>
public sealed class PowerRequestKeepAwake(string reason = PowerRequestKeepAwake.Reason) : IKeepAwakeApi, IDisposable
{
    public const string Reason = "Monitor Maintainer: Bildschirm anlassen";

    private readonly Lock _lock = new();
    private SafeFileHandle? _request;
    private bool _isSet;

    public void Set(bool keepAwake)
    {
        lock (_lock)
        {
            if (keepAwake == _isSet)
            {
                return;
            }

            var request = _request ??= Create(reason);
            if (keepAwake)
            {
                Check(PowerNative.PowerSetRequest(request, PowerNative.PowerRequestType.DisplayRequired), "PowerSetRequest (Bildschirm)");
                if (!PowerNative.PowerSetRequest(request, PowerNative.PowerRequestType.SystemRequired))
                {
                    var error = Marshal.GetLastPInvokeError();
                    PowerNative.PowerClearRequest(request, PowerNative.PowerRequestType.DisplayRequired);
                    throw Failure("PowerSetRequest (Standby)", error);
                }
            }
            else
            {
                Check(PowerNative.PowerClearRequest(request, PowerNative.PowerRequestType.DisplayRequired), "PowerClearRequest (Bildschirm)");
                Check(PowerNative.PowerClearRequest(request, PowerNative.PowerRequestType.SystemRequired), "PowerClearRequest (Standby)");
            }

            _isSet = keepAwake;
        }
    }

    /// <summary>Closing the handle ends the request.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _request?.Dispose();
            _request = null;
            _isSet = false;
        }
    }

    private static SafeFileHandle Create(string reason)
    {
        var context = new PowerNative.ReasonContext
        {
            Version = PowerNative.PowerRequestContextVersion,
            Flags = PowerNative.PowerRequestContextSimpleString,
            SimpleReasonString = reason,
        };
        var handle = PowerNative.PowerCreateRequest(ref context);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw Failure("PowerCreateRequest", error);
        }

        return handle;
    }

    private static void Check(bool ok, string call)
    {
        if (!ok)
        {
            throw Failure(call, Marshal.GetLastPInvokeError());
        }
    }

    private static InvalidOperationException Failure(string call, int error) =>
        new($"{call} fehlgeschlagen: {Marshal.GetPInvokeErrorMessage(error)} (Fehler {error}).");
}
