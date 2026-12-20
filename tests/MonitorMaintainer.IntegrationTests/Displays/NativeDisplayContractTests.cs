using MonitorMaintainer.Contracts;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Native.Displays;

namespace MonitorMaintainer.IntegrationTests.Displays;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class NativeDisplayContractTests : DisplayApiContract
{
    private readonly CcdDisplayConfigApi _config = new();
    private readonly GdiDisplayModeApi _modes = new();

    protected override IDisplayConfigApi Config => _config;

    protected override IDisplayModeApi Modes => _modes;

    protected override void RequireActiveDisplay() => NativeHardware.RequireActiveDisplay(_config);
}
