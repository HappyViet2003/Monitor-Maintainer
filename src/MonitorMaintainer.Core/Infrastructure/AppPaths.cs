namespace MonitorMaintainer.Core.Infrastructure;

/// <summary>
/// Central place for every file and folder the app writes.
/// Default root is <c>%APPDATA%\Monitor-Maintainer</c>; the environment variable
/// <c>MM_DATA_DIR</c> overrides it (used by tests and portable setups).
/// </summary>
public sealed class AppPaths
{
    public const string AppFolderName = "Monitor-Maintainer";
    public const string DataDirVariable = "MM_DATA_DIR";

    public AppPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    public string Root { get; }

    public string ProfilesFile => Path.Combine(Root, "profiles.json");

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string PendingRevertFile => Path.Combine(Root, "pending-revert.json");

    public string LastConfirmedFile => Path.Combine(Root, "last-confirmed.json");

    public string ModesCacheFile => Path.Combine(Root, "modes-cache.json");

    public string LogsDirectory => Path.Combine(Root, "logs");

    /// <summary>Downloaded updates before they replace the EXE; emptied at every start.</summary>
    public string UpdatesDirectory => Path.Combine(Root, "updates");

    /// <summary>Resolves the paths for the current user.</summary>
    /// <param name="getEnvironmentVariable">Environment lookup; defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>.</param>
    /// <param name="getFolderPath">Special folder lookup; defaults to <see cref="Environment.GetFolderPath(Environment.SpecialFolder)"/>.</param>
    public static AppPaths ForCurrentUser(
        Func<string, string?>? getEnvironmentVariable = null,
        Func<Environment.SpecialFolder, string>? getFolderPath = null)
    {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;
        getFolderPath ??= Environment.GetFolderPath;

        var overrideDir = getEnvironmentVariable(DataDirVariable);
        if (!string.IsNullOrWhiteSpace(overrideDir))
        {
            return new AppPaths(overrideDir);
        }

        var appData = getFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            throw new InvalidOperationException("Der Ordner %APPDATA% konnte nicht ermittelt werden.");
        }

        return new AppPaths(Path.Combine(appData, AppFolderName));
    }
}
