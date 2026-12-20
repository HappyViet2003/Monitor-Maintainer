namespace MonitorMaintainer.Core.Abstractions;

/// <summary>
/// Windows display scaling of a source, relative to the recommended value
/// (<c>DISPLAYCONFIG_SOURCE_DPI_SCALE_GET</c>). 0 is the recommended scale, -1 one step below, and so on.
/// </summary>
public sealed record RawDpiScale(int MinRelative, int CurrentRelative, int MaxRelative);

/// <summary>HDR and scaling changes (CCD device info calls).</summary>
public interface IDisplayExtrasApi
{
    /// <summary>Switches Windows HDR of a target on or off.</summary>
    /// <exception cref="DisplayApiException">Windows refused the change.</exception>
    void SetHdr(AdapterId adapter, uint targetId, bool enabled);

    /// <summary>Scaling of a source; <c>null</c> when Windows does not report it.</summary>
    RawDpiScale? GetDpiScale(AdapterId adapter, uint sourceId);

    /// <summary>Sets the scaling of a source relative to the recommended value.</summary>
    /// <exception cref="DisplayApiException">Windows refused the change.</exception>
    void SetDpiScale(AdapterId adapter, uint sourceId, int relative);
}
