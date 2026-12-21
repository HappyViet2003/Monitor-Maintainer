using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Services;

/// <summary>What the view models may do with profiles and settings (implemented by <see cref="AppController"/>).</summary>
public interface IProfileActions
{
    bool IsBusy { get; }

    event EventHandler? BusyChanged;

    Task ApplyAsync(Profile profile);

    /// <summary>Describes the current state as a profile (not saved yet).</summary>
    Profile CaptureCurrent(string name);

    Profile? FindActive();

    bool AutostartAvailable { get; }

    bool AutostartEnabled { get; set; }

    AppSettings Settings { get; }

    /// <summary>Saves and applies the settings; returns an error text if the hotkey cannot be used.</summary>
    string? SaveSettings(AppSettings settings);
}

/// <summary>Small dialogs, kept behind an interface so view models stay testable.</summary>
public interface IAppDialogs
{
    string? AskName(string title, string prompt, string initialValue);

    bool Confirm(string title, string message);

    void ShowError(string title, string message);

    /// <summary>Puts text on the clipboard; returns <c>false</c> when another program holds it.</summary>
    bool CopyText(string text);

    /// <summary>Opens the profile editor; returns the saved profile or <c>null</c> when cancelled.</summary>
    Profile? EditProfile(Profile start, bool isNew, IReadOnlyCollection<string> otherProfileNames);
}

/// <summary>Tray notifications.</summary>
public interface INotifier
{
    void Info(string title, string message);

    void Error(string title, string message);
}
