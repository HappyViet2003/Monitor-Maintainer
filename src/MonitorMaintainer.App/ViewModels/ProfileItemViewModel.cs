using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.ViewModels;

/// <summary>One profile in the list of the main window.</summary>
public sealed class ProfileItemViewModel(Profile profile, bool isActive)
{
    public Profile Profile { get; } = profile;

    public string Name => Profile.Name;

    public bool IsActive { get; } = isActive;

    public string Summary => ProfileDescription.Short(Profile);

    public IReadOnlyList<string> Details => ProfileDescription.Lines(Profile);
}
