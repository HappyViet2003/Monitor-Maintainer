using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Specs.Support;

/// <summary>Shared per-scenario state: the simulated hardware (injected by Reqnroll).</summary>
public sealed class HardwareContext
{
    private SimulatedDisplayHardware? _hardware;

    public SimulatedDisplayHardware Hardware =>
        _hardware ?? throw new InvalidOperationException("Es wurde keine Hardware-Aufnahme geladen.");

    public void Load(string fixtureName) => _hardware = HardwareFixtures.CreateHardware(fixtureName);
}
