using System.Net;
using System.Text.Json;
using MonitorMaintainer.Core.Updates;
using MonitorMaintainer.Tests.Shared;

namespace MonitorMaintainer.Core.Tests.Updates;

public sealed class GitHubReleaseSourceTests : IDisposable
{
    private static readonly ReleaseVersion Installed = new(0, 1, 1);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeHttp _http = new();
    private readonly HttpClient _client;
    private readonly GitHubReleaseSource _source;

    public GitHubReleaseSourceTests()
    {
        _client = new HttpClient(_http);
        _source = new GitHubReleaseSource(_client);
    }

    public void Dispose() => _client.Dispose();

    [Fact]
    public async Task Finds_a_newer_release_with_exe_and_checksum()
    {
        FakeReleases.Publish(_http, "0.2.0", "## Was ist neu\n- Updates in der App");

        var result = await _source.CheckAsync(Installed, Ct);

        result.Status.ShouldBe(UpdateCheckStatus.Available);
        var release = result.Release.ShouldNotBeNull();
        release.Version.ShouldBe(new ReleaseVersion(0, 2, 0));
        release.Tag.ShouldBe("v0.2.0");
        release.Title.ShouldBe("Monitor-Maintainer v0.2.0");
        release.Notes.ShouldBe($"Was ist neu{Environment.NewLine}• Updates in der App");
        release.ExeUrl.AbsoluteUri.ShouldBe(FakeReleases.ExeUrl("0.2.0"));
        release.Sha256Url.AbsoluteUri.ShouldBe(FakeReleases.ShaUrl("0.2.0"));
        release.PageUrl.AbsoluteUri.ShouldBe(FakeReleases.PageUrl("0.2.0"));
    }

    [Fact]
    public async Task Asks_the_public_api_with_a_generic_client_name()
    {
        FakeReleases.Publish(_http, "0.1.1");

        await _source.CheckAsync(Installed, Ct);

        var request = _http.Requests.ShouldHaveSingleItem();
        request.RequestUri!.AbsoluteUri.ShouldBe(FakeReleases.Api);
        request.Headers.UserAgent.ToString().ShouldBe("Monitor-Maintainer/0.1.1");
        request.Headers.Accept.ToString().ShouldBe("application/vnd.github+json");
        request.Headers.Authorization.ShouldBeNull();
        _source.LatestReleaseApi.AbsoluteUri.ShouldBe(FakeReleases.Api);
        _source.DirectDownloadUrl.AbsoluteUri.ShouldBe("https://github.com/HappyViet2003/Monitor-Maintainer/releases/latest/download/Monitor-Maintainer.exe");
    }

    [Theory]
    [InlineData("0.1.1")]
    [InlineData("0.1.0")]
    public async Task The_same_or_an_older_release_is_up_to_date(string published)
    {
        FakeReleases.Publish(_http, published);

        var result = await _source.CheckAsync(Installed, Ct);

        result.Status.ShouldBe(UpdateCheckStatus.UpToDate);
        result.Release.ShouldNotBeNull();
    }

    [Fact]
    public async Task No_release_yet_is_up_to_date()
    {
        var result = await _source.CheckAsync(Installed, Ct);

        result.ShouldBe(UpdateCheckResult.UpToDate());
    }

    [Fact]
    public async Task Reports_errors_instead_of_throwing()
    {
        _http.Respond(FakeReleases.Api, HttpStatusCode.Forbidden, "rate limit");
        (await _source.CheckAsync(Installed, Ct)).ShouldBe(UpdateCheckResult.Failed("GitHub antwortet mit Fehler 403."));

        _http.Respond(FakeReleases.Api, HttpStatusCode.OK, "kein json");
        (await _source.CheckAsync(Installed, Ct)).Error.ShouldBe("Die Antwort von GitHub ist unlesbar.");

        _http.Respond(FakeReleases.Api, HttpStatusCode.OK, FakeReleases.Json("0.2.0", withSha: false));
        (await _source.CheckAsync(Installed, Ct)).Error.ShouldBe("Das neueste Release enthält keine Monitor-Maintainer.exe mit Prüfsumme.");

        _http.Respond(FakeReleases.Api, () => throw new TaskCanceledException("Zeit"));
        (await _source.CheckAsync(Installed, Ct)).Error.ShouldBe("GitHub antwortet nicht (Zeitüberschreitung).");

        _http.Offline = true;
        var offline = await _source.CheckAsync(Installed, Ct);
        offline.Status.ShouldBe(UpdateCheckStatus.Failed);
        offline.Error.ShouldBe("GitHub ist gerade nicht erreichbar (z. B. offline).");
    }

    [Fact]
    public async Task Cancelling_is_passed_on()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => _source.CheckAsync(Installed, cancel.Token));
    }

    [Fact]
    public async Task Requires_a_version()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => _source.CheckAsync(null!, Ct));
        Should.Throw<ArgumentNullException>(() => GitHubReleaseSource.UserAgent(null!));
    }

    [Fact]
    public void Ignores_drafts_and_incomplete_releases()
    {
        GitHubReleaseSource.Parse(FakeReleases.Json("0.2.0", draft: true)).ShouldBeNull();
        GitHubReleaseSource.Parse(FakeReleases.Json("0.2.0", withExe: false)).ShouldBeNull();
        GitHubReleaseSource.Parse("[]").ShouldBeNull();
        GitHubReleaseSource.Parse("""{"tag_name":"latest"}""").ShouldBeNull();
        GitHubReleaseSource.Parse("""{"tag_name":"v1.0.0","assets":{}}""").ShouldBeNull();
        GitHubReleaseSource.Parse("""
            {"tag_name":"v1.0.0","assets":[
              {"name":"Monitor-Maintainer.exe","browser_download_url":"http://unsicher/x.exe"},
              {"name":"Monitor-Maintainer.exe.sha256","browser_download_url":"https://github.com/x.sha256"}]}
            """).ShouldBeNull();
        Should.Throw<JsonException>(() => GitHubReleaseSource.Parse("{"));
    }

    [Fact]
    public void Falls_back_to_tag_and_exe_link()
    {
        var release = GitHubReleaseSource.Parse("""
            {"tag_name":"v1.0.0","name":" ","body":null,"html_url":"kaputt","assets":[
              {"name":"README.md","browser_download_url":"https://github.com/readme"},
              {"name":"monitor-maintainer.EXE","browser_download_url":"https://github.com/x.exe"},
              {"name":"Monitor-Maintainer.exe.sha256","browser_download_url":"https://github.com/x.sha256"}]}
            """).ShouldNotBeNull();

        release.Title.ShouldBe("v1.0.0");
        release.Notes.ShouldBeEmpty();
        release.PageUrl.ShouldBe(release.ExeUrl);
    }

    [Fact]
    public void Release_notes_become_plain_text()
    {
        var markdown = "<!-- Release notes generated using configuration -->\r\n## What's Changed\r\n* **Neu:** Updates\r\n- Fehler behoben\r\n\r\n\r\n\r\n**Full Changelog**: v0.1.0...v0.2.0\r\n";

        GitHubReleaseSource.PlainNotes(markdown).ShouldBe(string.Join(Environment.NewLine,
            "What's Changed", "• Neu: Updates", "• Fehler behoben", string.Empty, "Full Changelog: v0.1.0...v0.2.0"));
        GitHubReleaseSource.PlainNotes(null).ShouldBeEmpty();
    }
}
