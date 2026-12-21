using System.IO;
using System.IO.Abstractions;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Audio;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Power;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Native.Power;
using MonitorMaintainer.Native.Shell;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.App.Services;

/// <summary>Composition root: creates every service of the tray app once.</summary>
internal sealed class AppServices : IDisposable
{
    private readonly IKeepAwakeApi _keepAwakeApi;

    public AppServices(AppPaths paths, IDisplayConfigApi config, IDisplayModeApi modes, IDisplayExtrasApi extras, INvidiaColorApi nvidia, IAudioEndpointApi audio, bool simulated)
    {
        Paths = paths;
        Config = config;
        Modes = modes;
        Audio = audio;
        Simulated = simulated;
        var fileSystem = new FileSystem();
        SettingsStore = new SettingsStore(paths, fileSystem);
        Settings = SettingsStore.Load();
        Steps =
        [
            new HdrStep(config, extras, TimeProvider.System),
            new ScalingStep(config, extras),
            new NvidiaColorStep(nvidia),
            new AudioStep(audio, TimeProvider.System, () => TimeSpan.FromSeconds(Settings.AudioTimeoutSeconds)),
        ];
        Safety = new SafetyStore(paths, fileSystem);
        Library = new ProfileLibrary(new ProfileStore(paths, fileSystem));
        ModeCache = new ModeCache(paths, fileSystem);
        ModeCache.Load();
        Applier = new ProfileApplier(config, modes, Steps, Safety);
        Autostart = simulated || Environment.ProcessPath is null ? null : new RegistryAutostart(Environment.ProcessPath);
        _keepAwakeApi = simulated ? new SimulatedKeepAwake() : new PowerRequestKeepAwake();
        KeepAwake = new KeepAwake(_keepAwakeApi, TimeProvider.System);
    }

    public AppPaths Paths { get; }

    public IAudioEndpointApi Audio { get; }

    /// <summary>Current settings; replaced when the user saves new ones.</summary>
    public AppSettings Settings { get; set; }

    public IDisplayConfigApi Config { get; }

    public IDisplayModeApi Modes { get; }

    public bool Simulated { get; }

    public List<IProfileStep> Steps { get; }

    public SafetyStore Safety { get; }

    public ProfileLibrary Library { get; }

    public SettingsStore SettingsStore { get; }

    public ProfileApplier Applier { get; }

    public RegistryAutostart? Autostart { get; }

    public ModeCache ModeCache { get; }

    /// <summary>"Bildschirm anlassen" from the tray menu.</summary>
    public KeepAwake KeepAwake { get; }

    /// <summary>Lets the display turn off again when the app ends.</summary>
    public void Dispose()
    {
        try
        {
            KeepAwake.Dispose();
        }
        catch (InvalidOperationException ex)
        {
            AppLog.Error("Bildschirm anlassen nicht beendet", ex);
        }

        (_keepAwakeApi as IDisposable)?.Dispose();
    }

    /// <summary>Reads all monitors and remembers the modes of the active ones.</summary>
    public DisplayInventory ReadInventory()
    {
        var inventory = new DisplayEnumerator(Config, Modes).Enumerate();
        try
        {
            if (ModeCache.Update(inventory))
            {
                ModeCache.Save();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Modus-Cache nicht gespeichert", ex);
        }

        return inventory;
    }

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
