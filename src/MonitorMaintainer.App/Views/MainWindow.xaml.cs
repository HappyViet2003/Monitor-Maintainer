using System.ComponentModel;
using MonitorMaintainer.App.ViewModels;

namespace MonitorMaintainer.App.Views;

public partial class MainWindow
{
    public MainWindow()
    {
        InitializeComponent();
        Activated += (_, _) => (DataContext as MainWindowViewModel)?.Refresh();
    }

    /// <summary>When false, closing only hides the window (the app keeps running in the tray).</summary>
    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }
}
