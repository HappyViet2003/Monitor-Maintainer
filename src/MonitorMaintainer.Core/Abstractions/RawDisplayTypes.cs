namespace MonitorMaintainer.Core.Abstractions;

/// <summary>One source-to-target path as reported by <c>QueryDisplayConfig</c>.</summary>
public sealed record RawDisplayPath(
    AdapterId SourceAdapter,
    uint SourceId,
    AdapterId TargetAdapter,
    uint TargetId,
    bool IsActive,
    bool TargetAvailable,
    uint RefreshNumerator,
    uint RefreshDenominator,
    int OutputTechnology);

/// <summary>Monitor name and identity as reported by <c>DISPLAYCONFIG_TARGET_DEVICE_NAME</c>.</summary>
public sealed record RawTargetName(
    string FriendlyName,
    string DevicePath,
    ushort EdidManufacturerId,
    ushort EdidProductCodeId,
    uint ConnectorInstance,
    int OutputTechnology);

/// <summary>Advanced color (HDR) state of a target.</summary>
public sealed record RawAdvancedColor(bool Supported, bool Enabled, int BitsPerColorChannel);

/// <summary>A display mode as reported by <c>EnumDisplaySettings</c>.</summary>
public sealed record RawDisplayMode(
    int Width,
    int Height,
    int RefreshHz,
    int BitsPerPixel,
    int PositionX,
    int PositionY,
    int Orientation);
