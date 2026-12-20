using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Diagnostics;

/// <summary>Features that depend on Windows or driver support.</summary>
public enum Capability
{
    DisplayTopology,
    Hdr,
}

/// <summary>Result of a capability probe.</summary>
public sealed record CapabilityStatus(Capability Capability, bool IsAvailable, string? Reason)
{
    public string DisplayName => Capability switch
    {
        Capability.DisplayTopology => "Bildschirm-Topologie",
        Capability.Hdr => "HDR",
        _ => Capability.ToString(),
    };

    public static CapabilityStatus Available(Capability capability) => new(capability, true, null);

    public static CapabilityStatus Unavailable(Capability capability, string reason) => new(capability, false, reason);
}

/// <summary>All capability results; options of unavailable capabilities are greyed out in the UI.</summary>
public sealed record CapabilityReport(IReadOnlyList<CapabilityStatus> Entries)
{
    public bool IsAvailable(Capability capability) =>
        Entries.Any(e => e.Capability == capability && e.IsAvailable);

    public CapabilityStatus Get(Capability capability) =>
        Entries.FirstOrDefault(e => e.Capability == capability)
        ?? CapabilityStatus.Unavailable(capability, "Nicht geprüft.");
}

/// <summary>Read-only probe run at startup. It never changes the system.</summary>
public sealed class CapabilityChecker
{
    private readonly IDisplayConfigApi _config;
    private readonly IDisplayModeApi _modes;

    public CapabilityChecker(IDisplayConfigApi config, IDisplayModeApi modes)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modes);
        _config = config;
        _modes = modes;
    }

    public CapabilityReport Check()
    {
        DisplayInventory inventory;
        try
        {
            inventory = new DisplayEnumerator(_config, _modes).Enumerate();
        }
        catch (DisplayApiException ex)
        {
            var reason = $"Bildschirm-Konfiguration nicht lesbar: {ex.Message}";
            return new CapabilityReport(
            [
                CapabilityStatus.Unavailable(Capability.DisplayTopology, reason),
                CapabilityStatus.Unavailable(Capability.Hdr, reason),
            ]);
        }

        var topology = inventory.Active.Any()
            ? CapabilityStatus.Available(Capability.DisplayTopology)
            : CapabilityStatus.Unavailable(Capability.DisplayTopology, "Kein aktiver Bildschirm gefunden.");

        return new CapabilityReport([topology, CheckHdr(inventory)]);
    }

    private static CapabilityStatus CheckHdr(DisplayInventory inventory)
    {
        var active = inventory.Active.ToList();
        if (active.Count == 0 || active.All(m => !m.Hdr.IsKnown))
        {
            return CapabilityStatus.Unavailable(Capability.Hdr, "Windows liefert keine HDR-Informationen.");
        }

        return inventory.Monitors.Any(m => m.Hdr.Supported)
            ? CapabilityStatus.Available(Capability.Hdr)
            : CapabilityStatus.Unavailable(Capability.Hdr, "Kein angeschlossener Bildschirm unterstützt HDR.");
    }
}
