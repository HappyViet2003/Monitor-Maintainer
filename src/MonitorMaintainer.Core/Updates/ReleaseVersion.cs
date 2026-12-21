using System.Globalization;

namespace MonitorMaintainer.Core.Updates;

/// <summary>A release number like <c>1.2.3</c>; a leading <c>v</c> and suffixes such as <c>-beta</c> are ignored when parsing.</summary>
public sealed record ReleaseVersion(int Major, int Minor, int Patch) : IComparable<ReleaseVersion>
{
    public static bool operator <(ReleaseVersion? left, ReleaseVersion? right) => Compare(left, right) < 0;

    public static bool operator >(ReleaseVersion? left, ReleaseVersion? right) => Compare(left, right) > 0;

    public static bool operator <=(ReleaseVersion? left, ReleaseVersion? right) => Compare(left, right) <= 0;

    public static bool operator >=(ReleaseVersion? left, ReleaseVersion? right) => Compare(left, right) >= 0;

    /// <summary>Parses "v1.2.3", "1.2" or "1.2.3-beta"; returns <c>null</c> for anything else.</summary>
    public static ReleaseVersion? TryParse(string? text)
    {
        var value = text?.Trim().TrimStart('v', 'V');
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var end = value.IndexOfAny(['-', '+']);
        var parts = (end >= 0 ? value[..end] : value).Split('.');
        if (parts.Length is < 1 or > 3)
        {
            return null;
        }

        var numbers = new int[3];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return null;
            }
        }

        return new ReleaseVersion(numbers[0], numbers[1], numbers[2]);
    }

    /// <summary>The first three parts of an assembly version (a missing build counts as 0).</summary>
    public static ReleaseVersion FromAssemblyVersion(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new ReleaseVersion(version.Major, version.Minor, Math.Max(version.Build, 0));
    }

    public int CompareTo(ReleaseVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        var major = Major.CompareTo(other.Major);
        if (major != 0)
        {
            return major;
        }

        var minor = Minor.CompareTo(other.Minor);
        return minor != 0 ? minor : Patch.CompareTo(other.Patch);
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");

    private static int Compare(ReleaseVersion? left, ReleaseVersion? right) =>
        left is null ? (right is null ? 0 : -1) : left.CompareTo(right);
}
