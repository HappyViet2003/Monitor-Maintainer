using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Audio;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Specs.Support;

/// <summary>
/// Per-scenario app state on top of the simulated hardware: sound, NVIDIA, profile file and safety net,
/// wired like the real app (see AppServices). Built on first use, so "Angenommen" steps can set the knobs first.
/// </summary>
public sealed class ProfileContext(HardwareContext hardware)
{
    public static readonly AppPaths Paths = new(@"C:\Benutzer\test\AppData\Roaming\Monitor-Maintainer");

    private SimulatedAudio? _audio;
    private SimulatedNvidia? _nvidia;
    private ProfileLibrary? _library;

    public MockFileSystem FileSystem { get; } = new();

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 20, 20, 0, 0, TimeSpan.FromHours(1)));

    public int AudioTimeoutSeconds { get; set; } = 15;

    public bool NvidiaAvailable { get; set; } = true;

    public SimulatedDisplayHardware Hardware => hardware.Hardware;

    public SimulatedAudio Audio => _audio ??= SimulatedAudio.ForFixture(Hardware);

    public SimulatedNvidia Nvidia => _nvidia ??= new SimulatedNvidia(Hardware, NvidiaAvailable);

    public ProfileLibrary Library
    {
        get
        {
            if (_library is null)
            {
                _library = new ProfileLibrary(new ProfileStore(Paths, FileSystem, Time));
                _library.Load();
            }

            return _library;
        }
    }

    public SafetyStore Safety => new(Paths, FileSystem);

    public DisplayInventory Inventory => new DisplayEnumerator(Hardware, Hardware).Enumerate();

    public ProfileApplyResult? LastResult { get; set; }

    public string? LastError { get; set; }

    /// <summary>A new applier, like after an app start: it only knows what is on disk.</summary>
    public ProfileApplier NewApplier() => new(
        Hardware,
        Hardware,
        [
            new HdrStep(Hardware, Hardware, Time),
            new ScalingStep(Hardware, Hardware),
            new NvidiaColorStep(Nvidia),
            new AudioStep(Audio, Time, () => TimeSpan.FromSeconds(AudioTimeoutSeconds)),
        ],
        Safety,
        Time);

    /// <summary>Simulates an app restart: the profiles are read from disk again.</summary>
    public void Restart() => _library = null;

    /// <summary>Runs code that waits on the fake clock (HDR settle, audio polling) by advancing it.</summary>
    public async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        var task = action();
        for (var i = 0; i < 100_000 && !task.IsCompleted; i++)
        {
            Time.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(1).ConfigureAwait(false);
        }

        return await task.ConfigureAwait(false);
    }

    public MonitorRef Ref(string name) =>
        MonitorRef.From(Inventory.FindByName(name) ?? throw new InvalidOperationException($"Bildschirm \"{name}\" ist nicht angeschlossen."));
}
