using MonitorMaintainer.Core.Updates;

namespace MonitorMaintainer.Core.Tests.Updates;

public class ReleaseVersionTests
{
    [Theory]
    [InlineData("v1.2.3", 1, 2, 3)]
    [InlineData("V0.1", 0, 1, 0)]
    [InlineData("2", 2, 0, 0)]
    [InlineData(" 1.2.3-beta.1 ", 1, 2, 3)]
    [InlineData("1.2.3+build", 1, 2, 3)]
    public void Parses_tags_and_ignores_suffixes(string text, int major, int minor, int patch) =>
        ReleaseVersion.TryParse(text).ShouldBe(new ReleaseVersion(major, minor, patch));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v")]
    [InlineData("1.2.3.4")]
    [InlineData("a.b")]
    [InlineData("1..2")]
    [InlineData("-1.0.0")]
    public void Rejects_anything_else(string? text) => ReleaseVersion.TryParse(text).ShouldBeNull();

    [Fact]
    public void Compares_major_then_minor_then_patch()
    {
        var v010 = new ReleaseVersion(0, 1, 0);
        var v011 = new ReleaseVersion(0, 1, 1);
        var v020 = new ReleaseVersion(0, 2, 0);
        var v100 = new ReleaseVersion(1, 0, 0);

        (v011 > v010).ShouldBeTrue();
        (v020 > v011).ShouldBeTrue();
        (v100 > v020).ShouldBeTrue();
        (v010 < v100).ShouldBeTrue();
        (v010 <= new ReleaseVersion(0, 1, 0)).ShouldBeTrue();
        (v011 >= v010).ShouldBeTrue();
        v010.CompareTo(new ReleaseVersion(0, 1, 0)).ShouldBe(0);
    }

    [Fact]
    public void Null_counts_as_lowest()
    {
        var version = new ReleaseVersion(0, 0, 1);
        ReleaseVersion? none = null;
        ReleaseVersion? other = null;

        version.CompareTo(null).ShouldBe(1);
        (none < version).ShouldBeTrue();
        (version > none).ShouldBeTrue();
        (none <= other).ShouldBeTrue();
        (none >= other).ShouldBeTrue();
    }

    [Fact]
    public void Takes_three_parts_of_an_assembly_version()
    {
        ReleaseVersion.FromAssemblyVersion(new Version(1, 2, 3, 4)).ShouldBe(new ReleaseVersion(1, 2, 3));
        ReleaseVersion.FromAssemblyVersion(new Version(1, 2)).ShouldBe(new ReleaseVersion(1, 2, 0));
        Should.Throw<ArgumentNullException>(() => ReleaseVersion.FromAssemblyVersion(null!));
    }

    [Fact]
    public void Prints_without_prefix() => new ReleaseVersion(0, 10, 2).ToString().ShouldBe("0.10.2");
}
