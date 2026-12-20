namespace MonitorMaintainer.Core.Abstractions;

/// <summary>Windows Connecting and Configuring Displays (CCD) API.</summary>
public interface IDisplayConfigApi
{
    /// <summary>Returns all paths (<paramref name="activeOnly"/> = false) or only the active ones.</summary>
    /// <exception cref="DisplayApiException">The query failed.</exception>
    IReadOnlyList<RawDisplayPath> QueryPaths(bool activeOnly);

    /// <summary>Returns the monitor name of a target or <c>null</c> if Windows does not know it.</summary>
    RawTargetName? GetTargetName(AdapterId adapter, uint targetId);

    /// <summary>Returns the GDI device name (e.g. <c>\\.\DISPLAY1</c>) of a source or <c>null</c>.</summary>
    string? GetSourceGdiName(AdapterId adapter, uint sourceId);

    /// <summary>Returns the HDR state of a target or <c>null</c> if it cannot be read.</summary>
    RawAdvancedColor? GetAdvancedColor(AdapterId adapter, uint targetId);
}
