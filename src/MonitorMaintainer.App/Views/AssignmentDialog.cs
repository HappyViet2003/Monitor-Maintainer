using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.App.Views;

/// <summary>Lets the user pick which of several identical monitors a profile means.</summary>
internal static class AssignmentDialog
{
    /// <returns>The profile with the chosen monitors, or <c>null</c> when the user cancels.</returns>
    public static Profile? Resolve(Profile profile, IReadOnlyList<AmbiguousMonitor> ambiguous)
    {
        var displays = profile.Displays.ToList();
        foreach (var item in ambiguous)
        {
            var choice = PromptDialog.Choose(
                "Bildschirm zuordnen",
                $"Es sind mehrere baugleiche Bildschirme „{item.Entry.Monitor.Name}“ angeschlossen. Welcher gehört zum Profil „{profile.Name}“?",
                [.. item.Candidates.Select(Describe)]);
            if (choice is not { } index)
            {
                return null;
            }

            var chosen = MonitorRef.From(item.Candidates[index]);
            var position = displays.FindIndex(d => d.Monitor == item.Entry.Monitor);
            if (position >= 0)
            {
                displays[position] = displays[position] with { Monitor = chosen };
            }
        }

        return profile with { Displays = displays };
    }

    private static string Describe(MonitorInfo monitor) =>
        $"{monitor.Name} – Anschluss {monitor.Identity.ConnectorInstance}, {monitor.Output.ToDisplayName()}, "
        + (monitor.IsActive ? $"an: {monitor.CurrentMode} bei {monitor.Position}" : "aus");
}
