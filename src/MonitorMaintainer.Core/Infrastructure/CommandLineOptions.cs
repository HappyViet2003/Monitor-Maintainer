using System.Globalization;

namespace MonitorMaintainer.Core.Infrastructure;

public enum AppMode
{
    Tray,
    Diagnostics,
    Export,
    SelfTest,
}

/// <summary>Parsed command line of <c>Monitor-Maintainer.exe</c>.</summary>
public sealed record CommandLineOptions(
    AppMode Mode,
    string? OutputFile,
    bool Simulate,
    string? SimulationFixture,
    bool RawExport,
    bool StartHidden,
    IReadOnlyList<string> Errors)
{
    public const string Usage = """
        Monitor-Maintainer.exe [Optionen]

          (ohne Optionen)        startet die App im Infobereich der Taskleiste und zeigt die Profile
          --autostart            startet unsichtbar im Infobereich (für den Windows-Autostart)
          --diag [--out DATEI]   gibt erkannte Bildschirme und Fähigkeiten aus
          --export DATEI         speichert die rohen Hardware-Daten als JSON (bereinigt)
          --selftest             prüft Skalierung, HDR, NVIDIA-Farbe und Sound am echten PC (mit sofortigem Zurücksetzen)
          --raw                  mit --export: ohne Bereinigung von IDs
          --simulate [NAME]      nutzt simulierte Hardware statt der echten
        """;

    /// <summary>Set after an in-app update: the process id of the old app, which this start waits for (hidden option <c>--updated-from</c>).</summary>
    public int? UpdatedFromProcessId { get; init; }

    public bool IsValid => Errors.Count == 0;

    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var mode = AppMode.Tray;
        string? output = null;
        var simulate = false;
        string? fixture = null;
        var raw = false;
        var hidden = false;
        int? updatedFrom = null;
        var errors = new List<string>();

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg.ToUpperInvariant())
            {
                case "--DIAG":
                    mode = SetMode(mode, AppMode.Diagnostics, errors);
                    break;
                case "--EXPORT":
                    mode = SetMode(mode, AppMode.Export, errors);
                    output = TakeValue(args, ref i, arg, errors) ?? output;
                    break;
                case "--SELFTEST":
                    mode = SetMode(mode, AppMode.SelfTest, errors);
                    break;
                case "--OUT":
                    output = TakeValue(args, ref i, arg, errors) ?? output;
                    break;
                case "--AUTOSTART":
                    hidden = true;
                    break;
                case "--UPDATED-FROM":
                    if (i + 1 < args.Count && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var processId))
                    {
                        updatedFrom = processId;
                        i++;
                    }
                    else
                    {
                        errors.Add("--updated-from erwartet eine Prozess-ID.");
                    }

                    break;
                case "--RAW":
                    raw = true;
                    break;
                case "--SIMULATE":
                    simulate = true;
                    if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        fixture = args[++i];
                    }

                    break;
                default:
                    errors.Add($"Unbekannte Option: {arg}");
                    break;
            }
        }

        if (raw && mode != AppMode.Export)
        {
            errors.Add("--raw ist nur zusammen mit --export erlaubt.");
        }

        if (mode is AppMode.Tray or AppMode.SelfTest && output is not null)
        {
            errors.Add("--out ist nur zusammen mit --diag erlaubt.");
        }

        return new CommandLineOptions(mode, output, simulate, fixture, raw, hidden, errors) { UpdatedFromProcessId = updatedFrom };
    }

    private static AppMode SetMode(AppMode current, AppMode requested, List<string> errors)
    {
        if (current != AppMode.Tray && current != requested)
        {
            errors.Add("Nur einer der Befehle --diag, --export und --selftest ist erlaubt.");
        }

        return requested;
    }

    private static string? TakeValue(IReadOnlyList<string> args, ref int index, string option, List<string> errors)
    {
        if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            errors.Add($"{option} erwartet einen Dateinamen.");
            return null;
        }

        return args[++index];
    }
}
