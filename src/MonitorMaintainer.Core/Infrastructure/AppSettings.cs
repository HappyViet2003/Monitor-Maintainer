using System.IO.Abstractions;

namespace MonitorMaintainer.Core.Infrastructure;

/// <summary>User settings stored in <c>settings.json</c>.</summary>
public sealed record AppSettings
{
    /// <summary>Seconds before an unconfirmed change is reverted.</summary>
    public int CountdownSeconds { get; init; } = 15;

    /// <summary>Seconds to wait for a sound device that appears only after the switch (e.g. TV audio).</summary>
    public int AudioTimeoutSeconds { get; init; } = 15;

    /// <summary>Hotkey that restores the last confirmed configuration.</summary>
    public string EmergencyHotkey { get; init; } = "Ctrl+Alt+Shift+R";

    /// <summary>Release the user chose to skip ("Version überspringen"), e.g. "0.2.0".</summary>
    public string? SkippedUpdateVersion { get; init; }

    /// <summary>Release already announced by dialog or notification, so it is announced only once.</summary>
    public string? NotifiedUpdateVersion { get; init; }

    public AppSettings Normalized() => this with
    {
        CountdownSeconds = Math.Clamp(CountdownSeconds, 5, 120),
        AudioTimeoutSeconds = Math.Clamp(AudioTimeoutSeconds, 0, 120),
        EmergencyHotkey = string.IsNullOrWhiteSpace(EmergencyHotkey) ? "Ctrl+Alt+Shift+R" : EmergencyHotkey,
    };
}

public sealed class SettingsStore(AppPaths paths, IFileSystem fileSystem)
{
    public AppSettings Load()
    {
        try
        {
            return (JsonFile.Read<AppSettings>(fileSystem, paths.SettingsFile) ?? new AppSettings()).Normalized();
        }
        catch (InvalidDataException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        JsonFile.WriteAtomic(fileSystem, paths.SettingsFile, settings.Normalized());
    }
}
