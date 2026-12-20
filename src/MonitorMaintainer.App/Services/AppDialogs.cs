using MonitorMaintainer.App.Views;

namespace MonitorMaintainer.App.Services;

internal sealed class AppDialogs : IAppDialogs
{
    public string? AskName(string title, string prompt, string initialValue) => PromptDialog.AskText(title, prompt, initialValue);

    public bool Confirm(string title, string message) => PromptDialog.Confirm(title, message, "OK");

    public void ShowError(string title, string message) => PromptDialog.Inform(title, message);
}
