using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Abstractions;

/// <summary>NVIDIA output color (bit depth, dynamic range, color format) per display, like the NVIDIA Control Panel.</summary>
public interface INvidiaColorApi
{
    /// <summary>False when no NVIDIA driver is installed.</summary>
    bool IsAvailable { get; }

    /// <summary>Current settings of a display (GDI name such as <c>\\.\DISPLAY1</c>); <c>null</c> when it is not driven by NVIDIA.</summary>
    NvidiaColorSettings? Get(string gdiDeviceName);

    /// <summary>Asks the driver whether the combination works with the current mode of the display.</summary>
    bool IsSupported(string gdiDeviceName, NvidiaColorSettings settings);

    /// <exception cref="NvidiaApiException">The driver refused the change.</exception>
    void Set(string gdiDeviceName, NvidiaColorSettings settings);
}

/// <summary>An NVAPI call failed.</summary>
public sealed class NvidiaApiException : Exception
{
    public NvidiaApiException()
    {
    }

    public NvidiaApiException(string message)
        : base(message)
    {
    }

    public NvidiaApiException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
