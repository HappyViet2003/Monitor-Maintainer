using System.IO;

namespace MonitorMaintainer.App.Services;

/// <summary>Small append-only log in %APPDATA%\Monitor-Maintainer\logs\app.log (rotated at 1 MB).</summary>
internal static class AppLog
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();
    private static string? _file;

    public static void Initialize(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            _file = Path.Combine(directory, "app.log");
            if (File.Exists(_file) && new FileInfo(_file).Length > MaxBytes)
            {
                File.Move(_file, _file + ".1", overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _file = null;
        }
    }

    public static void Info(string message) => Write("INFO  ", message);

    public static void Error(string message, Exception? exception = null) =>
        Write("FEHLER", exception is null ? message : $"{message}: {exception}");

    private static void Write(string level, string message)
    {
        if (_file is null)
        {
            return;
        }

        lock (Gate)
        {
            try
            {
                File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {message}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never break the app.
            }
        }
    }
}
