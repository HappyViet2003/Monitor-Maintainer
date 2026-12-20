using CommunityToolkit.Mvvm.ComponentModel;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        DataDirectory = paths.Root;
    }

    public string Title => "Monitor Maintainer";

    public string DataDirectory { get; }

    [ObservableProperty]
    private string _status = "In Entwicklung";
}
