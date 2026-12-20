using System.Windows;
using System.Windows.Input;
using MonitorMaintainer.Core.Profiles;
using Wpf.Ui.Controls;

namespace MonitorMaintainer.App.Views;

/// <summary>Profile tiles shown above the tray icon on left click.</summary>
public partial class QuickSwitchWindow : Window
{
    private readonly Action<Profile> _apply;
    private readonly Action _save;
    private readonly Action _manage;
    private bool _closing;

    public QuickSwitchWindow(IReadOnlyList<Profile> profiles, Profile? active, Action<Profile> apply, Action save, Action manage)
    {
        InitializeComponent();
        _apply = apply;
        _save = save;
        _manage = manage;
        Tiles.ItemsSource = profiles.Select(p => new Tile(p, ReferenceEquals(p, active))).ToList();
        Empty.Visibility = profiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) => PlaceAboveTray();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
    }

    private void CloseOnce()
    {
        if (!_closing)
        {
            Close();
        }
    }

    private void PlaceAboveTray()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 4;
        Top = area.Bottom - ActualHeight - 4;
        Activate();
    }

    private void OnTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Tile tile })
        {
            CloseOnce();
            _apply(tile.Profile);
        }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        _save();
    }

    private void OnManage(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        _manage();
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (IsLoaded)
        {
            CloseOnce();
        }
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseOnce();
        }
    }

    private sealed record Tile(Profile Profile, bool IsActive)
    {
        public string Name => IsActive ? $"{Profile.Name} (aktiv)" : Profile.Name;

        public string Summary => ProfileDescription.Short(Profile);

        public SymbolRegular Symbol => IsActive ? SymbolRegular.CheckmarkCircle24 : SymbolRegular.Desktop24;
    }
}
