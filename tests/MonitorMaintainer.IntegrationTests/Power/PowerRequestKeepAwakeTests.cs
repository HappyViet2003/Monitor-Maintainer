using System.Diagnostics;
using MonitorMaintainer.Native.Power;

namespace MonitorMaintainer.IntegrationTests.Power;

/// <summary>
/// The power request against Windows. Harmless: it only keeps the display on for the duration of the test,
/// and closing the handle ends it.
/// </summary>
[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public sealed class PowerRequestKeepAwakeTests
{
    [Fact]
    public void Sets_and_clears_the_request_repeatedly()
    {
        using var keepAwake = new PowerRequestKeepAwake($"Monitor Maintainer Test {Guid.NewGuid():N}");

        keepAwake.Set(false); // Clearing before anything was set does nothing.
        keepAwake.Set(true);
        keepAwake.Set(true);
        keepAwake.Set(false);
        keepAwake.Set(true);
    }

    [Fact]
    public void Dispose_ends_the_request_and_allows_a_new_one()
    {
        var keepAwake = new PowerRequestKeepAwake($"Monitor Maintainer Test {Guid.NewGuid():N}");
        keepAwake.Set(true);

        keepAwake.Dispose();
        keepAwake.Dispose();

        keepAwake.Set(true); // A fresh request after Dispose.
        keepAwake.Dispose();
        PowerRequestKeepAwake.Reason.ShouldBe("Monitor Maintainer: Bildschirm anlassen");
    }

    [Fact]
    public void Windows_lists_the_request_with_its_reason_when_elevated()
    {
        if (!Environment.IsPrivilegedProcess)
        {
            return; // powercfg /requests needs administrator rights.
        }

        var reason = $"Monitor Maintainer Test {Guid.NewGuid():N}";
        using var keepAwake = new PowerRequestKeepAwake(reason);
        keepAwake.Set(true);

        PowerRequests().ShouldContain(reason);
        keepAwake.Set(false);
        PowerRequests().ShouldNotContain(reason);
    }

    private static string PowerRequests()
    {
        using var process = Process.Start(new ProcessStartInfo("powercfg", "/requests") { RedirectStandardOutput = true, UseShellExecute = false })!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output;
    }
}
