using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;

namespace MonitorMaintainer.E2ETests;

/// <summary>Starts the real app executable in an isolated data folder and attaches UI Automation.</summary>
internal sealed class AppSession : IDisposable
{
#if DEBUG
    private const string Configuration = "Debug";
#else
    private const string Configuration = "Release";
#endif

    private readonly string _dataDir;

    private AppSession(Application app, UIA3Automation automation, string dataDir)
    {
        App = app;
        Automation = automation;
        _dataDir = dataDir;
    }

    public Application App { get; }

    public UIA3Automation Automation { get; }

    public static AppSession Start(params string[] arguments)
    {
        var exe = Path.Combine(FindSolutionRoot(), "src", "MonitorMaintainer.App", "bin", Configuration, "net10.0-windows", "Monitor-Maintainer.exe");
        if (!File.Exists(exe))
        {
            throw new FileNotFoundException("App wurde nicht gebaut.", exe);
        }

        var dataDir = Directory.CreateTempSubdirectory("mm-e2e-").FullName;
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
        foreach (var argument in arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        psi.Environment["MM_DATA_DIR"] = dataDir;
        var app = Application.Launch(psi);
        return new AppSession(app, new UIA3Automation(), dataDir);
    }

    public Window MainWindow() =>
        App.GetMainWindow(Automation, TimeSpan.FromSeconds(20))
        ?? throw new InvalidOperationException("Hauptfenster nicht gefunden.");

    public void Dispose()
    {
        try
        {
            App.Close();
            if (!App.HasExited)
            {
                App.Kill();
            }
        }
        finally
        {
            App.Dispose();
            Automation.Dispose();
            try
            {
                Directory.Delete(_dataDir, recursive: true);
            }
            catch (IOException)
            {
                // Temp cleanup is best effort.
            }
        }
    }

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Monitor-Maintainer.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Solution-Ordner nicht gefunden.");
    }
}
