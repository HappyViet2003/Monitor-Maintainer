using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Displays;

/// <summary>Switches Windows HDR per monitor and checks the result.</summary>
public sealed class HdrStep(IDisplayConfigApi config, IDisplayExtrasApi extras, TimeProvider time) : IProfileStep
{
    /// <summary>Windows needs a moment until the new HDR state is reported.</summary>
    public static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(250);

    public const int ReadBackAttempts = 8;

    public Profile Capture(Profile profile, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var result = profile;
        foreach (var (display, monitor) in ProfileMonitors.Resolve(profile, inventory))
        {
            if (monitor.Hdr is { IsKnown: true, Supported: true })
            {
                result = ProfileMonitors.Update(result, display.Monitor, d => d with { Hdr = monitor.Hdr.Enabled });
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<string>> ApplyAsync(Profile profile, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var messages = new List<string>();
        foreach (var (display, monitor) in ProfileMonitors.Resolve(profile, inventory))
        {
            if (display.Hdr is not { } wanted || !monitor.IsActive || monitor.Hdr.Enabled == wanted)
            {
                continue;
            }

            if (!monitor.Hdr.Supported)
            {
                if (wanted)
                {
                    messages.Add($"„{monitor.Name}“ unterstützt kein HDR.");
                }

                continue;
            }

            try
            {
                extras.SetHdr(monitor.Adapter, monitor.TargetId, wanted);
            }
            catch (DisplayApiException ex)
            {
                messages.Add($"HDR für „{monitor.Name}“ konnte nicht {(wanted ? "eingeschaltet" : "ausgeschaltet")} werden: {ex.Message}");
                continue;
            }

            if (!await ReadsBackAsync(monitor, wanted, cancellationToken).ConfigureAwait(false))
            {
                messages.Add($"HDR von „{monitor.Name}“ ist noch {(wanted ? "aus" : "an")}.");
            }
        }

        return messages;
    }

    private async Task<bool> ReadsBackAsync(MonitorInfo monitor, bool wanted, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < ReadBackAttempts; attempt++)
        {
            if (config.GetAdvancedColor(monitor.Adapter, monitor.TargetId)?.Enabled == wanted)
            {
                return true;
            }

            await Task.Delay(SettleDelay, time, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }
}
