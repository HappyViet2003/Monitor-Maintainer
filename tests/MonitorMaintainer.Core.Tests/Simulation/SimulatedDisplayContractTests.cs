using MonitorMaintainer.Contracts;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Simulation;

public class SimulatedDisplayContractTests : DisplayApiContract
{
    private readonly SimulatedDisplayHardware _hw = HardwareFixtures.CreateHardware();

    protected override IDisplayConfigApi Config => _hw;

    protected override IDisplayModeApi Modes => _hw;
}
