using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorMaintainer.App.Services;
using MonitorMaintainer.Core.Updates;

namespace MonitorMaintainer.App.ViewModels;

/// <summary>Update hint in the main window, the "Updates" settings and the update dialog.</summary>
public sealed partial class UpdateViewModel : ObservableObject
{
    private const string DefaultNotes = "Verbesserungen und Fehlerbehebungen.";

    private readonly IUpdateActions _actions;

    public UpdateViewModel(IUpdateActions actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        _actions = actions;
        actions.Changed += (_, _) => Refresh();
    }

    /// <summary>Asks the dialog to close (after "Version überspringen").</summary>
    public event EventHandler? CloseRequested;

    public string CurrentVersionText => $"Installiert: v{_actions.Current}";

    public bool IsOffered => _actions.IsOffered;

    public string OfferTitle => _actions.Latest is { } latest ? $"Update auf v{latest.Version} verfügbar" : string.Empty;

    public string Headline => _actions.Latest is { } latest
        ? $"Version v{latest.Version} ist da (installiert: v{_actions.Current}). Deine Profile und Einstellungen bleiben beim Update erhalten."
        : $"Du hast die aktuellste Version (v{_actions.Current}).";

    public string Notes => _actions.Latest is { Notes: { Length: > 0 } notes } ? notes : DefaultNotes;

    public string Status => _actions.State switch
    {
        UpdateState.Checking => "Prüfe GitHub auf eine neue Version…",
        UpdateState.UpToDate => $"Du hast die aktuellste Version (v{_actions.Current}).",
        UpdateState.Available when _actions.Error is { Length: > 0 } error => $"Neue Version v{_actions.Latest?.Version} verfügbar. Letzte Prüfung fehlgeschlagen: {error}",
        UpdateState.Available => $"Neue Version v{_actions.Latest?.Version} verfügbar.",
        UpdateState.Failed => $"Update-Server gerade nicht erreichbar: {_actions.Error} Neuer Versuch in 5 Minuten.",
        UpdateState.Downloading or UpdateState.Installing => ProgressText,
        UpdateState.InstallFailed => $"Update fehlgeschlagen: {_actions.Error}",
        _ => "Die App sucht beim Start und danach stündlich nach neuen Versionen.",
    };

    public bool IsBusy => _actions.State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;

    public bool IsDownloading => _actions.State is UpdateState.Downloading or UpdateState.Installing;

    public bool IsInstalling => _actions.State == UpdateState.Installing;

    public int Progress => _actions.Progress;

    public string ProgressText => IsInstalling ? "Installiere und starte neu…" : $"Lade Update… {_actions.Progress} %";

    public bool HasError => _actions.State == UpdateState.InstallFailed;

    public string? Error => HasError ? $"⚠ {_actions.Error}" : null;

    public string InstallText => HasError
        ? "Erneut versuchen"
        : _actions.CanInstall ? "Jetzt aktualisieren & neu starten" : "Neue Version herunterladen";

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        var result = await _actions.CheckAsync();
        if (result.Status == UpdateCheckStatus.Available)
        {
            _actions.ShowDialog();
        }
    }

    private bool CanCheck() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanStartInstall))]
    private async Task InstallAsync()
    {
        if (!_actions.CanInstall)
        {
            _actions.OpenDownload();
            return;
        }

        await _actions.InstallAsync();
    }

    private bool CanStartInstall() =>_actions.Latest is not null && !IsDownloading;

    [RelayCommand]
    private void Skip()
    {
        _actions.Skip();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Download() => _actions.OpenDownload();

    [RelayCommand]
    private void ShowDetails() => _actions.ShowDialog();

    private void Refresh()
    {
        OnPropertyChanged(string.Empty);
        CheckCommand.NotifyCanExecuteChanged();
        InstallCommand.NotifyCanExecuteChanged();
    }
}
