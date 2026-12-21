using System.Diagnostics;
using System.IO.Abstractions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using MonitorMaintainer.App.Services;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Native.Audio;
using MonitorMaintainer.Native.Displays;
using MonitorMaintainer.Native.Infrastructure;
using MonitorMaintainer.Native.Nvidia;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private TrayController? _tray;
    private HotkeyHost? _hotkey;
    private AppServices? _services;
    private AppController? _controller;
    private MainWindow? _mainWindow;
    private UpdateService? _updates;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = CommandLineOptions.Parse(e.Args);
        var (config, modes, extras, nvidia, audio) = CreateApis(options);

        if (options.Mode != AppMode.Tray || !options.IsValid)
        {
            ParentConsole.TryAttach();
            var fileSystem = new FileSystem();

            // The real self-test saves a pending revert (undone at the next start after a crash); the simulated one never touches real files.
            var safety = options.Simulate ? null : new SafetyStore(AppPaths.ForCurrentUser(), fileSystem);
            var selfTest = new SelfTest(config, modes, extras, nvidia, audio, safety);
            var exitCode = new CliCommands(config, modes, fileSystem, audio, selfTest).Run(options, Console.Out, Console.Error);
            Shutdown(exitCode);
            return;
        }

        var paths = AppPaths.ForCurrentUser();
        if (options.UpdatedFromProcessId is { } oldProcess)
        {
            WaitForExit(oldProcess); // The old version still holds the single-instance lock for a moment.
        }

        _instance = SingleInstance.TryStart(paths, () => Dispatcher.BeginInvoke(ShowMainWindow));
        if (_instance is null)
        {
            Shutdown(0); // The running app opens its window instead.
            return;
        }

        AppLog.Initialize(paths.LogsDirectory);
        AppLog.Info($"Start {typeof(App).Assembly.GetName().Version} {(options.Simulate ? "(Simulation)" : string.Empty)}");
        RegisterCrashHandlers();

        _services = new AppServices(paths, config, modes, extras, nvidia, audio, options.Simulate);
        _services.Library.Load();
        _tray = new TrayController();
        _hotkey = new HotkeyHost();
        _controller = new AppController(_services, _tray, _hotkey.Register);
        _hotkey.Pressed += (_, _) => _ = _controller.EmergencyAsync();
        _tray.Attach(_services, _controller, ShowMainWindow, SaveCurrent, ExitApp);

        // The simulation (tests, CI) never looks for updates.
        if (!options.Simulate)
        {
            _updates = new UpdateService(_services, _controller, _tray, Dispatcher, () => _mainWindow?.IsVisible == true, ExitApp);
            _tray.AttachUpdates(_updates);
            if (options.UpdatedFromProcessId is not null)
            {
                _tray.Info("Monitor Maintainer aktualisiert", $"Jetzt auf Version {_updates.Current}. Profile und Einstellungen sind unverändert.");
            }
        }

        if (_hotkey.Register(_controller.Settings.EmergencyHotkey) is { } hotkeyError)
        {
            _tray.Error("Notfall-Hotkey nicht verfügbar", hotkeyError);
        }

        if (_services.Library.LoadWarning is { } warning)
        {
            _tray.Error("Profile", warning);
        }

        _ = StartAsync(options.StartHidden);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkey?.Dispose();
        _updates?.Dispose();
        _tray?.Dispose();
        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }

    private static (IDisplayConfigApi Config, IDisplayModeApi Modes, IDisplayExtrasApi Extras, INvidiaColorApi Nvidia, IAudioEndpointApi Audio) CreateApis(CommandLineOptions options)
    {
        if (options.Simulate)
        {
            var hardware = HardwareFixtures.CreateHardware(options.SimulationFixture ?? HardwareFixtures.Rtx2080AocLgTv);
            return (hardware, hardware, hardware, new SimulatedNvidia(hardware), SimulatedAudio.ForFixture(hardware));
        }

        var ccd = new CcdDisplayConfigApi();
        return (ccd, new GdiDisplayModeApi(), ccd, new NvidiaColorApi(), new CoreAudioEndpointApi());
    }

    private async Task StartAsync(bool hidden)
    {
        await _controller!.RecoverAsync();
        if (!hidden)
        {
            ShowMainWindow();
        }

        _updates?.Start();
    }

    private static void WaitForExit(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            process.WaitForExit(TimeSpan.FromSeconds(10));
        }
        catch (ArgumentException)
        {
            // Already gone.
        }
    }

    private void ShowMainWindow()
    {
        if (_services is null || _controller is null)
        {
            return;
        }

        _mainWindow ??= new MainWindow
        {
            DataContext = new MainWindowViewModel(_services.Paths, _services.Library, _controller, new AppDialogs(_services, _controller), _updates?.ViewModel),
        };
        MainWindow = _mainWindow;
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    private void SaveCurrent()
    {
        ShowMainWindow();
        ((MainWindowViewModel)_mainWindow!.DataContext).SaveCurrentCommand.Execute(null);
    }

    private void ExitApp()
    {
        AppLog.Info("Beenden");
        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            _mainWindow.Close();
        }

        Shutdown(0);
    }

    private void RegisterCrashHandlers()
    {
        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            AppLog.Error("Unbehandelter Fehler", args.ExceptionObject as Exception);
            _controller?.RevertAfterCrash();
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error("Unbeobachteter Fehler", args.Exception);
            args.SetObserved();
        };
    }

    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("Unerwarteter Fehler", e.Exception);
        _controller?.RevertAfterCrash();
        e.Handled = true;
        _tray?.Error("Unerwarteter Fehler", $"{e.Exception.Message}\nEin unbestätigter Wechsel wurde zurückgesetzt. Details im Log.");
    }
}
