namespace MonitorMaintainer.Core.Abstractions;

/// <summary>
/// Opaque, implementation-owned copy of the active display configuration, used to restore it exactly.
/// Only valid until the next reboot (it contains adapter LUIDs).
/// </summary>
public sealed record RawDisplayConfig(string Format, byte[] Data);

/// <summary>A source-to-target path that should be active.</summary>
public sealed record PathSelection(AdapterId SourceAdapter, uint SourceId, AdapterId TargetAdapter, uint TargetId);

/// <summary>Mode, position and primary flag for one attached GDI device.</summary>
public sealed record ModeChange(string GdiDeviceName, int Width, int Height, int RefreshHz, int PositionX, int PositionY, bool IsPrimary);
