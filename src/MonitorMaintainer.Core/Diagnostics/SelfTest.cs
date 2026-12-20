using System.Globalization;
using System.Text;
using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Audio;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Diagnostics;

public enum SelfTestStatus
{
    Passed,
    Skipped,
    Failed,
}

public sealed record SelfTestCheck(string Name, SelfTestStatus Status, string Detail);

public sealed record SelfTestReport(IReadOnlyList<SelfTestCheck> Checks)
{
    public bool Passed => Checks.Count > 0 && Checks.All(c => c.Status != SelfTestStatus.Failed);

    public string Format()
    {
        var text = new StringBuilder();
        text.AppendLine("Selbsttest Monitor-Maintainer");
        foreach (var check in Checks)
        {
            var marker = check.Status switch
            {
                SelfTestStatus.Passed => "[OK]     ",
                SelfTestStatus.Skipped => "[--]     ",
                _ => "[FEHLER] ",
            };
            text.AppendLine(CultureInfo.CurrentCulture, $"  {marker}{check.Name}: {check.Detail}");
        }

        text.AppendLine(CultureInfo.CurrentCulture, $"Ergebnis: {(Passed ? "bestanden" : "nicht bestanden")} ({Count(SelfTestStatus.Passed)} bestanden, {Count(SelfTestStatus.Skipped)} übersprungen, {Count(SelfTestStatus.Failed)} fehlgeschlagen)");
        return text.ToString();
    }

    private int Count(SelfTestStatus status) => Checks.Count(c => c.Status == status);
}

/// <summary>
/// Checks the unofficial and driver APIs on the real PC (recommended after Windows or driver updates):
/// every function is switched once through the same steps the app uses (with read-back) and immediately restored.
/// The state is saved as pending revert first, so a crash in between is undone at the next app start.
/// </summary>
public sealed class SelfTest
{
    public const string Warning =
        "Der Selbsttest schaltet Skalierung, HDR, NVIDIA-Farbe und Sound kurz um und stellt alles sofort zurück. Bildschirme können kurz flackern.";

    private const string DisplaysCheck = "Bildschirme lesen";
    private const string ReapplyCheck = "Konfiguration erneut anwenden";
    private const string ScalingCheck = "Skalierung";
    private const string HdrCheck = "HDR";
    private const string ColorCheck = "NVIDIA-Farbe";
    private const string AudioCheck = "Sound";

    private readonly IDisplayConfigApi _config;
    private readonly IDisplayModeApi _modes;
    private readonly IDisplayExtrasApi _extras;
    private readonly INvidiaColorApi _nvidia;
    private readonly IAudioEndpointApi _audio;
    private readonly SafetyStore? _safety;
    private readonly TimeProvider _time;
    private readonly HdrStep _hdr;
    private readonly ScalingStep _scaling;
    private readonly NvidiaColorStep _color;
    private readonly AudioStep _audioStep;

    public SelfTest(
        IDisplayConfigApi config,
        IDisplayModeApi modes,
        IDisplayExtrasApi extras,
        INvidiaColorApi nvidia,
        IAudioEndpointApi audio,
        SafetyStore? safety = null,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(nvidia);
        ArgumentNullException.ThrowIfNull(audio);
        _config = config;
        _modes = modes;
        _extras = extras;
        _nvidia = nvidia;
        _audio = audio;
        _safety = safety;
        _time = time ?? TimeProvider.System;
        _hdr = new HdrStep(config, extras, _time);
        _scaling = new ScalingStep(config, extras);
        _color = new NvidiaColorStep(nvidia);
        _audioStep = new AudioStep(audio, _time, () => TimeSpan.FromSeconds(5));
    }

    public async Task<SelfTestReport> RunAsync(CancellationToken cancellationToken = default)
    {
        var checks = new List<SelfTestCheck>();
        var ownsPending = false;
        try
        {
            var inventory = Enumerate();
            checks.Add(Passed(DisplaysCheck, $"{inventory.Monitors.Count} erkannt, {inventory.Active.Count()} aktiv"));

            var current = new ProfileCapture(_config, _modes, [_hdr, _scaling, _color, _audioStep]).Capture("Selbsttest");
            if (_safety is not null && _safety.LoadPending() is null)
            {
                // An older unconfirmed change stays untouched; it is undone at the next app start.
                _safety.SavePending(new SafetySnapshot(_config.CaptureConfig(), current, _time.GetLocalNow()));
                ownsPending = true;
            }

            checks.Add(Reapply(inventory));
            inventory = Enumerate();
            checks.Add(await CheckScalingAsync(current, inventory, cancellationToken).ConfigureAwait(false));
            checks.Add(await CheckHdrAsync(current, inventory, cancellationToken).ConfigureAwait(false));
            checks.Add(await CheckColorAsync(current, inventory, cancellationToken).ConfigureAwait(false));
            checks.Add(await CheckAudioAsync(current, inventory, cancellationToken).ConfigureAwait(false));
        }
        catch (DisplayApiException ex)
        {
            checks.Add(Failed("Windows-Anzeige", ex.Message));
        }
        finally
        {
            if (ownsPending)
            {
                _safety!.ClearPending();
            }
        }

        return new SelfTestReport(checks);
    }

    private DisplayInventory Enumerate() => new DisplayEnumerator(_config, _modes).Enumerate();

    private SelfTestCheck Reapply(DisplayInventory before)
    {
        // The applier reads the result back itself and reports any difference as not (fully) applied.
        var result = new DisplaySetupApplier(_config, _modes).Apply(DisplaySetup.FromInventory(before));
        return result.Outcome == ApplyOutcome.Applied
            ? Passed(ReapplyCheck, "unverändert")
            : Failed(ReapplyCheck, string.Join(" ", result.Messages));
    }

    private async Task<SelfTestCheck> CheckScalingAsync(Profile current, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        foreach (var (display, monitor) in ProfileMonitors.Resolve(current, inventory))
        {
            if (display.ScalePercent is not { } percent
                || ProfileMonitors.SourceOf(_config, monitor) is not { } source
                || _extras.GetDpiScale(source.Adapter, source.SourceId) is not { } raw)
            {
                continue;
            }

            var allowed = DpiScale.Describe(raw).Allowed;
            var other = allowed.FirstOrDefault(p => p > percent, allowed.LastOrDefault(p => p < percent));
            if (other == 0)
            {
                return Skipped(ScalingCheck, $"„{monitor.Name}“ erlaubt nur {percent} %");
            }

            var changed = ProfileMonitors.Update(current, display.Monitor, d => d with { ScalePercent = other });
            return await ToggleAsync(ScalingCheck, _scaling, current, changed, inventory, $"„{monitor.Name}“ {percent} % → {other} % → {percent} %", cancellationToken).ConfigureAwait(false);
        }

        return Skipped(ScalingCheck, "Skalierung ist bei keinem Bildschirm lesbar");
    }

    private async Task<SelfTestCheck> CheckHdrAsync(Profile current, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        var target = ProfileMonitors.Resolve(current, inventory).FirstOrDefault(r => r.Display.Hdr is not null && r.Monitor.Hdr.Supported);
        if (target is null)
        {
            return Skipped(HdrCheck, "kein eingeschalteter Bildschirm mit HDR");
        }

        var enabled = target.Display.Hdr!.Value;
        var changed = ProfileMonitors.Update(current, target.Display.Monitor, d => d with { Hdr = !enabled });
        return await ToggleAsync(HdrCheck, _hdr, current, changed, inventory, $"„{target.Monitor.Name}“ {OnOff(enabled)} → {OnOff(!enabled)} → {OnOff(enabled)}", cancellationToken).ConfigureAwait(false);
    }

    private async Task<SelfTestCheck> CheckColorAsync(Profile current, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        if (!_nvidia.IsAvailable)
        {
            return Skipped(ColorCheck, "kein NVIDIA-Treiber gefunden");
        }

        var target = ProfileMonitors.Resolve(current, inventory).FirstOrDefault(r => r.Display.Color is not null);
        if (target is null)
        {
            return Skipped(ColorCheck, "kein Bildschirm an der NVIDIA-Grafikkarte");
        }

        var color = target.Display.Color!;
        var range = color.Range == NvidiaDynamicRange.Full ? NvidiaDynamicRange.Limited : NvidiaDynamicRange.Full;
        var wanted = new NvidiaColorSettings(color.BitsPerColor, range, color.Format);
        if (!_nvidia.IsSupported(target.Monitor.GdiDeviceName!, wanted))
        {
            return Skipped(ColorCheck, $"„{target.Monitor.Name}“ unterstützt {wanted} nicht");
        }

        var changed = ProfileMonitors.Update(current, target.Display.Monitor, d => d with { Color = wanted });
        return await ToggleAsync(ColorCheck, _color, current, changed, inventory, $"„{target.Monitor.Name}“ {color} → {wanted} → {color}", cancellationToken).ConfigureAwait(false);
    }

    private async Task<SelfTestCheck> CheckAudioAsync(Profile current, DisplayInventory inventory, CancellationToken cancellationToken)
    {
        if (current.Audio is not { } audio)
        {
            return Skipped(AudioCheck, "kein Standard-Sound-Ausgang");
        }

        var other = _audio.ListOutputs().FirstOrDefault(o => o.Id != audio.EndpointId);
        if (other is null)
        {
            return Skipped(AudioCheck, "nur ein Sound-Ausgang vorhanden");
        }

        var changed = current with { Audio = new AudioTarget(other.Id, other.Name) };
        return await ToggleAsync(AudioCheck, _audioStep, current, changed, inventory, $"{audio.Name} → {other.Name} → {audio.Name}", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Applies the changed profile with one step, then always restores the original with the same step.
    /// The restore gets a fresh inventory: steps such as HDR compare against the state they are given.
    /// </summary>
    private async Task<SelfTestCheck> ToggleAsync(
        string name,
        IProfileStep step,
        Profile original,
        Profile changed,
        DisplayInventory inventory,
        string description,
        CancellationToken cancellationToken)
    {
        var applied = await step.ApplyAsync(changed, inventory, cancellationToken).ConfigureAwait(false);
        var restored = await step.ApplyAsync(original, Enumerate(), cancellationToken).ConfigureAwait(false);
        if (restored.Count > 0)
        {
            return Failed(name, $"Zurücksetzen fehlgeschlagen: {string.Join(" ", restored)}");
        }

        return applied.Count == 0 ? Passed(name, description) : Failed(name, string.Join(" ", applied));
    }

    private static string OnOff(bool on) => on ? "an" : "aus";

    private static SelfTestCheck Passed(string name, string detail) => new(name, SelfTestStatus.Passed, detail);

    private static SelfTestCheck Skipped(string name, string detail) => new(name, SelfTestStatus.Skipped, detail);

    private static SelfTestCheck Failed(string name, string detail) => new(name, SelfTestStatus.Failed, detail);
}
