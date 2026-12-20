using System.IO.Abstractions;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Diagnostics;

/// <summary>Console commands (<c>--diag</c>, <c>--export</c>, <c>--selftest</c>). Return the process exit code.</summary>
public sealed class CliCommands
{
    public const int Success = 0;
    public const int InvalidArguments = 2;
    public const int Failure = 1;

    private readonly IDisplayConfigApi _config;
    private readonly IDisplayModeApi _modes;
    private readonly IFileSystem _fileSystem;
    private readonly IAudioEndpointApi? _audio;
    private readonly SelfTest? _selfTest;

    public CliCommands(IDisplayConfigApi config, IDisplayModeApi modes, IFileSystem fileSystem, IAudioEndpointApi? audio = null, SelfTest? selfTest = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modes);
        ArgumentNullException.ThrowIfNull(fileSystem);
        _config = config;
        _modes = modes;
        _fileSystem = fileSystem;
        _audio = audio;
        _selfTest = selfTest;
    }

    public int Run(CommandLineOptions options, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (!options.IsValid)
        {
            foreach (var message in options.Errors)
            {
                error.WriteLine(message);
            }

            error.WriteLine();
            error.WriteLine(CommandLineOptions.Usage);
            return InvalidArguments;
        }

        try
        {
            return options.Mode switch
            {
                AppMode.Diagnostics => RunDiagnostics(options, output),
                AppMode.Export => RunExport(options, output),
                AppMode.SelfTest => RunSelfTest(output, error),
                _ => throw new ArgumentException("Kein Konsolenbefehl angegeben.", nameof(options)),
            };
        }
        catch (Exception ex) when (ex is DisplayApiException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Fehler: {ex.Message}");
            return Failure;
        }
    }

    private int RunDiagnostics(CommandLineOptions options, TextWriter output)
    {
        var inventory = new DisplayEnumerator(_config, _modes).Enumerate();
        var capabilities = new CapabilityChecker(_config, _modes).Check();
        var report = DiagnosticsReport.Format(inventory, capabilities) + AudioSection();

        if (options.OutputFile is null)
        {
            output.Write(report);
        }
        else
        {
            _fileSystem.File.WriteAllText(options.OutputFile, report);
            output.WriteLine($"Diagnose gespeichert: {options.OutputFile}");
        }

        return Success;
    }

    private int RunSelfTest(TextWriter output, TextWriter error)
    {
        if (_selfTest is null)
        {
            error.WriteLine("Der Selbsttest ist hier nicht verfügbar.");
            return Failure;
        }

        output.WriteLine(SelfTest.Warning);
        output.WriteLine();

        // Run off the caller's thread: the WPF start-up thread has a synchronization context.
        var report = Task.Run(() => _selfTest.RunAsync()).GetAwaiter().GetResult();
        output.Write(report.Format());
        return report.Passed ? Success : Failure;
    }

    private int RunExport(CommandLineOptions options, TextWriter output)
    {
        var fixture = HardwareFixtureRecorder.Record(_config, _modes, "Aufgenommen mit Monitor-Maintainer --export");
        if (!options.RawExport)
        {
            fixture = HardwareFixtureRecorder.Sanitize(fixture);
        }

        _fileSystem.File.WriteAllText(options.OutputFile!, fixture.ToJson());
        output.WriteLine($"Hardware-Aufnahme gespeichert: {options.OutputFile}{(options.RawExport ? " (unbereinigt)" : string.Empty)}");
        return Success;
    }

    private string AudioSection()
    {
        if (_audio is null)
        {
            return string.Empty;
        }

        var text = new System.Text.StringBuilder();
        text.AppendLine().AppendLine("Sound-Ausgänge:");
        try
        {
            var current = _audio.GetDefaultOutput();
            foreach (var output in _audio.ListOutputs())
            {
                text.AppendLine($"  {(output.Id == current?.Id ? "*" : " ")} {output.Name}");
                text.AppendLine($"      {output.Id}");
            }
        }
        catch (AudioApiException ex)
        {
            text.AppendLine($"  nicht lesbar: {ex.Message}");
        }

        return text.ToString();
    }
}
