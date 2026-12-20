using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Displays;

/// <summary>
/// Sets the NVIDIA output color per monitor after HDR. Combinations the driver does not support for the
/// current mode (e.g. 4K 120 Hz over HDMI 2.0 only with YCbCr 4:2:0) are refused instead of applied.
/// </summary>
public sealed class NvidiaColorStep(INvidiaColorApi api) : IProfileStep
{
    public Profile Capture(Profile profile, DisplayInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!api.IsAvailable)
        {
            return profile;
        }

        var result = profile;
        foreach (var (display, monitor) in ProfileMonitors.Resolve(profile, inventory))
        {
            if (monitor is { IsActive: true, GdiDeviceName: { } gdi } && Read(gdi) is { } color)
            {
                result = ProfileMonitors.Update(result, display.Monitor, d => d with { Color = color });
            }
        }

        return result;
    }

    public Task<IReadOnlyList<string>> ApplyAsync(Profile profile, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var wanted = ProfileMonitors.Resolve(profile, inventory).Where(r => r.Display.Color is not null && r.Monitor.IsActive).ToList();
        if (wanted.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        if (!api.IsAvailable)
        {
            return Task.FromResult<IReadOnlyList<string>>(["NVIDIA-Farbe übersprungen: kein NVIDIA-Treiber gefunden."]);
        }

        var messages = new List<string>();
        foreach (var (display, monitor) in wanted)
        {
            Apply(monitor, display.Color!, messages);
        }

        return Task.FromResult<IReadOnlyList<string>>(messages);
    }

    private void Apply(MonitorInfo monitor, NvidiaColorSettings wanted, List<string> messages)
    {
        if (monitor.GdiDeviceName is not { } gdi || Read(gdi) is not { } current)
        {
            messages.Add($"NVIDIA-Farbe für „{monitor.Name}“ übersprungen: nicht an der NVIDIA-Grafikkarte.");
            return;
        }

        if (current.Satisfies(wanted))
        {
            return;
        }

        try
        {
            if (!api.IsSupported(gdi, wanted))
            {
                messages.Add($"„{monitor.Name}“ unterstützt {wanted} bei {monitor.CurrentMode} nicht.");
                return;
            }

            api.Set(gdi, wanted);
        }
        catch (NvidiaApiException ex)
        {
            messages.Add($"NVIDIA-Farbe für „{monitor.Name}“ konnte nicht gesetzt werden: {ex.Message}");
            return;
        }

        var now = Read(gdi);
        if (now is null || !now.Satisfies(wanted))
        {
            messages.Add($"NVIDIA-Farbe von „{monitor.Name}“ ist {now?.ToString() ?? "unbekannt"} statt {wanted}.");
        }
    }

    private NvidiaColorSettings? Read(string gdi)
    {
        try
        {
            return api.Get(gdi);
        }
        catch (NvidiaApiException)
        {
            return null;
        }
    }
}
