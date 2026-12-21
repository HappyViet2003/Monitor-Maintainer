using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MonitorMaintainer.Core.Updates;

/// <summary>Reads the latest release of the app from the public GitHub API (no account needed).</summary>
public sealed partial class GitHubReleaseSource(HttpClient http, string repository = GitHubReleaseSource.DefaultRepository) : IReleaseSource
{
    public const string DefaultRepository = "HappyViet2003/Monitor-Maintainer";
    public const string ExeAssetName = "Monitor-Maintainer.exe";
    public const string Sha256AssetName = "Monitor-Maintainer.exe.sha256";

    /// <summary>Opens the newest EXE directly in the browser (fallback when the in-app update fails).</summary>
    public Uri DirectDownloadUrl { get; } = new($"https://github.com/{repository}/releases/latest/download/{ExeAssetName}");

    public Uri LatestReleaseApi { get; } = new($"https://api.github.com/repos/{repository}/releases/latest");

    public async Task<UpdateCheckResult> CheckAsync(ReleaseVersion current, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApi);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.UserAgent.Add(UserAgent(current));
            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return UpdateCheckResult.UpToDate(); // No release published yet.
            }

            if (!response.IsSuccessStatusCode)
            {
                return UpdateCheckResult.Failed(string.Create(CultureInfo.InvariantCulture, $"GitHub antwortet mit Fehler {(int)response.StatusCode}."));
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (Parse(json) is not { } release)
            {
                return UpdateCheckResult.Failed($"Das neueste Release enthält keine {ExeAssetName} mit Prüfsumme.");
            }

            return release.Version > current ? UpdateCheckResult.Available(release) : UpdateCheckResult.UpToDate(release);
        }
        catch (HttpRequestException)
        {
            return UpdateCheckResult.Failed("GitHub ist gerade nicht erreichbar (z. B. offline).");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return UpdateCheckResult.Failed("GitHub antwortet nicht (Zeitüberschreitung).");
        }
        catch (JsonException)
        {
            return UpdateCheckResult.Failed("Die Antwort von GitHub ist unlesbar.");
        }
    }

    /// <summary>Generic client name GitHub requires; carries only the app version.</summary>
    public static ProductInfoHeaderValue UserAgent(ReleaseVersion current)
    {
        ArgumentNullException.ThrowIfNull(current);
        return new ProductInfoHeaderValue("Monitor-Maintainer", current.ToString());
    }

    /// <summary>Reads a GitHub release JSON; <c>null</c> when it is a draft, has no version tag or lacks the EXE or its SHA256 file.</summary>
    /// <exception cref="JsonException">The text is not JSON.</exception>
    public static ReleaseInfo? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || Bool(root, "draft"))
        {
            return null;
        }

        var tag = Text(root, "tag_name");
        if (ReleaseVersion.TryParse(tag) is not { } version)
        {
            return null;
        }

        Uri? exe = null;
        Uri? sha = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = Text(asset, "name");
                var url = Url(asset, "browser_download_url");
                if (string.Equals(name, ExeAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    exe = url;
                }
                else if (string.Equals(name, Sha256AssetName, StringComparison.OrdinalIgnoreCase))
                {
                    sha = url;
                }
            }
        }

        if (exe is null || sha is null)
        {
            return null;
        }

        var title = Text(root, "name");
        return new ReleaseInfo(
            version,
            tag!,
            string.IsNullOrWhiteSpace(title) ? tag! : title,
            PlainNotes(Text(root, "body")),
            exe,
            sha,
            Url(root, "html_url") ?? exe);
    }

    /// <summary>Turns the release notes (Markdown) into plain text for the dialog: no headings, bold or HTML comments, "•" for list items.</summary>
    public static string PlainNotes(string? markdown)
    {
        var text = HtmlComment().Replace(markdown ?? string.Empty, string.Empty);
        var lines = text.ReplaceLineEndings("\n").Split('\n')
            .Select(line => line.Trim().TrimStart('#').Trim().Replace("**", string.Empty, StringComparison.Ordinal))
            .Select(line => line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal) ? "• " + line[2..] : line);
        return MultipleBlankLines().Replace(string.Join(Environment.NewLine, lines), Environment.NewLine + Environment.NewLine).Trim();
    }

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex HtmlComment();

    [GeneratedRegex(@"(\r?\n\s*){3,}")]
    private static partial Regex MultipleBlankLines();

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Bool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static Uri? Url(JsonElement element, string name) =>
        Uri.TryCreate(Text(element, name), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri : null;
}
