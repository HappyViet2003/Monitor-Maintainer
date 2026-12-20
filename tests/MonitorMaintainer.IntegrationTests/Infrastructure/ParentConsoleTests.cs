using MonitorMaintainer.Native.Infrastructure;

namespace MonitorMaintainer.IntegrationTests.Infrastructure;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public sealed class ParentConsoleTests : IDisposable
{
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalErr = Console.Error;

    [Fact]
    public void Real_attach_fails_gracefully_when_a_console_exists() =>
        Should.NotThrow(() => ParentConsole.TryAttach()); // The test host already owns a console.

    [Fact]
    public void Successful_attach_reopens_the_standard_streams()
    {
        ParentConsole.TryAttach(() => true).ShouldBeTrue();

        Console.Out.ShouldNotBeSameAs(_originalOut);
        Console.Error.ShouldNotBeSameAs(_originalErr);
    }

    [Fact]
    public void Failed_attach_keeps_the_streams()
    {
        ParentConsole.TryAttach(() => false).ShouldBeFalse();

        Console.Out.ShouldBeSameAs(_originalOut);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalErr);
    }
}
