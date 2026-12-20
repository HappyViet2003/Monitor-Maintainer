using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Native.Audio;

namespace MonitorMaintainer.IntegrationTests.Audio;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class CoreAudioReadTests
{
    private readonly CoreAudioEndpointApi _api = new();

    [Fact]
    public void Lists_outputs_with_ids_and_names_and_the_default_is_one_of_them()
    {
        var outputs = _api.ListOutputs();
        Assert.SkipWhen(outputs.Count == 0, "Kein aktives Sound-Gerät vorhanden.");

        outputs.ShouldAllBe(o => o.Id.Length > 0 && o.Name.Length > 0);
        outputs.Select(o => o.Id).ShouldBeUnique();
        var current = _api.GetDefaultOutput();
        current.ShouldNotBeNull();
        outputs.ShouldContain(current);
    }

    [Fact]
    public void Setting_an_unknown_device_is_reported_as_audio_error()
    {
        Assert.SkipWhen(_api.ListOutputs().Count == 0, "Kein aktives Sound-Gerät vorhanden.");

        Should.Throw<AudioApiException>(() => _api.SetDefaultOutput("{0.0.0.00000000}.{00000000-0000-0000-0000-000000000000}"));
    }
}
