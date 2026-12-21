using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.Core.Tests.Infrastructure;

public class AppPathsTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "mm-root");

    [Fact]
    public void Files_are_located_below_root()
    {
        var paths = new AppPaths(Root);

        paths.Root.ShouldBe(Path.GetFullPath(Root));
        paths.ProfilesFile.ShouldBe(Path.Combine(paths.Root, "profiles.json"));
        paths.SettingsFile.ShouldBe(Path.Combine(paths.Root, "settings.json"));
        paths.PendingRevertFile.ShouldBe(Path.Combine(paths.Root, "pending-revert.json"));
        paths.LastConfirmedFile.ShouldBe(Path.Combine(paths.Root, "last-confirmed.json"));
        paths.LogsDirectory.ShouldBe(Path.Combine(paths.Root, "logs"));
        paths.UpdatesDirectory.ShouldBe(Path.Combine(paths.Root, "updates"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_root_is_rejected(string root)
    {
        Should.Throw<ArgumentException>(() => new AppPaths(root));
    }

    [Fact]
    public void Null_root_is_rejected()
    {
        Should.Throw<ArgumentNullException>(() => new AppPaths(null!));
    }

    [Fact]
    public void Defaults_to_appdata_folder()
    {
        var paths = AppPaths.ForCurrentUser(_ => null, _ => @"C:\Users\Test\AppData\Roaming");

        paths.Root.ShouldBe(@"C:\Users\Test\AppData\Roaming\Monitor-Maintainer");
    }

    [Fact]
    public void Environment_variable_overrides_appdata()
    {
        var paths = AppPaths.ForCurrentUser(
            name => name == AppPaths.DataDirVariable ? Root : null,
            _ => throw new InvalidOperationException("darf nicht aufgerufen werden"));

        paths.Root.ShouldBe(Path.GetFullPath(Root));
    }

    [Fact]
    public void Blank_environment_variable_is_ignored()
    {
        var paths = AppPaths.ForCurrentUser(_ => "  ", _ => @"D:\Data");

        paths.Root.ShouldBe(@"D:\Data\Monitor-Maintainer");
    }

    [Fact]
    public void Missing_appdata_is_reported()
    {
        var ex = Should.Throw<InvalidOperationException>(() => AppPaths.ForCurrentUser(_ => null, _ => string.Empty));

        ex.Message.ShouldContain("APPDATA");
    }

    [Fact]
    public void Real_environment_is_used_by_default()
    {
        var paths = AppPaths.ForCurrentUser();

        Path.IsPathRooted(paths.Root).ShouldBeTrue();
    }
}
