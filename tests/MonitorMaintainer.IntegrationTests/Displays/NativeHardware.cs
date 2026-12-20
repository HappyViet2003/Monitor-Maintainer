using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.IntegrationTests.Displays;

internal static class NativeHardware
{
    /// <summary>Skips the test on machines without an active display (headless CI runners).</summary>
    public static void RequireActiveDisplay(IDisplayConfigApi config)
    {
        IReadOnlyList<RawDisplayPath> active;
        try
        {
            active = config.QueryPaths(activeOnly: true);
        }
        catch (DisplayApiException ex)
        {
            Assert.Skip($"Keine Bildschirm-Konfiguration verfügbar: {ex.Message}");
            return;
        }

        Assert.SkipWhen(active.Count == 0, "Kein aktiver Bildschirm vorhanden.");
    }
}
