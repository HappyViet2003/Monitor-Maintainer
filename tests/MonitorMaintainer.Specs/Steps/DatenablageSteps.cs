using MonitorMaintainer.Core.Infrastructure;
using Reqnroll;

namespace MonitorMaintainer.Specs.Steps;

[Binding]
public sealed class DatenablageSteps
{
    private string _appData = @"C:\Users\Default\AppData\Roaming";
    private string? _override;
    private AppPaths? _paths;

    private AppPaths Paths => _paths ?? throw new InvalidOperationException("Ablage wurde noch nicht bestimmt.");

    [Given("der Ordner für Anwendungsdaten ist {string}")]
    public void GivenAppDataFolder(string folder) => _appData = folder;

    [Given("es ist kein eigener Datenordner gesetzt")]
    public void GivenNoOverride() => _override = null;

    [Given("der eigene Datenordner ist {string}")]
    public void GivenOverride(string folder) => _override = folder;

    [When("die App ihre Ablage bestimmt")]
    public void WhenResolving() =>
        _paths = AppPaths.ForCurrentUser(
            name => name == AppPaths.DataDirVariable ? _override : null,
            _ => _appData);

    [Then("liegen die Daten in {string}")]
    public void ThenRootIs(string expected) => Paths.Root.ShouldBe(expected);

    [Then("die Profile liegen in {string} in diesem Ordner")]
    public void ThenProfilesFileIs(string fileName) =>
        Paths.ProfilesFile.ShouldBe(Path.Combine(Paths.Root, fileName));

    [Then("liegt {string} unter {string}")]
    public void ThenPurposeLocatedAt(string purpose, string expected)
    {
        var actual = purpose switch
        {
            "Profile" => Paths.ProfilesFile,
            "Einstellungen" => Paths.SettingsFile,
            "Rücksprung-Snapshot" => Paths.PendingRevertFile,
            "Letzte bestätigte Konfig" => Paths.LastConfirmedFile,
            "Protokolle" => Paths.LogsDirectory,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unbekannter Zweck"),
        };
        actual.ShouldBe(expected);
    }
}
