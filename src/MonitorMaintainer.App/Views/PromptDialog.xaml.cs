using System.Windows;
using System.Windows.Controls;

namespace MonitorMaintainer.App.Views;

/// <summary>Small modal dialog: message, text input or a choice from a list.</summary>
public partial class PromptDialog
{
    private PromptDialog(string title, string message)
    {
        InitializeComponent();
        Title = title;
        Bar.Title = title;
        Message.Text = message;
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w != this);
        if (owner is not null)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
    }

    public static string? AskText(string title, string message, string initialValue)
    {
        var dialog = new PromptDialog(title, message);
        dialog.Input.Visibility = Visibility.Visible;
        dialog.Input.Text = initialValue;
        dialog.Loaded += (_, _) =>
        {
            dialog.Input.Focus();
            dialog.Input.SelectAll();
        };
        return dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.Input.Text) ? dialog.Input.Text.Trim() : null;
    }

    public static int? Choose(string title, string message, IReadOnlyList<string> items)
    {
        var dialog = new PromptDialog(title, message);
        dialog.Choices.Visibility = Visibility.Visible;
        dialog.Choices.ItemsSource = items;
        dialog.Choices.SelectedIndex = 0;
        dialog.Choices.MouseDoubleClick += (_, _) => dialog.OnOk(dialog, new RoutedEventArgs());
        return dialog.ShowDialog() == true && dialog.Choices.SelectedIndex >= 0 ? dialog.Choices.SelectedIndex : null;
    }

    public static bool Confirm(string title, string message, string okText)
    {
        var dialog = new PromptDialog(title, message);
        dialog.OkButton.Content = okText;
        return dialog.ShowDialog() == true;
    }

    public static void Inform(string title, string message)
    {
        var dialog = new PromptDialog(title, message);
        dialog.CancelButton.Visibility = Visibility.Collapsed;
        dialog.ShowDialog();
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
