using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorMaintainer.App.Services;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.ViewModels;

/// <summary>Profiles and settings in the main window.</summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly ProfileLibrary _library;
    private readonly IProfileActions _actions;
    private readonly IAppDialogs _dialogs;

    public MainWindowViewModel(AppPaths paths, ProfileLibrary library, IProfileActions actions, IAppDialogs dialogs, UpdateViewModel? update = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(dialogs);
        _library = library;
        _actions = actions;
        _dialogs = dialogs;
        Update = update;
        DataDirectory = paths.Root;

        var settings = actions.Settings;
        _countdownSeconds = settings.CountdownSeconds;
        _audioTimeoutSeconds = settings.AudioTimeoutSeconds;
        _emergencyHotkey = settings.EmergencyHotkey;

        library.Changed += (_, _) => Refresh();
        actions.BusyChanged += (_, _) => OnPropertyChanged(nameof(IsBusy));
        Refresh();
    }

    public string Title => "Monitor Maintainer";

    public string DataDirectory { get; }

    /// <summary>Version and copyright of the app, e.g. "Version 0.1.0 · © 2026 HappyViet2003 · MIT-Lizenz".</summary>
    public string About { get; } = DescribeAbout(typeof(MainWindowViewModel).Assembly);

    /// <summary>Update hint and settings; <c>null</c> in the simulation, which never looks for updates.</summary>
    public UpdateViewModel? Update { get; }

    public bool HasUpdates => Update is not null;

    public ObservableCollection<ProfileItemViewModel> Profiles { get; } = [];

    public bool HasProfiles => Profiles.Count > 0;

    public bool HasSelection => SelectedProfile is not null;

    public bool IsBusy => _actions.IsBusy;

    public bool AutostartAvailable => _actions.AutostartAvailable;

    public bool AutostartEnabled
    {
        get => _actions.AutostartEnabled;
        set
        {
            _actions.AutostartEnabled = value;
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private ProfileItemViewModel? _selectedProfile;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private double _countdownSeconds;

    [ObservableProperty]
    private double _audioTimeoutSeconds;

    [ObservableProperty]
    private string _emergencyHotkey;

    [ObservableProperty]
    private string? _settingsMessage;

    /// <summary>Version (from the build, see publish.ps1 -Version) and the copyright set in Directory.Build.props.</summary>
    public static string DescribeAbout(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var version = assembly.GetName().Version is { } v ? v.ToString(3) : "?";
        var copyright = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright;
        return string.IsNullOrWhiteSpace(copyright) ? $"Version {version}" : $"Version {version} · {copyright}";
    }

    /// <summary>Reloads the list and marks the active profile.</summary>
    [RelayCommand]
    public void Refresh()
    {
        var selected = SelectedProfile?.Name;
        Profile? active = null;
        try
        {
            active = _actions.FindActive();
        }
        catch (DisplayApiException)
        {
            // Without readable display state no profile is marked.
        }

        Profiles.Clear();
        foreach (var profile in _library.Profiles)
        {
            Profiles.Add(new ProfileItemViewModel(profile, ReferenceEquals(profile, active)));
        }

        SelectedProfile = Profiles.FirstOrDefault(p => p.Name == selected) ?? Profiles.FirstOrDefault();
        OnPropertyChanged(nameof(HasProfiles));
        Status = _library.LoadWarning
            ?? (Profiles.Count == 0
                ? "Noch keine Profile."
                : string.Create(CultureInfo.CurrentCulture, $"{Profiles.Count} Profil(e){(active is null ? string.Empty : $", aktiv: {active.Name}")}"));
    }

    [RelayCommand]
    private async Task ApplyAsync(ProfileItemViewModel? item)
    {
        if ((item ?? SelectedProfile) is { } target)
        {
            await _actions.ApplyAsync(target.Profile);
            Refresh();
        }
    }

    [RelayCommand]
    private void SaveCurrent()
    {
        var name = _dialogs.AskName("Profil speichern", "Name für das neue Profil mit dem aktuellen Zustand:", _library.UniqueName(SuggestName()));
        if (name is null)
        {
            return;
        }

        if (_library.Find(name) is not null
            && !_dialogs.Confirm("Profil überschreiben?", $"Ein Profil „{name}“ gibt es schon. Mit dem aktuellen Zustand überschreiben?"))
        {
            return;
        }

        Capture(name, keepAudioOf: null);
        SelectedProfile = Profiles.FirstOrDefault(p => p.Name == name);
    }

    [RelayCommand]
    private void NewProfile()
    {
        Profile start;
        try
        {
            start = _actions.CaptureCurrent(_library.UniqueName("Neues Profil"));
        }
        catch (DisplayApiException ex)
        {
            _dialogs.ShowError("Zustand nicht lesbar", ex.Message);
            return;
        }

        if (_dialogs.EditProfile(start, isNew: true, [.. _library.Profiles.Select(p => p.Name)]) is { } created)
        {
            _library.Save(created);
            SelectedProfile = Profiles.FirstOrDefault(p => p.Name == created.Name);
        }
    }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedProfile is not { } item)
        {
            return;
        }

        var others = _library.Profiles.Select(p => p.Name).Where(n => !string.Equals(n, item.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (_dialogs.EditProfile(item.Profile, isNew: false, others) is not { } edited)
        {
            return;
        }

        if (!string.Equals(edited.Name, item.Name, StringComparison.Ordinal))
        {
            _library.Rename(item.Name, edited.Name);
        }

        _library.Save(edited);
        SelectedProfile = Profiles.FirstOrDefault(p => p.Name == edited.Name);
    }

    [RelayCommand]
    private void UpdateFromCurrent()
    {
        if (SelectedProfile is { } item
            && _dialogs.Confirm("Profil aktualisieren?", $"„{item.Name}“ mit dem aktuellen Zustand überschreiben?"))
        {
            Capture(item.Name, keepAudioOf: item.Profile);
        }
    }

    [RelayCommand]
    private void Rename()
    {
        if (SelectedProfile is not { } item || _dialogs.AskName("Profil umbenennen", "Neuer Name:", item.Name) is not { } name)
        {
            return;
        }

        try
        {
            _library.Rename(item.Name, name);
            SelectedProfile = Profiles.FirstOrDefault(p => p.Name == name);
        }
        catch (InvalidOperationException ex)
        {
            _dialogs.ShowError("Umbenennen nicht möglich", ex.Message);
        }
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedProfile is { } item && _dialogs.Confirm("Profil löschen?", $"„{item.Name}“ wirklich löschen?"))
        {
            _library.Remove(item.Name);
        }
    }

    [RelayCommand]
    private void CopyDetails()
    {
        if (SelectedProfile is { } item)
        {
            Status = _dialogs.CopyText(item.CopyText)
                ? $"„{item.Name}“ in die Zwischenablage kopiert."
                : "Die Zwischenablage ist gerade belegt. Bitte noch einmal versuchen.";
        }
    }

    [RelayCommand]
    private void MoveUp() => Move(-1);

    [RelayCommand]
    private void MoveDown() => Move(1);

    [RelayCommand]
    private void SaveSettings()
    {
        var error = _actions.SaveSettings(_actions.Settings with
        {
            CountdownSeconds = (int)Math.Round(CountdownSeconds),
            AudioTimeoutSeconds = (int)Math.Round(AudioTimeoutSeconds),
            EmergencyHotkey = EmergencyHotkey,
        });
        var saved = _actions.Settings;
        CountdownSeconds = saved.CountdownSeconds;
        AudioTimeoutSeconds = saved.AudioTimeoutSeconds;
        EmergencyHotkey = saved.EmergencyHotkey;
        SettingsMessage = error ?? "Einstellungen gespeichert.";
    }

    private void Move(int offset)
    {
        if (SelectedProfile is { } item)
        {
            _library.Move(item.Name, offset);
            SelectedProfile = Profiles.FirstOrDefault(p => p.Name == item.Name);
        }
    }

    private void Capture(string name, Profile? keepAudioOf)
    {
        try
        {
            var captured = _actions.CaptureCurrent(name);
            _library.Save(keepAudioOf is not null && captured.Audio is null ? captured with { Audio = keepAudioOf.Audio } : captured);
        }
        catch (DisplayApiException ex)
        {
            _dialogs.ShowError("Zustand nicht lesbar", ex.Message);
        }
    }

    private string SuggestName()
    {
        try
        {
            var current = _actions.CaptureCurrent("Neu");
            return current.Displays.Count == 1 ? current.Displays[0].Monitor.Name : "Monitore";
        }
        catch (DisplayApiException)
        {
            return "Profil";
        }
    }
}
