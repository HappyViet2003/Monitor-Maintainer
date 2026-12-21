using MonitorMaintainer.Core.Profiles;

namespace MonitorMaintainer.Core.Tests.Profiles;

public class ProfileLayoutTests
{
    private static readonly LayoutRect Aoc = new(0, 0, 2560, 1440);
    private static readonly LayoutRect LgRight = new(2560, 0, 1920, 1080);

    [Fact]
    public void Rect_edges_overlap_and_touch()
    {
        Aoc.Right.ShouldBe(2560);
        Aoc.Bottom.ShouldBe(1440);
        Aoc.Overlaps(LgRight).ShouldBeFalse();
        Aoc.Touches(LgRight).ShouldBeTrue();
        Aoc.Overlaps(LgRight with { X = 2000 }).ShouldBeTrue();
        Aoc.Touches(LgRight with { X = 2600 }).ShouldBeFalse();
        Aoc.Touches(new LayoutRect(2560, 1440, 100, 100)).ShouldBeTrue(); // corner
    }

    [Fact]
    public void Snaps_to_the_closest_edge_within_the_threshold()
    {
        var snapped = ProfileLayout.Snap(new LayoutRect(2600, 30, 1920, 1080), [Aoc], 100);

        snapped.ShouldBe(new LayoutRect(2560, 0, 1920, 1080));
    }

    [Fact]
    public void Snaps_right_and_bottom_edges_too()
    {
        // Right edge of the moving rect lines up with the left edge of the AOC, bottom with its bottom.
        ProfileLayout.Snap(new LayoutRect(-1950, 380, 1920, 1080), [Aoc], 50).ShouldBe(new LayoutRect(-1920, 360, 1920, 1080));
    }

    [Fact]
    public void Stays_put_when_nothing_is_near()
    {
        var far = new LayoutRect(5000, 3000, 100, 100);

        ProfileLayout.Snap(far, [Aoc], 50).ShouldBe(far);
        ProfileLayout.Snap(far, [], 50).ShouldBe(far);
        Should.Throw<ArgumentNullException>(() => ProfileLayout.Snap(far, null!, 50));
    }

    [Fact]
    public void Arranges_monitors_side_by_side()
    {
        ProfileLayout.ArrangeInRow([Aoc with { Y = 500 }, LgRight with { X = 9000 }])
            .ShouldBe([Aoc, LgRight]);
        Should.Throw<ArgumentNullException>(() => ProfileLayout.ArrangeInRow(null!));
    }

    [Fact]
    public void Accepts_connected_layouts()
    {
        ProfileLayout.Validate([("AOC", Aoc)]).ShouldBeEmpty();
        ProfileLayout.Validate([("AOC", Aoc), ("LG", LgRight), ("TV", new LayoutRect(2560, 1080, 3840, 2160))]).ShouldBeEmpty();
        ProfileLayout.Validate([]).ShouldBeEmpty();
    }

    [Fact]
    public void Reports_overlapping_and_detached_monitors()
    {
        ProfileLayout.Validate([("AOC", Aoc), ("LG", LgRight with { X = 2000 })]).ShouldBe(["„AOC“ und „LG“ überlappen sich."]);
        ProfileLayout.Validate([("AOC", Aoc), ("LG", LgRight with { X = 3000 })]).ShouldBe(["„LG“ berührt keinen anderen Bildschirm."]);
        Should.Throw<ArgumentNullException>(() => ProfileLayout.Validate(null!));
    }

    [Fact]
    public void Fits_the_layout_into_the_preview_area()
    {
        // 4480 x 1440 desktop into 620 x 230 with 12 px margin: the width limits (596 / 4480).
        var fit = ProfileLayout.Fit([Aoc, LgRight], 620, 230, 12, 1);

        fit.Scale.ShouldBe(596d / 4480, 1e-9);
        fit.OriginX.ShouldBe(0);
        fit.OriginY.ShouldBe(0);
    }

    [Fact]
    public void Fit_starts_at_the_top_left_corner_and_caps_the_scale()
    {
        ProfileLayout.Fit([new LayoutRect(-1920, -200, 1920, 1080), Aoc], 620, 230, 12, 0.01).ShouldBe(new LayoutFit(0.01, -1920, -200));
        ProfileLayout.Fit([], 620, 230, 12, 0.08).ShouldBe(new LayoutFit(0.08, 0, 0));
        Should.Throw<ArgumentNullException>(() => ProfileLayout.Fit(null!, 620, 230, 12, 0.08));
    }
}
