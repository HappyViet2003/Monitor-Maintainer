using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Displays;

/// <summary>Converts between Windows' relative scaling steps and percent values.</summary>
public static class DpiScale
{
    /// <summary>The scaling steps Windows offers, in order.</summary>
    public static IReadOnlyList<int> Percentages { get; } = [100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500];

    /// <summary>Recommended, current and allowed percent values of a source.</summary>
    public static DpiScaleInfo Describe(RawDpiScale raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var recommended = Math.Clamp(-raw.MinRelative, 0, Percentages.Count - 1);
        return new DpiScaleInfo(
            Recommended: Percentages[recommended],
            Current: At(recommended + Math.Clamp(raw.CurrentRelative, raw.MinRelative, raw.MaxRelative)),
            Minimum: At(recommended + raw.MinRelative),
            Maximum: At(recommended + raw.MaxRelative));
    }

    /// <summary>The relative step for a percent value, or <c>null</c> when it is not allowed for this source.</summary>
    public static int? ToRelative(int percent, RawDpiScale raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var index = Percentages.ToList().IndexOf(percent);
        if (index < 0)
        {
            return null;
        }

        var relative = index - Math.Clamp(-raw.MinRelative, 0, Percentages.Count - 1);
        return relative >= raw.MinRelative && relative <= raw.MaxRelative ? relative : null;
    }

    private static int At(int index) => Percentages[Math.Clamp(index, 0, Percentages.Count - 1)];
}

/// <summary>Scaling of a source in percent.</summary>
public sealed record DpiScaleInfo(int Recommended, int Current, int Minimum, int Maximum)
{
    /// <summary>Allowed percent values from minimum to maximum.</summary>
    public IReadOnlyList<int> Allowed => [.. DpiScale.Percentages.Where(p => p >= Minimum && p <= Maximum)];
}
