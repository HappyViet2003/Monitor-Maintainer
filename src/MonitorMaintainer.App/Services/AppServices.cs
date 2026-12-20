using System.IO.Abstractions;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Native.Shell;

namespace MonitorMaintainer.App.Services;

/// <summary>Composition root: creates every service of the tray app once.</summary>
internal sealed class AppServices
{
    public AppServices(AppPaths paths, IDisplayConfigApi config, IDisplayModeApi modes, bool simulated)
    {
        Paths = paths;
        Config = config;
        Modes = modes;
        Simulated = simulated;
        var fileSystem = new FileSystem();
        Steps = [];
        Safety = new SafetyStore(paths, fileSystem);
        Library = new ProfileLibrary(new ProfileStore(paths, fileSystem));
        SettingsStore = new SettingsStore(paths, fileSystem);
        Applier = new ProfileApplier(config, modes, Steps, Safety);
        Autostart = simulated || Environment.ProcessPath is null ? null : new RegistryAutostart(Environment.ProcessPath);
    }

    public AppPaths Paths { get; }

    public IDisplayConfigApi Config { get; }

    public IDisplayModeApi Modes { get; }

    public bool Simulated { get; }

    public List<IProfileStep> Steps { get; }

    public SafetyStore Safety { get; }

    public ProfileLibrary Library { get; }

    public SettingsStore SettingsStore { get; }

    public ProfileApplier Applier { get; }

    public RegistryAutostart? Autostart { get; }

    public DisplayInventory ReadInventory() => new DisplayEnumerator(Config, Modes).Enumerate();

    public Profile? FindActiveProfile()
    {
        try
        {
            return ActiveProfile.Find(Library.Profiles, ReadInventory());
        }
        catch (DisplayApiException)
        {
            return null;
        }
    }
}
