namespace MonitorMaintainer.Core.Abstractions;

/// <summary>GDI display mode API (<c>EnumDisplaySettings</c>).</summary>
public interface IDisplayModeApi
{
    /// <summary>Current mode of an attached GDI device or <c>null</c> if it is not attached.</summary>
    RawDisplayMode? GetCurrentMode(string gdiDeviceName);

    /// <summary>All modes the driver offers for the GDI device.</summary>
    IReadOnlyList<RawDisplayMode> GetSupportedModes(string gdiDeviceName);

    /// <summary>Sets mode, position and primary monitor for all given devices in one commit.</summary>
    /// <exception cref="DisplayApiException">Windows rejected a mode.</exception>
    void ApplyModes(IReadOnlyList<ModeChange> changes);
}
