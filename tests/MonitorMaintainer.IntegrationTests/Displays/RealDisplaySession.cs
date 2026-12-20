using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Native.Displays;

namespace MonitorMaintainer.IntegrationTests.Displays;

/// <summary>
/// Real display APIs for tests that change the configuration. Captures the state at the start and
/// always restores it on dispose, even when the test fails.
/// </summary>
internal sealed class RealDisplaySession : IDisposable
{
    private readonly RawDisplayConfig _initial;

    public RealDisplaySession(string variable)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(variable) == "1", $"Nur mit {variable}=1 (ändert die echte Bildschirm-Konfiguration).");
        NativeHardware.RequireActiveDisplay(Config);
        StateBefore = State();
        _initial = Config.CaptureConfig();
    }

    public CcdDisplayConfigApi Config { get; } = new();

    public GdiDisplayModeApi Modes { get; } = new();

    public IReadOnlyList<string> StateBefore { get; }

    public DisplaySetupApplier Applier => new(Config, Modes);

    public DisplayInventory Inventory() => new DisplayEnumerator(Config, Modes).Enumerate();

    /// <summary>Adapter-independent description of what the user sees.</summary>
    public IReadOnlyList<string> State() =>
        [.. Inventory().Monitors.Select(m => $"{m.Name}|{m.IsActive}|{m.CurrentMode}|{m.Position}|{m.IsPrimary}")];

    public void Dispose()
    {
        if (!State().SequenceEqual(StateBefore))
        {
            Config.RestoreConfig(_initial);
        }
    }
}
