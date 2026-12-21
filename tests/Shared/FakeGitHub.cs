using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MonitorMaintainer.Tests.Shared;

/// <summary>Answers HTTP requests from a table, like GitHub would; unknown URLs get 404.</summary>
public sealed class FakeHttp : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _routes = new(StringComparer.Ordinal);

    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>When set, every request fails like a missing network connection.</summary>
    public bool Offline { get; set; }

    public void Respond(string url, HttpStatusCode status, string body) =>
        _routes[url] = () => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8) };

    public void Respond(string url, byte[] body) =>
        _routes[url] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    public void Respond(string url, Func<HttpResponseMessage> response) => _routes[url] = response;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request);
        if (Offline)
        {
            throw new HttpRequestException("Kein Netz");
        }

        var url = request.RequestUri!.AbsoluteUri;
        return Task.FromResult(_routes.TryGetValue(url, out var respond) ? respond() : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

/// <summary>Builds GitHub release answers for <see cref="FakeHttp"/>.</summary>
public static class FakeReleases
{
    public const string Repository = "HappyViet2003/Monitor-Maintainer";
    public const string Api = $"https://api.github.com/repos/{Repository}/releases/latest";

    public static string ExeUrl(string version) => $"https://github.com/{Repository}/releases/download/v{version}/Monitor-Maintainer.exe";

    public static string ShaUrl(string version) => ExeUrl(version) + ".sha256";

    public static string PageUrl(string version) => $"https://github.com/{Repository}/releases/tag/v{version}";

    public static byte[] Exe(string version) => Encoding.UTF8.GetBytes($"MZ Monitor-Maintainer {version} " + new string('x', 300_000));

    public static string Checksum(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    public static string Json(string version, string notes = "", bool withExe = true, bool withSha = true, bool draft = false)
    {
        var assets = new List<object>();
        if (withExe)
        {
            assets.Add(new { name = "Monitor-Maintainer.exe", browser_download_url = ExeUrl(version) });
        }

        if (withSha)
        {
            assets.Add(new { name = "Monitor-Maintainer.exe.sha256", browser_download_url = ShaUrl(version) });
        }

        return JsonSerializer.Serialize(new
        {
            tag_name = $"v{version}",
            name = $"Monitor-Maintainer v{version}",
            body = notes,
            html_url = PageUrl(version),
            draft,
            assets,
        });
    }

    /// <summary>Publishes a complete release: API answer, EXE and matching SHA256 file.</summary>
    public static byte[] Publish(FakeHttp http, string version, string notes = "")
    {
        ArgumentNullException.ThrowIfNull(http);
        var exe = Exe(version);
        http.Respond(Api, HttpStatusCode.OK, Json(version, notes));
        http.Respond(ExeUrl(version), exe);
        http.Respond(ShaUrl(version), HttpStatusCode.OK, $"{Checksum(exe)}  Monitor-Maintainer.exe\n");
        return exe;
    }
}
