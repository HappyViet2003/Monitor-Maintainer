using MonitorMaintainer.Core.Audio;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Native.Audio;

namespace MonitorMaintainer.IntegrationTests.Audio;

/// <summary>Switches the real default sound output and always switches it back.</summary>
[Trait(TestCategories.Name, TestCategories.Invasive)]
public class InvasiveAudioTests
{
    private readonly CoreAudioEndpointApi _api = new();

    [Fact]
    public async Task Audio_step_switches_to_another_output_and_back()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(TestCategories.InvasiveVariable) == "1", $"Nur mit {TestCategories.InvasiveVariable}=1 (ändert den Sound-Ausgang).");
        var original = _api.GetDefaultOutput();
        Assert.SkipWhen(original is null, "Kein Standard-Sound-Gerät vorhanden.");
        var other = _api.ListOutputs().FirstOrDefault(o => o.Id != original!.Id);
        Assert.SkipWhen(other is null, "Nur ein Sound-Gerät vorhanden.");

        var step = new AudioStep(_api, TimeProvider.System, () => TimeSpan.FromSeconds(2));
        var inventory = new DisplayInventory([]);
        try
        {
            var messages = await step.ApplyAsync(Profile(other!.Id, other.Name), inventory, TestContext.Current.CancellationToken);

            messages.ShouldBeEmpty();
            _api.GetDefaultOutput()!.Id.ShouldBe(other.Id);
            step.Capture(new Profile { Name = "x" }, inventory).Audio.ShouldBe(new AudioTarget(other.Id, other.Name));
        }
        finally
        {
            _api.SetDefaultOutput(original!.Id);
        }

        _api.GetDefaultOutput()!.Id.ShouldBe(original.Id);
    }

    private static Profile Profile(string id, string name) => new() { Name = "Test", Audio = new AudioTarget(id, name) };
}
