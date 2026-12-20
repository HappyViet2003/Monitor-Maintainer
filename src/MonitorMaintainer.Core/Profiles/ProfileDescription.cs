using System.Globalization;

namespace MonitorMaintainer.Core.Profiles;

/// <summary>Human readable summaries of a profile for lists, menus and tooltips.</summary>
public static class ProfileDescription
{
    public static string Short(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var monitors = profile.Displays.Count == 0 ? "keine Bildschirme" : string.Join(" + ", profile.Displays.Select(d => d.Monitor.Name));
        return profile.Audio is null ? monitors : $"{monitors} · {profile.Audio.Name}";
    }

    public static IReadOnlyList<string> Lines(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var lines = profile.Displays.Select(Describe).ToList();
        lines.Add(profile.Audio is null ? "Sound: unverändert" : $"Sound: {profile.Audio.Name}");
        return lines;
    }

    public static string Describe(ProfileDisplay display)
    {
        ArgumentNullException.ThrowIfNull(display);
        var parts = new List<string>
        {
            display.Mode.ToString(),
            string.Create(CultureInfo.InvariantCulture, $"Position ({display.X}, {display.Y})"),
        };
        if (display.IsPrimary)
        {
            parts.Add("Hauptbildschirm");
        }

        if (display.Hdr is { } hdr)
        {
            parts.Add(hdr ? "HDR an" : "HDR aus");
        }

        if (display.ScalePercent is { } scale)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"Skalierung {scale} %"));
        }

        if (display.Color is { } color)
        {
            parts.Add(color.ToString());
        }

        return $"{display.Monitor.Name}: {string.Join(" · ", parts)}";
    }
}
