using System.IO.Abstractions;
using System.Windows;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Diagnostics;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Native.Displays;
using MonitorMaintainer.Native.Infrastructure;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = CommandLineOptions.Parse(e.Args);
        var (config, modes) = CreateDisplayApis(options);

        if (options.Mode != AppMode.Tray || !options.IsValid)
        {
            ParentConsole.TryAttach();
            var exitCode = new CliCommands(config, modes, new FileSystem()).Run(options, Console.Out, Console.Error);
            Shutdown(exitCode);
            return;
        }

        var window = new MainWindow { DataContext = new MainWindowViewModel(AppPaths.ForCurrentUser()) };
        window.Show();
    }

    private static (IDisplayConfigApi Config, IDisplayModeApi Modes) CreateDisplayApis(CommandLineOptions options)
    {
        if (options.Simulate)
        {
            var hardware = HardwareFixtures.CreateHardware(options.SimulationFixture ?? HardwareFixtures.Rtx2080AocLgTv);
            return (hardware, hardware);
        }

        return (new CcdDisplayConfigApi(), new GdiDisplayModeApi());
    }
}
