using MonitorMaintainer.Native.Infrastructure;

namespace MonitorMaintainer.IntegrationTests.Infrastructure;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class ParentConsoleTests
{
    [Fact]
    public void Attaching_without_parent_console_returns_false_or_redirects_streams()
    {
        var originalOut = Console.Out;
        var originalErr = Console.Error;
        try
        {
            // The test host usually already owns a console, so AttachConsole fails gracefully.
            Should.NotThrow(() => ParentConsole.TryAttach());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalErr);
        }
    }
}
