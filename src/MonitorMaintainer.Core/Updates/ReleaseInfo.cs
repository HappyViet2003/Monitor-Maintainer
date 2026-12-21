namespace MonitorMaintainer.Core.Updates;

/// <summary>A published GitHub release with the EXE and its SHA256 file.</summary>
public sealed record ReleaseInfo(
    ReleaseVersion Version,
    string Tag,
    string Title,
    string Notes,
    Uri ExeUrl,
    Uri Sha256Url,
    Uri PageUrl);

public enum UpdateCheckStatus
{
    /// <summary>The installed version is the newest (or there is no release yet).</summary>
    UpToDate,

    /// <summary>A newer release is available.</summary>
    Available,

    /// <summary>GitHub could not be asked, e.g. offline.</summary>
    Failed,
}

/// <summary>Result of asking GitHub for the latest release.</summary>
public sealed record UpdateCheckResult(UpdateCheckStatus Status, ReleaseInfo? Release = null, string? Error = null)
{
    public static UpdateCheckResult UpToDate(ReleaseInfo? release = null) => new(UpdateCheckStatus.UpToDate, release);

    public static UpdateCheckResult Available(ReleaseInfo release) => new(UpdateCheckStatus.Available, release);

    public static UpdateCheckResult Failed(string error) => new(UpdateCheckStatus.Failed, Error: error);
}

/// <summary>Where releases come from (GitHub in the app, a fake in tests).</summary>
public interface IReleaseSource
{
    /// <summary>Asks for the latest release and compares it with <paramref name="current"/>. Never throws for network errors.</summary>
    Task<UpdateCheckResult> CheckAsync(ReleaseVersion current, CancellationToken cancellationToken = default);
}

/// <summary>Downloads and installs a release over the running EXE.</summary>
public interface IUpdatePackage
{
    /// <summary>False when the app does not run from a published EXE (e.g. from a build folder); then only a browser download is offered.</summary>
    bool CanInstall { get; }

    /// <summary>Downloads and verifies the EXE; returns the path of the verified file.</summary>
    Task<string> DownloadAsync(ReleaseInfo release, IProgress<int>? progress, CancellationToken cancellationToken = default);

    /// <summary>Puts the downloaded EXE in place of the running one (the running one is kept as <c>.old</c>).</summary>
    void Install(string downloadedFile);
}
