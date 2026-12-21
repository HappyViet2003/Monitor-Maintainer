using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Tests.Infrastructure;

public class CommandLineOptionsTests
{
    [Fact]
    public void No_arguments_start_the_tray()
    {
        var options = CommandLineOptions.Parse([]);

        options.Mode.ShouldBe(AppMode.Tray);
        options.IsValid.ShouldBeTrue();
        options.Simulate.ShouldBeFalse();
    }

    [Fact]
    public void Autostart_starts_hidden_in_the_tray()
    {
        var options = CommandLineOptions.Parse(["--Autostart"]);

        options.Mode.ShouldBe(AppMode.Tray);
        options.StartHidden.ShouldBeTrue();
        options.IsValid.ShouldBeTrue();
        CommandLineOptions.Parse([]).StartHidden.ShouldBeFalse();
        CommandLineOptions.Usage.ShouldContain("--autostart");
    }

    [Fact]
    public void Selftest_is_its_own_command()
    {
        var options = CommandLineOptions.Parse(["--SelfTest"]);

        options.Mode.ShouldBe(AppMode.SelfTest);
        options.IsValid.ShouldBeTrue();
        CommandLineOptions.Parse(["--selftest", "--simulate"]).Simulate.ShouldBeTrue();
        CommandLineOptions.Parse(["--selftest", "--out", "x.txt"]).Errors.ShouldBe(["--out ist nur zusammen mit --diag erlaubt."]);
        CommandLineOptions.Parse(["--selftest", "--diag"]).Errors.ShouldBe(["Nur einer der Befehle --diag, --export und --selftest ist erlaubt."]);
        CommandLineOptions.Usage.ShouldContain("--selftest");
    }

    [Fact]
    public void Diag_with_output_file()
    {
        var options = CommandLineOptions.Parse(["--diag", "--out", "bericht.txt"]);

        options.Mode.ShouldBe(AppMode.Diagnostics);
        options.OutputFile.ShouldBe("bericht.txt");
        options.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Export_with_raw_is_case_insensitive()
    {
        var options = CommandLineOptions.Parse(["--EXPORT", "hw.json", "--Raw"]);

        options.Mode.ShouldBe(AppMode.Export);
        options.OutputFile.ShouldBe("hw.json");
        options.RawExport.ShouldBeTrue();
        options.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Simulate_with_and_without_fixture_name()
    {
        CommandLineOptions.Parse(["--simulate"]).SimulationFixture.ShouldBeNull();
        var named = CommandLineOptions.Parse(["--simulate", "rtx", "--diag"]);
        named.Simulate.ShouldBeTrue();
        named.SimulationFixture.ShouldBe("rtx");
        named.Mode.ShouldBe(AppMode.Diagnostics);
    }

    [Theory]
    [InlineData(new[] { "--export" }, "--export erwartet einen Dateinamen.")]
    [InlineData(new[] { "--export", "--diag" }, "--export erwartet einen Dateinamen.")]
    [InlineData(new[] { "--diag", "--out" }, "--out erwartet einen Dateinamen.")]
    [InlineData(new[] { "--diag", "--export", "x.json" }, "Nur einer der Befehle --diag, --export und --selftest ist erlaubt.")]
    [InlineData(new[] { "--diag", "--raw" }, "--raw ist nur zusammen mit --export erlaubt.")]
    [InlineData(new[] { "--out", "x.txt" }, "--out ist nur zusammen mit --diag erlaubt.")]
    [InlineData(new[] { "--quatsch" }, "Unbekannte Option: --quatsch")]
    public void Invalid_combinations_are_reported(string[] args, string error)
    {
        var options = CommandLineOptions.Parse(args);

        options.IsValid.ShouldBeFalse();
        options.Errors.ShouldContain(error);
    }

    [Fact]
    public void After_an_update_the_new_app_waits_for_the_old_process()
    {
        var options = CommandLineOptions.Parse(["--updated-from", "4711", "--autostart"]);

        options.IsValid.ShouldBeTrue();
        options.Mode.ShouldBe(AppMode.Tray);
        options.UpdatedFromProcessId.ShouldBe(4711);
        options.StartHidden.ShouldBeTrue();
        CommandLineOptions.Parse([]).UpdatedFromProcessId.ShouldBeNull();
        CommandLineOptions.Usage.ShouldNotContain("--updated-from"); // Internal only.
    }

    [Theory]
    [InlineData("--updated-from")]
    [InlineData("--updated-from abc")]
    [InlineData("--updated-from -5")]
    public void Updated_from_needs_a_process_id(string commandLine) =>
        CommandLineOptions.Parse(commandLine.Split(' ')).Errors.ShouldContain("--updated-from erwartet eine Prozess-ID.");

    [Fact]
    public void Repeating_the_same_mode_is_allowed() =>
        CommandLineOptions.Parse(["--diag", "--diag"]).IsValid.ShouldBeTrue();

    [Fact]
    public void Requires_arguments() =>
        Should.Throw<ArgumentNullException>(() => CommandLineOptions.Parse(null!));

    [Fact]
    public void Usage_mentions_all_options()
    {
        foreach (var option in new[] { "--diag", "--out", "--export", "--raw", "--simulate" })
        {
            CommandLineOptions.Usage.ShouldContain(option);
        }
    }
}
