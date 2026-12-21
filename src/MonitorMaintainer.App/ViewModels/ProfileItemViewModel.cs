using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.ViewModels;

/// <summary>One profile in the list of the main window, with the details shown when it is selected.</summary>
public sealed class ProfileItemViewModel
{
    /// <summary>Size of the layout preview in the main window.</summary>
    public const double PreviewWidth = 540;
    public const double PreviewHeight = 170;
    private const double PreviewMargin = 10;
    private const double MaxPreviewScale = 0.08;

    public ProfileItemViewModel(Profile profile, bool isActive)
    {
        ArgumentNullException.ThrowIfNull(profile);
        Profile = profile;
        IsActive = isActive;
        var fit = ProfileLayout.Fit(
            [.. profile.Displays.Select(d => new LayoutRect(d.X, d.Y, d.Width, d.Height))],
            PreviewWidth,
            PreviewHeight,
            PreviewMargin,
            MaxPreviewScale);
        Displays = [.. profile.Displays.Select(d => new ProfileDisplayDetailsViewModel(d, fit, PreviewMargin))];
    }

    public Profile Profile { get; }

    public string Name => Profile.Name;

    public bool IsActive { get; }

    public string Summary => ProfileDescription.Short(Profile);

    public IReadOnlyList<string> Details => ProfileDescription.Lines(Profile);

    /// <summary>The switched-on monitors as cards and preview tiles.</summary>
    public IReadOnlyList<ProfileDisplayDetailsViewModel> Displays { get; }

    public string Audio => Profile.Audio?.Name ?? ProfileDisplayDetailsViewModel.Unchanged;

    /// <summary>Everything the profile sets as plain text for the clipboard.</summary>
    public string CopyText => string.Join(Environment.NewLine, [Name, .. Details]);
}
