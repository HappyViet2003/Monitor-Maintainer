using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.IntegrationTests.Infrastructure;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class AppPathsIntegrationTests
{
    [Fact]
    public void Real_appdata_folder_is_resolved()
    {
        var paths = AppPaths.ForCurrentUser(_ => null);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        paths.Root.ShouldBe(Path.Combine(appData, AppPaths.AppFolderName));
    }

    [Fact]
    public void Data_folder_is_writable_in_temp_location()
    {
        var root = Directory.CreateTempSubdirectory("mm-int-").FullName;
        try
        {
            var paths = new AppPaths(root);
            File.WriteAllText(paths.SettingsFile, "{}");

            File.ReadAllText(paths.SettingsFile).ShouldBe("{}");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
