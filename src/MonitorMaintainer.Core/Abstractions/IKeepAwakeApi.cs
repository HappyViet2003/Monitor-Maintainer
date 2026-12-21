namespace MonitorMaintainer.Core.Abstractions;

/// <summary>
/// Keeps the display on and the PC out of standby while set (Windows power request).
/// Locking the PC with Win+L stays possible.
/// </summary>
public interface IKeepAwakeApi
{
    /// <summary>Sets or clears the request. Setting the current state again does nothing.</summary>
    /// <exception cref="InvalidOperationException">Windows refused the request.</exception>
    void Set(bool keepAwake);
}
