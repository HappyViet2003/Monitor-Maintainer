using System.Windows;
using System.Windows.Controls.Primitives;
using MonitorMaintainer.App.ViewModels;

namespace MonitorMaintainer.App.Views;

public partial class ProfileEditorWindow
{
    public ProfileEditorWindow(ProfileEditorViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += (_, saved) =>
        {
            DialogResult = saved;
        };
    }

    private void OnTileDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: EditorMonitorViewModel monitor })
        {
            monitor.CanvasLeft = Math.Clamp(monitor.CanvasLeft + e.HorizontalChange, 0, ProfileEditorViewModel.CanvasWidth - monitor.CanvasWidth);
            monitor.CanvasTop = Math.Clamp(monitor.CanvasTop + e.VerticalChange, 0, ProfileEditorViewModel.CanvasHeight - monitor.CanvasHeight);
        }
    }

    private void OnTileDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: EditorMonitorViewModel monitor })
        {
            ((ProfileEditorViewModel)DataContext).CommitDrag(monitor);
        }
    }
}
