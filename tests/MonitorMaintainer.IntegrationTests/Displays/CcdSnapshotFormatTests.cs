using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Native.Displays;
using MonitorMaintainer.Native.Interop;

namespace MonitorMaintainer.IntegrationTests.Displays;

[Trait(TestCategories.Name, TestCategories.ReadOnly)]
public class CcdSnapshotFormatTests
{
    private static readonly CcdNative.PathInfo[] TwoPaths =
    [
        Path(sourceId: 0, targetId: 10, active: true),
        Path(sourceId: 1, targetId: 11, active: false),
    ];

    [Fact]
    public void Real_snapshot_survives_the_byte_roundtrip()
    {
        var config = new CcdDisplayConfigApi();
        NativeHardware.RequireActiveDisplay(config);

        var snapshot = config.CaptureConfig();
        var (paths, modes) = CcdDisplayConfigApi.Deserialize(snapshot);

        CcdDisplayConfigApi.Serialize(paths, modes).ShouldBe(snapshot.Data);
        paths.Length.ShouldBe(config.QueryPaths(activeOnly: true).Count);
        snapshot.Format.ShouldBe(CcdDisplayConfigApi.SnapshotFormat);
    }

    [Fact]
    public void Synthetic_arrays_survive_the_byte_roundtrip()
    {
        var modes = new CcdNative.ModeInfo[] { new() { InfoType = 1, Id = 7 } };

        var (paths, back) = CcdDisplayConfigApi.Deserialize(new RawDisplayConfig(CcdDisplayConfigApi.SnapshotFormat, CcdDisplayConfigApi.Serialize(TwoPaths, modes)));

        paths.ShouldBe(TwoPaths);
        back.Single().Id.ShouldBe(7u);
    }

    [Theory]
    [InlineData("simulation-v1", 80)]
    [InlineData("ccd-v1", 4)]
    [InlineData("ccd-v1", 81)]
    public void Foreign_or_damaged_snapshots_are_rejected(string format, int length)
    {
        var data = CcdDisplayConfigApi.Serialize(TwoPaths, []);
        Array.Resize(ref data, Math.Min(length, data.Length + 1));

        Should.Throw<ArgumentException>(() => CcdDisplayConfigApi.Deserialize(new RawDisplayConfig(format, data)));
    }

    [Fact]
    public void Snapshot_without_paths_is_rejected()
    {
        var empty = CcdDisplayConfigApi.Serialize([], []);

        Should.Throw<ArgumentException>(() => CcdDisplayConfigApi.Deserialize(new RawDisplayConfig(CcdDisplayConfigApi.SnapshotFormat, empty)));
        Should.Throw<ArgumentNullException>(() => CcdDisplayConfigApi.Deserialize(null!));
    }

    [Fact]
    public void Selected_paths_are_activated_without_fixed_modes()
    {
        var gpu = new AdapterId(1, 0);

        var selected = CcdDisplayConfigApi.SelectPaths(TwoPaths, [new PathSelection(gpu, 1, gpu, 11)]);

        var path = selected.Single();
        path.Flags.ShouldBe(CcdNative.PathActive);
        path.SourceInfo.ModeInfoIdx.ShouldBe(CcdNative.ModeIdxInvalid);
        path.TargetInfo.ModeInfoIdx.ShouldBe(CcdNative.ModeIdxInvalid);
        path.TargetInfo.Id.ShouldBe(11u);
    }

    [Fact]
    public void Unknown_or_empty_selections_are_rejected()
    {
        var gpu = new AdapterId(1, 0);

        Should.Throw<DisplayApiException>(() => CcdDisplayConfigApi.SelectPaths(TwoPaths, [])).ErrorCode.ShouldBe(87);
        Should.Throw<DisplayApiException>(() => CcdDisplayConfigApi.SelectPaths(TwoPaths, [new PathSelection(gpu, 0, gpu, 11)]));
        Should.Throw<DisplayApiException>(() => CcdDisplayConfigApi.SelectPaths(TwoPaths, [new PathSelection(new AdapterId(2, 0), 0, gpu, 10)]));
        Should.Throw<DisplayApiException>(() => CcdDisplayConfigApi.SelectPaths(TwoPaths, [new PathSelection(gpu, 0, new AdapterId(1, 1), 10)]));
    }

    [Fact]
    public void Arguments_are_checked()
    {
        Should.Throw<ArgumentNullException>(() => new CcdDisplayConfigApi().SetActivePaths(null!));
        Should.Throw<ArgumentNullException>(() => new GdiDisplayModeApi().ApplyModes(null!));
        Should.NotThrow(() => new GdiDisplayModeApi().ApplyModes([]));
    }

    private static CcdNative.PathInfo Path(uint sourceId, uint targetId, bool active) => new()
    {
        SourceInfo = new CcdNative.PathSourceInfo { AdapterId = new CcdNative.Luid { LowPart = 1 }, Id = sourceId, ModeInfoIdx = 0 },
        TargetInfo = new CcdNative.PathTargetInfo { AdapterId = new CcdNative.Luid { LowPart = 1 }, Id = targetId, ModeInfoIdx = 1, TargetAvailable = 1 },
        Flags = active ? CcdNative.PathActive : 0,
    };
}
