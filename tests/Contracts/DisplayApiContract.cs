using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Contracts;

/// <summary>
/// Behaviour every implementation of the display API abstractions must share.
/// Runs against the simulation (CI) and against the real Windows adapters (locally),
/// so the simulation cannot silently drift away from reality.
/// </summary>
public abstract class DisplayApiContract
{
    protected abstract IDisplayConfigApi Config { get; }

    protected abstract IDisplayModeApi Modes { get; }

    /// <summary>Skips the test when no real display is available (e.g. CI runners).</summary>
    protected virtual void RequireActiveDisplay()
    {
    }

    [Fact]
    public void Active_paths_are_a_subset_of_all_paths()
    {
        RequireActiveDisplay();
        var all = Config.QueryPaths(activeOnly: false);
        var active = Config.QueryPaths(activeOnly: true);

        active.ShouldNotBeEmpty();
        active.ShouldAllBe(p => p.IsActive);
        foreach (var path in active)
        {
            all.ShouldContain(p => p.TargetAdapter == path.TargetAdapter && p.TargetId == path.TargetId && p.SourceId == path.SourceId);
        }
    }

    [Fact]
    public void Every_active_path_has_a_named_target_and_a_current_mode()
    {
        RequireActiveDisplay();
        foreach (var path in Config.QueryPaths(activeOnly: true))
        {
            var target = Config.GetTargetName(path.TargetAdapter, path.TargetId).ShouldNotBeNull();
            target.DevicePath.ShouldNotBeNullOrWhiteSpace();

            var gdi = Config.GetSourceGdiName(path.SourceAdapter, path.SourceId).ShouldNotBeNull();
            gdi.ShouldStartWith(@"\\.\DISPLAY");

            var mode = Modes.GetCurrentMode(gdi).ShouldNotBeNull();
            mode.Width.ShouldBeGreaterThan(0);
            mode.Height.ShouldBeGreaterThan(0);
        }
    }

    [Fact]
    public void Current_mode_is_among_the_supported_modes()
    {
        RequireActiveDisplay();
        foreach (var path in Config.QueryPaths(activeOnly: true))
        {
            var gdi = Config.GetSourceGdiName(path.SourceAdapter, path.SourceId)!;
            var current = Modes.GetCurrentMode(gdi)!;
            Modes.GetSupportedModes(gdi).ShouldContain(m =>
                m.Width == current.Width && m.Height == current.Height && m.RefreshHz == current.RefreshHz);
        }
    }

    [Fact]
    public void Capture_returns_a_non_empty_snapshot_without_changing_anything()
    {
        RequireActiveDisplay();
        var before = Config.QueryPaths(activeOnly: true);

        var snapshot = Config.CaptureConfig();

        snapshot.Format.ShouldNotBeNullOrWhiteSpace();
        snapshot.Data.ShouldNotBeEmpty();
        Config.QueryPaths(activeOnly: true).ShouldBe(before);
    }

    [Fact]
    public void Unknown_ids_return_null_instead_of_throwing()
    {
        var unknownAdapter = new AdapterId(0xDEAD, 0x7EAD);

        Config.GetTargetName(unknownAdapter, 999_999).ShouldBeNull();
        Config.GetSourceGdiName(unknownAdapter, 999_999).ShouldBeNull();
        Config.GetAdvancedColor(unknownAdapter, 999_999).ShouldBeNull();
        Modes.GetCurrentMode(@"\\.\DISPLAY99").ShouldBeNull();
        Modes.GetSupportedModes(@"\\.\DISPLAY99").ShouldBeEmpty();
    }
}
