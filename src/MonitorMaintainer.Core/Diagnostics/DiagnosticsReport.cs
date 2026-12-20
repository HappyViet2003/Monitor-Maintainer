using System.Globalization;
using System.Text;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Diagnostics;

/// <summary>Human-readable report printed by <c>Monitor-Maintainer.exe --diag</c>.</summary>
public static class DiagnosticsReport
{
    private const int MaxModesShown = 8;

    public static string Format(DisplayInventory inventory, CapabilityReport capabilities)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(capabilities);

        var sb = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;
        sb.AppendLine("Monitor Maintainer – Diagnose");
        sb.AppendLine();
        sb.AppendLine(ci, $"Bildschirme ({inventory.Monitors.Count}):");

        foreach (var m in inventory.Monitors)
        {
            var state = m.IsActive ? (m.IsPrimary ? "aktiv, Hauptbildschirm" : "aktiv") : "verfügbar, aus";
            sb.AppendLine(ci, $"- {m.Name} [{m.Identity.EdidId}] über {m.Output.ToDisplayName()}: {state}");
            if (m.IsActive)
            {
                sb.AppendLine(ci, $"    GDI: {m.GdiDeviceName ?? "-"}, Modus: {m.CurrentMode?.ToString() ?? "-"}, Position: {m.Position?.ToString() ?? "-"}");
            }

            sb.AppendLine(ci, $"    HDR: {FormatHdr(m.Hdr)}");
            if (m.SupportedModes.Count > 0)
            {
                var top = m.SupportedModes
                    .GroupBy(mode => (mode.Width, mode.Height))
                    .Take(MaxModesShown)
                    .Select(g => string.Create(ci, $"{g.Key.Width}x{g.Key.Height} ({string.Join("/", g.Select(x => x.RefreshHz).OrderDescending())} Hz)"));
                sb.AppendLine(ci, $"    Modi: {string.Join(", ", top)}");
            }

            sb.AppendLine(ci, $"    Pfad: {m.Identity.DevicePath}");
        }

        sb.AppendLine();
        sb.AppendLine("Funktionen:");
        foreach (var entry in capabilities.Entries)
        {
            sb.AppendLine(ci, $"- {entry.DisplayName}: {(entry.IsAvailable ? "verfügbar" : $"nicht verfügbar ({entry.Reason})")}");
        }

        return sb.ToString();
    }

    private static string FormatHdr(HdrInfo hdr)
    {
        if (!hdr.IsKnown)
        {
            return "unbekannt";
        }

        if (!hdr.Supported)
        {
            return "nicht unterstützt";
        }

        return hdr.Enabled
            ? string.Create(CultureInfo.InvariantCulture, $"an ({hdr.BitsPerColorChannel} bit)")
            : "möglich, aus";
    }
}
