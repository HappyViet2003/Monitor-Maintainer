using System.Globalization;

namespace MonitorMaintainer.Core.Abstractions;

/// <summary>Locally unique id of a graphics adapter. Changes after a reboot, so it is never persisted.</summary>
public readonly record struct AdapterId(uint LowPart, int HighPart)
{
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{HighPart:X8}{LowPart:X8}");
}
