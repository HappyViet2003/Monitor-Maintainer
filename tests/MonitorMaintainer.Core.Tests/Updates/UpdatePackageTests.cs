using System.IO.Abstractions.TestingHelpers;
using System.Net;
using MonitorMaintainer.Core.Updates;
using MonitorMaintainer.Tests.Shared;

namespace MonitorMaintainer.Core.Tests.Updates;

public sealed class UpdatePackageTests : IDisposable
{
    private const string InstallDir = @"C:\Users\x\AppData\Local\Programs\Monitor-Maintainer";
    private const string Exe = InstallDir + @"\Monitor-Maintainer.exe";
    private const string UpdatesDir = @"C:\Users\x\AppData\Roaming\Monitor-Maintainer\updates";
    private static readonly ReleaseVersion Installed = new(0, 1, 1);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeHttp _http = new();
    private readonly HttpClient _client;
    private readonly MockFileSystem _files = new();
    private readonly UpdatePackage _package;

    public UpdatePackageTests()
    {
        _client = new HttpClient(_http);
        _files.AddFile(Exe, new MockFileData("alte Version"));
        _package = new UpdatePackage(_client, _files, UpdatesDir, Exe, Installed);
    }

    public void Dispose() => _client.Dispose();

    [Fact]
    public void Installs_only_over_a_published_exe()
    {
        _package.CanInstall.ShouldBeTrue();
        Package(null).CanInstall.ShouldBeFalse();
        Package(InstallDir + @"\Monitor-Maintainer.dll").CanInstall.ShouldBeFalse();
        Package(@"C:\fehlt\Monitor-Maintainer.exe").CanInstall.ShouldBeFalse();

        _files.AddFile(@"C:\src\bin\Monitor-Maintainer.exe", new MockFileData("apphost"));
        _files.AddFile(@"C:\src\bin\Monitor-Maintainer.dll", new MockFileData("il"));
        Package(@"C:\src\bin\Monitor-Maintainer.exe").CanInstall.ShouldBeFalse();
    }

    [Fact]
    public async Task Downloads_and_verifies_the_exe()
    {
        var exe = FakeReleases.Publish(_http, "0.2.0");
        var progress = new List<int>();

        var file = await _package.DownloadAsync(Release("0.2.0"), new InlineProgress(progress.Add), Ct);

        file.ShouldBe(UpdatesDir + @"\Monitor-Maintainer-0.2.0.exe");
        _files.File.ReadAllBytes(file).ShouldBe(exe);
        _files.File.Exists(file + ".part").ShouldBeFalse();
        progress[0].ShouldBe(0);
        progress[^1].ShouldBe(100);
        progress.ShouldBe(progress.Order().ToList());
        progress.Count.ShouldBeGreaterThan(2);
        _http.Requests.ShouldAllBe(r => r.Headers.UserAgent.ToString() == "Monitor-Maintainer/0.1.1");
    }

    [Fact]
    public async Task Works_without_a_known_length_and_without_progress()
    {
        var exe = FakeReleases.Publish(_http, "0.2.0");
        _http.Respond(FakeReleases.ExeUrl("0.2.0"), () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new UnseekableStream(exe)) });

        var file = await _package.DownloadAsync(Release("0.2.0"), progress: null, Ct);

        _files.File.ReadAllBytes(file).ShouldBe(exe);
    }

    [Fact]
    public async Task A_wrong_checksum_discards_the_download()
    {
        FakeReleases.Publish(_http, "0.2.0");
        _http.Respond(FakeReleases.ShaUrl("0.2.0"), HttpStatusCode.OK, new string('a', 64) + "  Monitor-Maintainer.exe");

        var error = await Should.ThrowAsync<InvalidDataException>(() => _package.DownloadAsync(Release("0.2.0"), null, Ct));

        error.Message.ShouldBe("Die Prüfsumme der heruntergeladenen Datei stimmt nicht. Das Update wurde verworfen.");
        _files.Directory.GetFiles(UpdatesDir).ShouldBeEmpty();
        _files.File.ReadAllText(Exe).ShouldBe("alte Version");
    }

    [Fact]
    public async Task Missing_files_fail_the_download()
    {
        FakeReleases.Publish(_http, "0.2.0");
        _http.Respond(FakeReleases.ShaUrl("0.2.0"), HttpStatusCode.OK, "kaputt");
        await Should.ThrowAsync<InvalidDataException>(() => _package.DownloadAsync(Release("0.2.0"), null, Ct));

        _http.Respond(FakeReleases.ShaUrl("0.2.0"), HttpStatusCode.NotFound, string.Empty);
        await Should.ThrowAsync<HttpRequestException>(() => _package.DownloadAsync(Release("0.2.0"), null, Ct));

        FakeReleases.Publish(_http, "0.2.0");
        _http.Respond(FakeReleases.ExeUrl("0.2.0"), HttpStatusCode.NotFound, string.Empty);
        await Should.ThrowAsync<HttpRequestException>(() => _package.DownloadAsync(Release("0.2.0"), null, Ct));

        await Should.ThrowAsync<ArgumentNullException>(() => _package.DownloadAsync(null!, null, Ct));
    }

    [Fact]
    public void Swaps_the_running_exe_and_keeps_the_old_one()
    {
        _files.AddFile(UpdatesDir + @"\neu.exe", new MockFileData("neue Version"));
        _files.AddFile(Exe + ".old", new MockFileData("ganz alte Version"));

        _package.Install(UpdatesDir + @"\neu.exe");

        _files.File.ReadAllText(Exe).ShouldBe("neue Version");
        _files.File.ReadAllText(UpdatePackage.OldFile(Exe)).ShouldBe("alte Version");
        _files.File.Exists(UpdatesDir + @"\neu.exe").ShouldBeFalse();
    }

    [Fact]
    public void A_failed_swap_puts_the_running_exe_back()
    {
        var error = Should.Throw<IOException>(() => _package.Install(UpdatesDir + @"\fehlt.exe"));

        error.Message.ShouldStartWith("Die neue Version konnte nicht an ihren Platz gelegt werden");
        _files.File.ReadAllText(Exe).ShouldBe("alte Version");
        _files.File.Exists(Exe + ".old").ShouldBeFalse();
    }

    [Fact]
    public void Refuses_to_install_into_a_build_folder()
    {
        Should.Throw<InvalidOperationException>(() => Package(null).Install(@"C:\neu.exe"))
            .Message.ShouldContain("Bitte die neue Version herunterladen");
    }

    [Fact]
    public void Cleans_up_the_old_exe_and_downloads_at_start()
    {
        _package.CleanUp().ShouldBeFalse();

        _files.AddFile(Exe + ".old", new MockFileData("alt"));
        _files.AddFile(UpdatesDir + @"\Monitor-Maintainer-0.2.0.exe.part", new MockFileData("halb"));

        _package.CleanUp().ShouldBeTrue();

        _files.File.Exists(Exe + ".old").ShouldBeFalse();
        _files.Directory.Exists(UpdatesDir).ShouldBeFalse();
        _files.File.Exists(Exe).ShouldBeTrue();
        Package(null).CleanUp().ShouldBeFalse();
    }

    [Fact]
    public void Cleanup_tolerates_a_locked_old_exe()
    {
        _files.AddFile(Exe + ".old", new MockFileData("alt") { AllowedFileShare = FileShare.None });

        Should.NotThrow(() => _package.CleanUp());
        _files.File.Exists(Exe).ShouldBeTrue();
    }

    [Theory]
    [InlineData("ABCDEF0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789  Monitor-Maintainer.exe")]
    [InlineData("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789\n")]
    public void Reads_sha256sum_lines(string line) =>
        UpdatePackage.ParseChecksum(line).Length.ShouldBe(64);

    [Theory]
    [InlineData("")]
    [InlineData("abc  Monitor-Maintainer.exe")]
    [InlineData("zzzzzz0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    public void Rejects_unreadable_checksums(string line) =>
        Should.Throw<InvalidDataException>(() => UpdatePackage.ParseChecksum(line));

    private UpdatePackage Package(string? exe) => new(_client, _files, UpdatesDir, exe, Installed);

    private static ReleaseInfo Release(string version) => new(
        ReleaseVersion.TryParse(version)!,
        "v" + version,
        "Monitor-Maintainer v" + version,
        string.Empty,
        new Uri(FakeReleases.ExeUrl(version)),
        new Uri(FakeReleases.ShaUrl(version)),
        new Uri(FakeReleases.PageUrl(version)));

    private sealed class InlineProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }

    private sealed class UnseekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
