namespace MonitorMaintainer.E2ETests;

[Trait("Category", "E2E")]
public class AppStartTests
{
    [Fact]
    public void App_starts_and_shows_main_window()
    {
        using var session = AppSession.Start();

        var window = session.MainWindow();

        window.Title.ShouldBe("Monitor Maintainer");
        var status = window.FindFirstDescendant(cf => cf.ByAutomationId("StatusText"));
        status.ShouldNotBeNull();
        status.Name.ShouldBe("Noch keine Profile.");
        var about = window.FindFirstDescendant(cf => cf.ByAutomationId("AboutText"));
        about.ShouldNotBeNull();
        about.Name.ShouldContain("© 2026 HappyViet2003");
    }
}
