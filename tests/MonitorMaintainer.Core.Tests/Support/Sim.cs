using Microsoft.Extensions.Time.Testing;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Simulation;

namespace MonitorMaintainer.Core.Tests.Support;

/// <summary>The recorded PC (AOC + LG active, TV off) with helpers to build profiles from it.</summary>
internal sealed class Sim
{
    public SimulatedDisplayHardware Hardware { get; } = HardwareFixtures.CreateHardware();

    public DisplayInventory Inventory => new DisplayEnumerator(Hardware, Hardware).Enumerate();

    public MonitorInfo Monitor(string name) => Inventory.FindByName(name)!;

    /// <summary>A profile with the given monitors in their current mode and position.</summary>
    public Profile ProfileOf(params string[] names) => new()
    {
        Name = "Test",
        Displays = [.. names.Select(n => DisplayOf(Monitor(n)))],
    };

    public Profile With(Profile profile, string name, Func<ProfileDisplay, ProfileDisplay> change) =>
        ProfileMonitors.Update(profile, MonitorRef.From(Monitor(name)), change);

    /// <summary>Switches to the TV only (4K 120 Hz).</summary>
    public void SwitchToTv() =>
        new DisplaySetupApplier(Hardware, Hardware).Apply(new DisplaySetup([new DisplaySetupEntry(MonitorRef.From(Monitor("LG TV SSCR2")), 3840, 2160, 120, 0, 0, true)]));

    public static ProfileDisplay DisplayOf(MonitorInfo monitor) => monitor.CurrentMode is { } mode
        ? new ProfileDisplay(MonitorRef.From(monitor), mode.Width, mode.Height, mode.RefreshHz, monitor.Position!.Value.X, monitor.Position.Value.Y, monitor.IsPrimary)
        : new ProfileDisplay(MonitorRef.From(monitor), 3840, 2160, 60, 0, 0, false);
}

/// <summary>Runs code that waits on a <see cref="FakeTimeProvider"/> by advancing the clock until it finishes.</summary>
internal static class FakeTime
{
    public static async Task<T> RunAsync<T>(FakeTimeProvider time, TimeSpan step, Func<Task<T>> action)
    {
        var task = action();
        for (var i = 0; i < 10_000 && !task.IsCompleted; i++)
        {
            time.Advance(step);
            await Task.Delay(1);
        }

        return await task;
    }
}
