using System.Windows;
using MonitorMaintainer.App.ViewModels;
using MonitorMaintainer.App.Views;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Services;

internal sealed class AppDialogs(AppServices services, AppController controller) : IAppDialogs
{
    public string? AskName(string title, string prompt, string initialValue) => PromptDialog.AskText(title, prompt, initialValue);

    public bool Confirm(string title, string message) => PromptDialog.Confirm(title, message, "OK");

    public void ShowError(string title, string message) => PromptDialog.Inform(title, message);

    public bool CopyText(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            AppLog.Error("Zwischenablage nicht verfügbar", ex);
            return false;
        }
    }

    public Profile? EditProfile(Profile start, bool isNew, IReadOnlyCollection<string> otherProfileNames)
    {
        IReadOnlyList<AudioEndpoint> audio;
        try
        {
            audio = services.Audio.ListOutputs(includeInactive: true);
        }
        catch (AudioApiException ex)
        {
            AppLog.Error("Sound-Geräte nicht lesbar", ex);
            audio = [];
        }

        var context = new ProfileEditorContext(services.ReadInventory(), services.ModeCache.Get, audio, otherProfileNames, controller.ApplyAsync);
        var viewModel = new ProfileEditorViewModel(start, isNew, context);
        var window = new ProfileEditorWindow(viewModel)
        {
            Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive),
        };
        if (window.Owner is null)
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return window.ShowDialog() == true ? viewModel.Result : null;
    }
}
