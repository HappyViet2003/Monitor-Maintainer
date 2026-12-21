using System.Windows;
using MonitorMaintainer.App.ViewModels;

namespace MonitorMaintainer.App.Views;

/// <summary>"Neues Update verfügbar": notes, progress and the one-click update, like EasyKitchen.</summary>
public partial class UpdateWindow
{
    private readonly UpdateViewModel _viewModel;

    public UpdateWindow(UpdateViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        Closed += (_, _) => viewModel.CloseRequested -= OnCloseRequested;
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();

    private void OnLater(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.IsDownloading)
        {
            Close();
        }
    }
}
