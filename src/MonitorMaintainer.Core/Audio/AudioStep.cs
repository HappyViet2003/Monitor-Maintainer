using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Audio;

/// <summary>
/// Sets the default sound output of a profile. Devices that belong to a monitor (e.g. TV audio over HDMI)
/// only appear after the monitor is switched on, so the step waits for them up to a timeout.
/// </summary>
public sealed class AudioStep(IAudioEndpointApi api, TimeProvider time, Func<TimeSpan> timeout) : IProfileStep
{
    /// <summary>How often the device list is checked while waiting.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    public Profile Capture(Profile profile, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(profile);
        try
        {
            return api.GetDefaultOutput() is { } current ? profile with { Audio = new AudioTarget(current.Id, current.Name) } : profile;
        }
        catch (AudioApiException)
        {
            return profile;
        }
    }

    public async Task<IReadOnlyList<string>> ApplyAsync(Profile profile, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Audio is not { } target)
        {
            return [];
        }

        try
        {
            if (api.GetDefaultOutput()?.Id == target.EndpointId)
            {
                return [];
            }

            var endpoint = await WaitForAsync(target, cancellationToken).ConfigureAwait(false);
            if (endpoint is null)
            {
                return [$"Sound-Gerät „{target.Name}“ wurde nicht gefunden (nach {timeout().TotalSeconds:0} s gewartet)."];
            }

            api.SetDefaultOutput(endpoint.Id);
            var now = api.GetDefaultOutput();
            return now?.Id == endpoint.Id ? [] : [$"Sound-Ausgang ist „{now?.Name ?? "keiner"}“ statt „{target.Name}“."];
        }
        catch (AudioApiException ex)
        {
            return [$"Sound-Ausgang „{target.Name}“ konnte nicht gesetzt werden: {ex.Message}"];
        }
    }

    /// <summary>Finds the device by id, otherwise by a unique name (ids change when drivers are reinstalled).</summary>
    public static AudioEndpoint? Find(IReadOnlyList<AudioEndpoint> outputs, AudioTarget target)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        ArgumentNullException.ThrowIfNull(target);
        var byId = outputs.FirstOrDefault(o => string.Equals(o.Id, target.EndpointId, StringComparison.OrdinalIgnoreCase));
        if (byId is not null)
        {
            return byId;
        }

        var byName = outputs.Where(o => string.Equals(o.Name, target.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        return byName.Count == 1 ? byName[0] : null;
    }

    private async Task<AudioEndpoint?> WaitForAsync(AudioTarget target, CancellationToken cancellationToken)
    {
        var deadline = time.GetUtcNow() + timeout();
        while (true)
        {
            if (Find(api.ListOutputs(), target) is { } found)
            {
                return found;
            }

            if (time.GetUtcNow() >= deadline)
            {
                return null;
            }

            await Task.Delay(PollInterval, time, cancellationToken).ConfigureAwait(false);
        }
    }
}
