using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Displays;

/// <summary>Sets the Windows scaling (100 %, 125 %, …) per monitor.</summary>
public sealed class ScalingStep(IDisplayConfigApi config, IDisplayExtrasApi extras) : IProfileStep
{
    public Profile Capture(Profile profile, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var result = profile;
        foreach (var (display, monitor) in ProfileMonitors.Resolve(profile, inventory))
        {
            if (Read(monitor) is { } scale)
            {
                result = ProfileMonitors.Update(result, display.Monitor, d => d with { ScalePercent = DpiScale.Describe(scale.Raw).Current });
            }
        }

        return result;
    }

    public Task<IReadOnlyList<string>> ApplyAsync(Profile profile, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var messages = new List<string>();
        foreach (var (display, monitor) in ProfileMonitors.Resolve(profile, inventory))
        {
            if (display.ScalePercent is { } wanted && monitor.IsActive)
            {
                Apply(monitor, wanted, messages);
            }
        }

        return Task.FromResult<IReadOnlyList<string>>(messages);
    }

    private void Apply(MonitorInfo monitor, int wanted, List<string> messages)
    {
        if (Read(monitor) is not { } scale)
        {
            messages.Add($"Skalierung von „{monitor.Name}“ ist nicht lesbar.");
            return;
        }

        var info = DpiScale.Describe(scale.Raw);
        if (info.Current == wanted)
        {
            return;
        }

        if (DpiScale.ToRelative(wanted, scale.Raw) is not { } relative)
        {
            messages.Add($"Skalierung {wanted} % ist für „{monitor.Name}“ nicht möglich (erlaubt {info.Minimum}–{info.Maximum} %).");
            return;
        }

        try
        {
            extras.SetDpiScale(scale.Adapter, scale.SourceId, relative);
        }
        catch (DisplayApiException ex)
        {
            messages.Add($"Skalierung von „{monitor.Name}“ konnte nicht gesetzt werden: {ex.Message}");
            return;
        }

        var now = extras.GetDpiScale(scale.Adapter, scale.SourceId);
        if (now is null || DpiScale.Describe(now).Current != wanted)
        {
            messages.Add($"Skalierung von „{monitor.Name}“ ist {(now is null ? "unbekannt" : $"{DpiScale.Describe(now).Current} %")} statt {wanted} %.");
        }
    }

    private (AdapterId Adapter, uint SourceId, RawDpiScale Raw)? Read(MonitorInfo monitor)
    {
        if (!monitor.IsActive || ProfileMonitors.SourceOf(config, monitor) is not { } source)
        {
            return null;
        }

        return extras.GetDpiScale(source.Adapter, source.SourceId) is { } raw ? (source.Adapter, source.SourceId, raw) : null;
    }
}
