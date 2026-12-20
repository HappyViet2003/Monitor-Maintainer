using System.Globalization;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;
using MonitorMaintainer.Specs.Support;
using Reqnroll;

namespace MonitorMaintainer.Specs.Steps;

/// <summary>Steps for whole profiles: sound, HDR, scaling, NVIDIA color, safety net and profile management.</summary>
[Binding]
public sealed class ProfilSteps(ProfileContext context)
{
    private ProfileApplier? _applier;

    private ProfileApplier Applier => _applier ??= context.NewApplier();

    private ProfileApplyResult Result => context.LastResult ?? throw new InvalidOperationException("Es wurde kein Profil angewendet.");

    private Profile Profile(string name) => context.Library.Find(name) ?? throw new InvalidOperationException($"Profil \"{name}\" gibt es nicht.");

    // ----- Angenommen -----

    [Given("das Profil {string} mit den aktiven Bildschirmen")]
    public void GivenProfileFromCurrentState(string name) =>
        context.Library.Save(Applier.Capture.Capture(name) with { Audio = null });

    [Given("das Profil {string} mit nur {string} in {int}x{int} bei {int} Hz")]
    public void GivenSingleMonitorProfile(string name, string monitor, int width, int height, int hz) =>
        context.Library.Save(new Profile
        {
            Name = name,
            Displays = [new ProfileDisplay(context.Ref(monitor), width, height, hz, 0, 0, true)],
        });

    [Given("im Profil {string} ist der Sound {string}")]
    public void GivenProfileAudio(string name, string device)
    {
        var known = context.Audio.ListOutputs(includeInactive: true).FirstOrDefault(o => o.Name == device);
        context.Library.Save(Profile(name) with { Audio = new AudioTarget(known?.Id ?? "{unbekannte-id}", device) });
    }

    [Given("im Profil {string} hat {string} HDR {string}")]
    public void GivenProfileHdr(string name, string monitor, string state) =>
        Update(name, monitor, d => d with { Hdr = OnOff(state) });

    [Given("im Profil {string} hat {string} die Skalierung {int} %")]
    public void GivenProfileScaling(string name, string monitor, int percent) =>
        Update(name, monitor, d => d with { ScalePercent = percent });

    [Given("im Profil {string} hat {string} die NVIDIA-Farbe {string}")]
    public void GivenProfileColor(string name, string monitor, string color) =>
        Update(name, monitor, d => d with { Color = ParseColor(color) });

    [Given("die gespeicherten Profile {string}")]
    public void GivenStoredProfiles(string names)
    {
        foreach (var name in List(names))
        {
            GivenSingleMonitorProfile(name, "LG TV SSCR2", 3840, 2160, 60);
        }
    }

    [Given("der Sound wartet höchstens {int} Sekunden auf ein Gerät")]
    public void GivenAudioTimeout(int seconds) => context.AudioTimeoutSeconds = seconds;

    [Given("der TV-Sound erscheint erst {int} Sekunden nach dem Einschalten")]
    public void GivenAudioDelay(int seconds) => context.Audio.AppearAfterQueries = seconds * 2; // Polled every 0.5 s.

    [Given("Windows übernimmt den neuen Sound-Ausgang nicht")]
    public void GivenAudioIgnored() => context.Audio.IgnoreSetDefault = true;

    [Given("{string} unterstützt HDR")]
    public void GivenHdrSupported(string monitor) => context.Hardware.SetHdrSupport(monitor, supported: true);

    [Given("{string} unterstützt kein HDR")]
    public void GivenHdrNotSupported(string monitor) => context.Hardware.SetHdrSupport(monitor, supported: false);

    [Given("es ist kein NVIDIA-Treiber installiert")]
    public void GivenNoNvidia() => context.NvidiaAvailable = false;

    [Given("die aktuelle Konfiguration wurde bestätigt")]
    public void GivenConfirmed() => Applier.Confirm();

    [Given("die Profil-Datei ist beschädigt")]
    public void GivenDamagedFile() => context.FileSystem.AddFile(ProfileContext.Paths.ProfilesFile, new("{ \"profiles\": [ kaputt"));

    // ----- Wenn -----

    [When("ich das Profil {string} anwende")]
    public async Task WhenApply(string name)
    {
        var profile = Profile(name);
        context.LastResult = await context.RunAsync(() => Applier.ApplyAsync(profile)).ConfigureAwait(false);
    }

    [Given("ich habe das Profil {string} angewendet und behalten")]
    public async Task GivenAppliedAndKept(string name)
    {
        await WhenApply(name).ConfigureAwait(false);
        Applier.Confirm();
    }

    [When("ich im Countdown {string} wähle")]
    public Task WhenCountdownChoice(string choice) => choice switch
    {
        "Behalten" => Task.Run(Applier.Confirm),
        "Zurücksetzen" => Revert(),
        _ => throw new ArgumentException($"Unbekannte Auswahl \"{choice}\".", nameof(choice)),
    };

    [When("der Countdown ohne Bestätigung abläuft")]
    public Task WhenCountdownExpires() => Revert();

    [When("der PC während des Countdowns neu startet")]
    public void WhenRebootDuringCountdown()
    {
        context.Hardware.SimulateReboot();
        _applier = null;
    }

    [When("die App während des Countdowns abstürzt und neu startet")]
    public async Task WhenCrashAndRestart()
    {
        _applier = null;
        context.Restart();
        _ = await context.RunAsync(() => Applier.RecoverPendingAsync()).ConfigureAwait(false);
    }

    [When("ich den Notfall-Hotkey drücke")]
    public async Task WhenEmergency() =>
        context.LastResult = await context.RunAsync(() => Applier.RestoreLastConfirmedAsync()).ConfigureAwait(false);

    [When("ich den aktuellen Zustand als Profil {string} speichere")]
    public void WhenSaveCurrent(string name) => context.Library.Save(Applier.Capture.Capture(name));

    [When("ich das Profil {string} in {string} umbenenne")]
    public void WhenRename(string oldName, string newName)
    {
        try
        {
            context.Library.Rename(oldName, newName);
        }
        catch (InvalidOperationException ex)
        {
            context.LastError = ex.Message;
        }
    }

    [When("ich das Profil {string} nach oben schiebe")]
    public void WhenMoveUp(string name) => context.Library.Move(name, -1);

    [When("ich das Profil {string} lösche")]
    public void WhenDelete(string name) => context.Library.Remove(name);

    [When("die App neu startet")]
    public void WhenRestart() => context.Restart();

    // ----- Dann -----

    [Then("wurde das Profil vollständig angewendet")]
    public void ThenApplied()
    {
        Result.Messages.ShouldBeEmpty();
        Result.Outcome.ShouldBe(ApplyOutcome.Applied);
    }

    [Then("wurde das Profil teilweise angewendet")]
    public void ThenPartial() => Result.Outcome.ShouldBe(ApplyOutcome.PartiallyApplied);

    [Then("wurde das Profil nicht angewendet")]
    public void ThenFailed() => Result.Outcome.ShouldBe(ApplyOutcome.Failed);

    [Then("die Meldung nennt {string}")]
    public void ThenMessage(string text) => Result.Messages.ShouldContain(m => m.Contains(text, StringComparison.Ordinal));

    [Then("ist {string} der Standard-Sound-Ausgang")]
    public void ThenDefaultAudio(string device) => context.Audio.GetDefaultOutput().ShouldNotBeNull().Name.ShouldBe(device);

    [Then("ist HDR bei {string} eingeschaltet")]
    public void ThenHdrOn(string monitor) => Monitor(monitor).Hdr.Enabled.ShouldBeTrue();

    [Then("ist HDR bei {string} ausgeschaltet")]
    public void ThenHdrOff(string monitor) => Monitor(monitor).Hdr.Enabled.ShouldBeFalse();

    [Then("hat {string} die Skalierung {int} %")]
    public void ThenScaling(string monitor, int percent)
    {
        var source = ProfileMonitors.SourceOf(context.Hardware, Monitor(monitor))!.Value;
        DpiScale.Describe(context.Hardware.GetDpiScale(source.Adapter, source.SourceId)!).Current.ShouldBe(percent);
    }

    [Then("hat {string} die NVIDIA-Farbe {string}")]
    public void ThenColor(string monitor, string color) =>
        context.Nvidia.Get(Monitor(monitor).GdiDeviceName!)!.ToString().ShouldBe(color);

    [Then("es gibt keinen offenen Rücksprung")]
    public void ThenNoPending() => context.Safety.LoadPending().ShouldBeNull();

    [Then("es gibt einen offenen Rücksprung")]
    public void ThenPending() => context.Safety.LoadPending().ShouldNotBeNull();

    [Then("die zuletzt bestätigte Konfiguration enthält nur {string}")]
    public void ThenLastConfirmed(string monitor) =>
        context.Safety.LoadLastConfirmed()!.Displays.Select(d => d.Monitor.Name).ShouldBe([monitor]);

    [Then("gibt es die Profile {string}")]
    public void ThenProfiles(string names) => context.Library.Profiles.Select(p => p.Name).ShouldBe(List(names));

    [Then("gibt es keine Profile")]
    public void ThenNoProfiles() => context.Library.Profiles.ShouldBeEmpty();

    [Then("das Profil {string} enthält {string} mit {int}x{int} bei {int} Hz als Hauptbildschirm")]
    public void ThenProfileHasPrimary(string name, string monitor, int width, int height, int hz)
    {
        var display = Profile(name).Displays.Single(d => d.Monitor.Name == monitor);
        display.Mode.ShouldBe(new DisplayMode(width, height, hz));
        display.IsPrimary.ShouldBeTrue();
    }

    [Then("das Profil {string} enthält für {string} die Skalierung {int} %")]
    public void ThenProfileScaling(string name, string monitor, int percent) =>
        Profile(name).Displays.Single(d => d.Monitor.Name == monitor).ScalePercent.ShouldBe(percent);

    [Then("das Profil {string} nutzt den Sound {string}")]
    public void ThenProfileAudio(string name, string device) => Profile(name).Audio!.Name.ShouldBe(device);

    [Then("ist das aktive Profil {string}")]
    public void ThenActive(string name) => ActiveProfile.Find(context.Library.Profiles, context.Inventory)!.Name.ShouldBe(name);

    [Then("wird das abgelehnt mit {string}")]
    public void ThenRejected(string text) => context.LastError.ShouldNotBeNull().ShouldContain(text);

    [Then("die Warnung nennt {string}")]
    public void ThenWarning(string text) => context.Library.LoadWarning.ShouldNotBeNull().ShouldContain(text);

    [Then("die beschädigte Datei liegt als Sicherung im Datenordner")]
    public void ThenBackupKept() =>
        context.FileSystem.Directory.GetFiles(ProfileContext.Paths.Root, "profiles.json.defekt-*").ShouldHaveSingleItem();

    [Then("der nächste freie Name für {string} ist {string}")]
    public void ThenUniqueName(string baseName, string expected) => context.Library.UniqueName(baseName).ShouldBe(expected);

    // ----- Helfer -----

    private async Task Revert()
    {
        var revert = Result.Revert ?? throw new InvalidOperationException("Es gibt nichts zurückzusetzen.");
        _ = await context.RunAsync(() => Applier.RevertAsync(revert)).ConfigureAwait(false);
    }

    private MonitorInfo Monitor(string name) => context.Inventory.FindByName(name) ?? throw new InvalidOperationException($"Bildschirm \"{name}\" fehlt.");

    private void Update(string name, string monitor, Func<ProfileDisplay, ProfileDisplay> change) =>
        context.Library.Save(ProfileMonitors.Update(Profile(name), context.Ref(monitor), change));

    private static bool OnOff(string state) => state switch
    {
        "an" => true,
        "aus" => false,
        _ => throw new ArgumentException($"\"{state}\" ist weder \"an\" noch \"aus\".", nameof(state)),
    };

    private static string[] List(string names) => names.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Parses the German display text, e.g. "YCbCr 4:2:0, 8 bit, Begrenzt".</summary>
    private static NvidiaColorSettings ParseColor(string text)
    {
        var parts = List(text);
        var format = Enum.GetValues<NvidiaColorFormat>().Single(f => f.ToDisplayName() == parts[0]);
        var bits = int.Parse(parts[1].Replace(" bit", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture);
        var range = Enum.GetValues<NvidiaDynamicRange>().Single(r => r.ToDisplayName() == parts[2]);
        return new NvidiaColorSettings(bits, range, format);
    }
}
