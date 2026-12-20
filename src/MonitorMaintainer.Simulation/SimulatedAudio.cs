using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Simulation;

/// <summary>A simulated sound device; <paramref name="Monitor"/> ties it to a monitor that must be switched on.</summary>
public sealed record SimulatedAudioDevice(string Id, string Name, string? Monitor = null);

/// <summary>
/// Simulated sound outputs. Devices tied to a monitor (HDMI/DP audio) exist only while that monitor is active,
/// optionally after a delay, like the TV audio on real hardware.
/// </summary>
public sealed class SimulatedAudio : IAudioEndpointApi
{
    private readonly List<SimulatedAudioDevice> _devices;
    private readonly SimulatedDisplayHardware? _display;
    private string? _defaultId;

    public SimulatedAudio(IEnumerable<SimulatedAudioDevice> devices, SimulatedDisplayHardware? display = null, string? defaultId = null)
    {
        ArgumentNullException.ThrowIfNull(devices);
        _devices = [.. devices];
        _display = display;
        _defaultId = defaultId ?? _devices.FirstOrDefault()?.Id;
    }

    /// <summary>Monitor-tied devices stay hidden for this many <see cref="ListOutputs"/> calls after they become possible.</summary>
    public int AppearAfterQueries { get; set; }

    /// <summary>When set, <see cref="SetDefaultOutput"/> fails with this message.</summary>
    public string? SetDefaultError { get; set; }

    /// <summary>When true, <see cref="SetDefaultOutput"/> silently does nothing (simulates a refused change).</summary>
    public bool IgnoreSetDefault { get; set; }

    public int ListCalls { get; private set; }

    public int SetDefaultCalls { get; private set; }

    /// <summary>Standard devices for the recorded PC: Realtek plus HDMI/DP audio of each monitor.</summary>
    public static SimulatedAudio ForFixture(SimulatedDisplayHardware display) => new(
        [
            new SimulatedAudioDevice("{0.0.0.00000000}.{sim-realtek-speakers}", "Lautsprecher (Realtek(R) Audio)"),
            new SimulatedAudioDevice("{0.0.0.00000000}.{sim-realtek-digital}", "Realtek Digital Output (Realtek(R) Audio)"),
            new SimulatedAudioDevice("{0.0.0.00000000}.{sim-aoc}", "Q27G2SG4 (NVIDIA High Definition Audio)", "Q27G2SG4"),
            new SimulatedAudioDevice("{0.0.0.00000000}.{sim-lg-ultragear}", "LG ULTRAGEAR (NVIDIA High Definition Audio)", "LG ULTRAGEAR"),
            new SimulatedAudioDevice("{0.0.0.00000000}.{sim-lg-tv}", "LG TV SSCR2 (NVIDIA High Definition Audio)", "LG TV SSCR2"),
        ],
        display,
        "{0.0.0.00000000}.{sim-realtek-speakers}");

    public void Add(SimulatedAudioDevice device) => _devices.Add(device);

    public IReadOnlyList<AudioEndpoint> ListOutputs(bool includeInactive = false)
    {
        ListCalls++;
        var present = Present(ListCalls > AppearAfterQueries).ToHashSet();
        return includeInactive
            ? [.. _devices.Select(d => new AudioEndpoint(d.Id, d.Name, present.Contains(d)))]
            : [.. present.Select(d => new AudioEndpoint(d.Id, d.Name))];
    }

    public AudioEndpoint? GetDefaultOutput()
    {
        var device = Present(includeTied: true).FirstOrDefault(d => d.Id == _defaultId);
        return device is null ? null : new AudioEndpoint(device.Id, device.Name);
    }

    public void SetDefaultOutput(string endpointId)
    {
        SetDefaultCalls++;
        if (SetDefaultError is not null)
        {
            throw new AudioApiException(SetDefaultError);
        }

        if (!Present(includeTied: true).Any(d => d.Id == endpointId))
        {
            throw new AudioApiException($"Gerät {endpointId} ist nicht vorhanden.");
        }

        if (!IgnoreSetDefault)
        {
            _defaultId = endpointId;
        }
    }

    private IEnumerable<SimulatedAudioDevice> Present(bool includeTied)
    {
        var active = ActiveMonitors();
        return _devices.Where(d => d.Monitor is null || (includeTied && active.Contains(d.Monitor)));
    }

    private HashSet<string> ActiveMonitors()
    {
        if (_display is null)
        {
            return [];
        }

        var inventory = new DisplayEnumerator(_display, _display).Enumerate();
        return [.. inventory.Monitors.Where(m => m.IsActive).Select(m => m.Name)];
    }
}
