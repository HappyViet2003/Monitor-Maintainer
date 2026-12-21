using System.IO.Abstractions;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace MonitorMaintainer.Core.Updates;

/// <summary>
/// Downloads a release EXE into the updates folder, checks its SHA256 and swaps it with the running EXE.
/// Windows lets a running EXE be renamed (not deleted), so the old one becomes <c>Monitor-Maintainer.exe.old</c>
/// and is removed at the next start.
/// </summary>
public sealed class UpdatePackage(HttpClient http, IFileSystem fileSystem, string updatesDirectory, string? currentExe, ReleaseVersion current) : IUpdatePackage
{
    private const int BufferSize = 81920;

    /// <summary>True only for the published single-file EXE; a build folder has <c>Monitor-Maintainer.dll</c> next to it.</summary>
    public bool CanInstall =>
        currentExe is not null
        && string.Equals(Path.GetFileName(currentExe), GitHubReleaseSource.ExeAssetName, StringComparison.OrdinalIgnoreCase)
        && fileSystem.File.Exists(currentExe)
        && !fileSystem.File.Exists(Path.Combine(Path.GetDirectoryName(currentExe) ?? string.Empty, "Monitor-Maintainer.dll"));

    public static string OldFile(string exe) => exe + ".old";

    /// <exception cref="HttpRequestException">The download failed.</exception>
    /// <exception cref="InvalidDataException">The checksum is missing or does not match; the file is deleted.</exception>
    public async Task<string> DownloadAsync(ReleaseInfo release, IProgress<int>? progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);
        fileSystem.Directory.CreateDirectory(updatesDirectory);
        var target = Path.Combine(updatesDirectory, $"Monitor-Maintainer-{release.Version}.exe");
        var part = target + ".part";

        var expected = ParseChecksum(await GetStringAsync(release.Sha256Url, cancellationToken).ConfigureAwait(false));
        progress?.Report(0);

        using var request = Request(release.ExeUrl);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (source.ConfigureAwait(false))
        {
            var file = fileSystem.File.Create(part);
            await using (file.ConfigureAwait(false))
            {
                var buffer = new byte[BufferSize];
                long done = 0;
                var lastPercent = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    hash.AppendData(buffer, 0, read);
                    done += read;
                    var percent = total is > 0 ? (int)Math.Min(99, done * 100 / total.Value) : 0;
                    if (percent != lastPercent)
                    {
                        lastPercent = percent;
                        progress?.Report(percent);
                    }
                }
            }
        }

        var actual = Convert.ToHexStringLower(hash.GetHashAndReset());
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            fileSystem.File.Delete(part);
            throw new InvalidDataException("Die Prüfsumme der heruntergeladenen Datei stimmt nicht. Das Update wurde verworfen.");
        }

        fileSystem.File.Move(part, target, overwrite: true);
        progress?.Report(100);
        return target;
    }

    /// <exception cref="InvalidOperationException">The app does not run from a published EXE.</exception>
    /// <exception cref="IOException">The swap failed; the running EXE is back in place.</exception>
    public void Install(string downloadedFile)
    {
        if (!CanInstall)
        {
            throw new InvalidOperationException("Die App läuft nicht aus einer veröffentlichten Monitor-Maintainer.exe. Bitte die neue Version herunterladen.");
        }

        var exe = currentExe!;
        var old = OldFile(exe);
        if (fileSystem.File.Exists(old))
        {
            fileSystem.File.Delete(old);
        }

        fileSystem.File.Move(exe, old);
        try
        {
            fileSystem.File.Move(downloadedFile, exe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            fileSystem.File.Move(old, exe);
            throw new IOException($"Die neue Version konnte nicht an ihren Platz gelegt werden: {ex.Message}", ex);
        }
    }

    /// <summary>At startup: removes the previous EXE and leftover downloads. Returns true when an old EXE was removed (an update just happened).</summary>
    public bool CleanUp()
    {
        var removedOld = false;
        try
        {
            if (currentExe is not null && fileSystem.File.Exists(OldFile(currentExe)))
            {
                fileSystem.File.Delete(OldFile(currentExe));
                removedOld = true;
            }

            if (fileSystem.Directory.Exists(updatesDirectory))
            {
                fileSystem.Directory.Delete(updatesDirectory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still locked (the old process is ending); the next start tries again.
        }

        return removedOld;
    }

    /// <summary>Reads the first 64 hex digits of a <c>sha256sum</c>-style line.</summary>
    /// <exception cref="InvalidDataException">No checksum found.</exception>
    public static string ParseChecksum(string text)
    {
        var token = text?.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        if (token.Length != 64 || !token.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException("Die Prüfsummen-Datei des Releases ist unlesbar.");
        }

        return token;
    }

    private async Task<string> GetStringAsync(Uri url, CancellationToken cancellationToken)
    {
        using var request = Request(url);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private HttpRequestMessage Request(Uri url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(GitHubReleaseSource.UserAgent(current));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        return request;
    }
}
