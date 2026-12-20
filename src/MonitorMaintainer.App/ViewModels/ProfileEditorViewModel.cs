using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.ViewModels;

/// <summary>Everything the editor needs about the PC.</summary>
public sealed record ProfileEditorContext(
    DisplayInventory Inventory,
    Func<MonitorInfo, IReadOnlyList<DisplayMode>?> ModesOf,
    IReadOnlyList<AudioEndpoint> AudioOutputs,
    IReadOnlyCollection<string> OtherProfileNames,
    Func<Profile, Task> Test);

/// <summary>Creates or edits a profile: monitors, arrangement, HDR, scaling, NVIDIA color and sound.</summary>
public sealed partial class ProfileEditorViewModel : ObservableObject
{
    public const double CanvasWidth = 620;
    public const double CanvasHeight = 230;
    private const double CanvasMargin = 12;
    private const double SnapCanvasPixels = 18;

    private readonly ProfileEditorContext _context;
    private double _scale = 0.05;
    private int _originX;
    private int _originY;
    private bool _updatingPrimary;

    public ProfileEditorViewModel(Profile start, bool isNew, ProfileEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        IsNew = isNew;
        _name = start.Name;

        var resolved = ProfileMonitors.Resolve(start, context.Inventory);
        foreach (var monitor in context.Inventory.Monitors)
        {
            var stored = resolved.FirstOrDefault(r => ReferenceEquals(r.Monitor, monitor))?.Display;
            var hdr = monitor.Hdr.IsKnown ? monitor.Hdr.Supported : (bool?)null;
            Add(new EditorMonitorViewModel(stored?.Monitor ?? MonitorRef.From(monitor), context.ModesOf(monitor), true, monitor.IsActive, hdr, stored));
        }

        foreach (var missing in start.Displays.Where(d => resolved.All(r => r.Display != d)))
        {
            Add(new EditorMonitorViewModel(missing.Monitor, [missing.Mode], false, false, null, missing));
        }

        AudioChoices = BuildAudioChoices(context.AudioOutputs, start.Audio);
        _selectedAudio = AudioChoices.FirstOrDefault(c => c.Value is not null && c.Value.EndpointId == start.Audio?.EndpointId)
            ?? AudioChoices.FirstOrDefault(c => c.Value is not null && c.Value.Name == start.Audio?.Name)
            ?? AudioChoices[0];
        UpdateCanvas();
    }

    /// <summary>Raised with <c>true</c> after saving, <c>false</c> when cancelled.</summary>
    public event EventHandler<bool>? CloseRequested;

    public bool IsNew { get; }

    public string Title => IsNew ? "Neues Profil" : $"Profil „{Name}“ bearbeiten";

    public ObservableCollection<EditorMonitorViewModel> Monitors { get; } = [];

    public IReadOnlyList<Choice<AudioTarget>> AudioChoices { get; }

    /// <summary>The saved profile after <see cref="SaveCommand"/>.</summary>
    public Profile? Result { get; private set; }

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private Choice<AudioTarget> _selectedAudio;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private bool _isTesting;

    /// <summary>Builds the profile from the current input or returns the problems.</summary>
    public (Profile? Profile, IReadOnlyList<string> Problems) Build()
    {
        var problems = new List<string>();
        var name = Name.Trim();
        if (name.Length == 0)
        {
            problems.Add("Bitte einen Namen eingeben.");
        }
        else if (_context.OtherProfileNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            problems.Add($"Ein anderes Profil heißt schon „{name}“.");
        }

        var enabled = Monitors.Where(m => m.IsEnabled).ToList();
        if (enabled.Count == 0)
        {
            problems.Add("Mindestens ein Bildschirm muss eingeschaltet sein.");
        }

        problems.AddRange(ProfileLayout.Validate([.. enabled.Select(m => (m.Name, m.Rect))]));
        if (problems.Count > 0)
        {
            return (null, problems);
        }

        var displays = enabled.Select(m => m.ToProfileDisplay()).ToList();
        if (!displays.Any(d => d.IsPrimary))
        {
            displays[0] = displays[0] with { IsPrimary = true };
        }

        var normalized = DisplaySetup.NormalizeLayout([.. displays.Select(d => new DisplaySetupEntry(d.Monitor, d.Width, d.Height, d.RefreshHz, d.X, d.Y, d.IsPrimary))]);
        displays = [.. displays.Select((d, i) => d with { X = normalized[i].X, Y = normalized[i].Y, IsPrimary = normalized[i].IsPrimary })];
        return (new Profile { Name = name, Displays = displays, Audio = SelectedAudio.Value }, []);
    }

    /// <summary>Called after a tile was dragged: converts canvas to desktop coordinates and snaps to neighbours.</summary>
    public void CommitDrag(EditorMonitorViewModel monitor)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        var x = (int)Math.Round(((monitor.CanvasLeft - CanvasMargin) / _scale) + _originX);
        var y = (int)Math.Round(((monitor.CanvasTop - CanvasMargin) / _scale) + _originY);
        var others = Monitors.Where(m => m.IsEnabled && m != monitor).Select(m => m.Rect);
        var snapped = ProfileLayout.Snap(new LayoutRect(x, y, monitor.Width, monitor.Height), others, (int)(SnapCanvasPixels / _scale));
        monitor.X = snapped.X;
        monitor.Y = snapped.Y;
        UpdateCanvas();
    }

    /// <summary>Recomputes the tile positions so all switched-on monitors fit the canvas.</summary>
    public void UpdateCanvas()
    {
        var enabled = Monitors.Where(m => m.IsEnabled).ToList();
        if (enabled.Count == 0)
        {
            return;
        }

        _originX = enabled.Min(m => m.X);
        _originY = enabled.Min(m => m.Y);
        var width = Math.Max(1, enabled.Max(m => m.X + m.Width) - _originX);
        var height = Math.Max(1, enabled.Max(m => m.Y + m.Height) - _originY);
        _scale = Math.Min((CanvasWidth - (2 * CanvasMargin)) / width, (CanvasHeight - (2 * CanvasMargin)) / height);
        _scale = Math.Min(_scale, 0.08);
        foreach (var monitor in enabled)
        {
            monitor.CanvasLeft = CanvasMargin + ((monitor.X - _originX) * _scale);
            monitor.CanvasTop = CanvasMargin + ((monitor.Y - _originY) * _scale);
            monitor.CanvasWidth = monitor.Width * _scale;
            monitor.CanvasHeight = monitor.Height * _scale;
        }
    }

    [RelayCommand]
    private void ArrangeInRow()
    {
        var enabled = Monitors.Where(m => m.IsEnabled).OrderBy(m => m.X).ToList();
        var arranged = ProfileLayout.ArrangeInRow([.. enabled.Select(m => m.Rect)]);
        for (var i = 0; i < enabled.Count; i++)
        {
            enabled[i].X = arranged[i].X;
            enabled[i].Y = arranged[i].Y;
        }

        UpdateCanvas();
    }

    [RelayCommand]
    private void Save()
    {
        var (profile, problems) = Build();
        if (profile is null)
        {
            Error = string.Join(Environment.NewLine, problems);
            return;
        }

        Result = profile;
        CloseRequested?.Invoke(this, true);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);

    [RelayCommand]
    private async Task TestAsync()
    {
        var (profile, problems) = Build();
        if (profile is null)
        {
            Error = string.Join(Environment.NewLine, problems);
            return;
        }

        Error = null;
        IsTesting = true;
        try
        {
            await _context.Test(profile);
        }
        finally
        {
            IsTesting = false;
        }
    }

    private static List<Choice<AudioTarget>> BuildAudioChoices(IReadOnlyList<AudioEndpoint> outputs, AudioTarget? current)
    {
        var choices = new List<Choice<AudioTarget>> { new("Unverändert lassen", null) };
        choices.AddRange(outputs.Where(o => o.IsActive).OrderBy(o => o.Name).Select(o => new Choice<AudioTarget>(o.Name, new AudioTarget(o.Id, o.Name))));
        var activeNames = outputs.Where(o => o.IsActive).Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        choices.AddRange(outputs
            .Where(o => !o.IsActive && !activeNames.Contains(o.Name))
            .DistinctBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(o => o.Name)
            .Select(o => new Choice<AudioTarget>($"{o.Name} (gerade nicht verbunden)", new AudioTarget(o.Id, o.Name))));
        if (current is not null && choices.All(c => c.Value?.EndpointId != current.EndpointId && c.Value?.Name != current.Name))
        {
            choices.Add(new Choice<AudioTarget>($"{current.Name} (nicht gefunden)", current));
        }

        return choices;
    }

    /// <summary>Keeps exactly one switched-on monitor marked as primary.</summary>
    private void EnsurePrimary()
    {
        if (!Monitors.Any(m => m.IsEnabled && m.IsPrimary) && Monitors.FirstOrDefault(m => m.IsEnabled) is { } first)
        {
            first.IsPrimary = true;
        }
    }

    private void Add(EditorMonitorViewModel monitor)
    {
        monitor.PropertyChanged += OnMonitorChanged;
        Monitors.Add(monitor);
    }

    private void OnMonitorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not EditorMonitorViewModel monitor)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(EditorMonitorViewModel.IsPrimary) when monitor.IsPrimary && !_updatingPrimary:
                _updatingPrimary = true;
                foreach (var other in Monitors.Where(m => m != monitor))
                {
                    other.IsPrimary = false;
                }

                monitor.IsEnabled = true;
                _updatingPrimary = false;
                break;
            case nameof(EditorMonitorViewModel.IsEnabled):
                if (monitor.IsEnabled && Monitors.Count(m => m.IsEnabled) > 1)
                {
                    // Place a newly switched-on monitor to the right of the others.
                    var right = Monitors.Where(m => m.IsEnabled && m != monitor).Max(m => m.X + m.Width);
                    var top = Monitors.Where(m => m.IsEnabled && m != monitor).Min(m => m.Y);
                    monitor.X = right;
                    monitor.Y = top;
                }

                if (!monitor.IsEnabled && monitor.IsPrimary)
                {
                    monitor.IsPrimary = false;
                }

                EnsurePrimary();
                UpdateCanvas();
                break;
            case nameof(EditorMonitorViewModel.X) or nameof(EditorMonitorViewModel.Y)
                or nameof(EditorMonitorViewModel.SelectedResolution):
                UpdateCanvas();
                break;
        }
    }
}
