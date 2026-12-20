using System.Windows;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow { DataContext = new MainWindowViewModel(AppPaths.ForCurrentUser()) };
        window.Show();
    }
}
