using System.IO.Abstractions.TestingHelpers;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Tests.Support;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Diagnostics;

public class CliCommandsTests
{
    private readonly SimulatedDisplayHardware _hw = HardwareFixtures.CreateHardware();
    private readonly MockFileSystem _fs = new();
    private readonly StringWriter _out = new();
    private readonly StringWriter _err = new();

    private CliCommands Commands => new(_hw, _hw, _fs);

    [Fact]
    public void Requires_dependencies()
    {
        Should.Throw<ArgumentNullException>(() => new CliCommands(null!, _hw, _fs));
        Should.Throw<ArgumentNullException>(() => new CliCommands(_hw, null!, _fs));
        Should.Throw<ArgumentNullException>(() => new CliCommands(_hw, _hw, null!));
        Should.Throw<ArgumentNullException>(() => Commands.Run(null!, _out, _err));
        Should.Throw<ArgumentNullException>(() => Commands.Run(Parse("--diag"), null!, _err));
        Should.Throw<ArgumentNullException>(() => Commands.Run(Parse("--diag"), _out, null!));
    }

    [Fact]
    public void Diag_prints_report()
    {
        Commands.Run(Parse("--diag"), _out, _err).ShouldBe(CliCommands.Success);

        _out.ToString().ShouldContain("Q27G2SG4");
        _err.ToString().ShouldBeEmpty();
    }

    [Fact]
    public void Diag_lists_sound_outputs_with_the_current_default()
    {
        var audio = SimulatedAudio.ForFixture(_hw);

        new CliCommands(_hw, _hw, _fs, audio).Run(Parse("--diag"), _out, _err).ShouldBe(CliCommands.Success);

        var text = _out.ToString();
        text.ShouldContain("Sound-Ausgänge:");
        text.ShouldContain("  * Lautsprecher (Realtek(R) Audio)");
        text.ShouldContain("    Q27G2SG4 (NVIDIA High Definition Audio)");
        text.ShouldNotContain("LG TV SSCR2 (NVIDIA");
    }

    [Fact]
    public void Diag_reports_unreadable_sound_outputs()
    {
        var audio = NSubstitute.Substitute.For<IAudioEndpointApi>();
        NSubstitute.ExceptionExtensions.ExceptionExtensions.Throws(audio.GetDefaultOutput(), new AudioApiException("kein Dienst"));

        new CliCommands(_hw, _hw, _fs, audio).Run(Parse("--diag"), _out, _err);

        _out.ToString().ShouldContain("  nicht lesbar: kein Dienst");
    }

    [Fact]
    public void Selftest_prints_the_warning_and_the_report()
    {
        var selfTest = new SelfTest(_hw, _hw, _hw, new SimulatedNvidia(_hw), SimulatedAudio.ForFixture(_hw));

        new CliCommands(_hw, _hw, _fs, selfTest: selfTest).Run(Parse("--selftest"), _out, _err).ShouldBe(CliCommands.Success);

        _out.ToString().ShouldStartWith(SelfTest.Warning);
        _out.ToString().ShouldContain("Ergebnis: bestanden");
    }

    [Fact]
    public void Failed_selftest_returns_an_error_code()
    {
        _hw.ExtrasErrorCode = 5;
        var selfTest = new SelfTest(_hw, _hw, _hw, new SimulatedNvidia(_hw), SimulatedAudio.ForFixture(_hw));

        new CliCommands(_hw, _hw, _fs, selfTest: selfTest).Run(Parse("--selftest"), _out, _err).ShouldBe(CliCommands.Failure);
        _out.ToString().ShouldContain("Ergebnis: nicht bestanden");
    }

    [Fact]
    public void Selftest_without_apis_is_not_available()
    {
        Commands.Run(Parse("--selftest"), _out, _err).ShouldBe(CliCommands.Failure);
        _err.ToString().ShouldContain("nicht verfügbar");
    }

    [Fact]
    public void Diag_writes_report_to_file()
    {
        Commands.Run(Parse("--diag", "--out", @"C:\diag.txt"), _out, _err).ShouldBe(CliCommands.Success);

        _fs.File.ReadAllText(@"C:\diag.txt").ShouldContain("LG TV SSCR2");
        _out.ToString().ShouldContain(@"Diagnose gespeichert: C:\diag.txt");
    }

    [Fact]
    public void Export_writes_sanitized_fixture()
    {
        var fakeApi = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        fakeApi.Targets[1] = fakeApi.Targets[1]! with { DevicePath = @"\\?\DISPLAY#AOC2702#5&1609dba8&0&UID1#{g}" };

        var rc = new CliCommands(fakeApi, fakeApi, _fs).Run(Parse("--export", @"C:\hw.json"), _out, _err);

        rc.ShouldBe(CliCommands.Success);
        var fixture = HardwareFixture.FromJson(_fs.File.ReadAllText(@"C:\hw.json"));
        fixture.Targets[0].Name!.DevicePath.ShouldNotContain("1609dba8");
        _out.ToString().ShouldNotContain("unbereinigt");
    }

    [Fact]
    public void Raw_export_keeps_ids()
    {
        var fakeApi = new FakeDisplayApi().AddMonitor(1, "M", active: true, sourceId: 0);
        fakeApi.Targets[1] = fakeApi.Targets[1]! with { DevicePath = @"\\?\DISPLAY#AOC2702#5&1609dba8&0&UID1#{g}" };

        new CliCommands(fakeApi, fakeApi, _fs).Run(Parse("--export", @"C:\raw.json", "--raw"), _out, _err).ShouldBe(CliCommands.Success);

        _fs.File.ReadAllText(@"C:\raw.json").ShouldContain("1609dba8");
        _out.ToString().ShouldContain("(unbereinigt)");
    }

    [Fact]
    public void Invalid_arguments_print_errors_and_usage()
    {
        Commands.Run(Parse("--quatsch"), _out, _err).ShouldBe(CliCommands.InvalidArguments);

        _err.ToString().ShouldContain("Unbekannte Option: --quatsch");
        _err.ToString().ShouldContain("Monitor-Maintainer.exe [Optionen]");
    }

    [Fact]
    public void Display_api_failure_is_reported()
    {
        _hw.QueryErrorCode = 87;

        Commands.Run(Parse("--diag"), _out, _err).ShouldBe(CliCommands.Failure);

        _err.ToString().ShouldContain("Fehlercode 87");
    }

    [Fact]
    public void File_errors_are_reported()
    {
        var rc = Commands.Run(Parse("--diag", "--out", @"Z:\fehlt\ordner\x.txt"), _out, _err);

        rc.ShouldBe(CliCommands.Failure);
        _err.ToString().ShouldStartWith("Fehler:");
    }

    [Fact]
    public void Tray_mode_is_not_a_console_command() =>
        Should.Throw<ArgumentException>(() => Commands.Run(Parse(), _out, _err));

    private static CommandLineOptions Parse(params string[] args) => CommandLineOptions.Parse(args);
}
