using MonitorMaintainer.App.Services;

namespace MonitorMaintainer.App.Tests.Services;

public class ScreenFitTests
{
    private static readonly PixelRect Primary = new(0, 0, 2560, 1392);

    [Fact]
    public void Window_fully_on_the_monitor_stays_where_it_is()
    {
        ScreenFit.Place(new PixelRect(100, 200, 580, 500), Primary).ShouldBe((100, 200));
    }

    [Fact]
    public void Window_hanging_off_the_bottom_is_centred_again()
    {
        // Placed for the old layout: the button row would be below the screen edge.
        ScreenFit.Place(new PixelRect(1040, 1200, 1520, 1500), Primary).ShouldBe((1040, 546));
    }

    [Fact]
    public void Window_left_on_a_display_that_is_gone_moves_onto_the_work_area()
    {
        var secondary = new PixelRect(2560, 0, 4480, 1032);

        ScreenFit.Place(new PixelRect(-1500, 300, -1020, 600), secondary).ShouldBe((3280, 366));
    }

    [Fact]
    public void Window_bigger_than_the_work_area_is_pinned_to_its_top_left()
    {
        var small = new PixelRect(0, 0, 400, 200);

        ScreenFit.Place(new PixelRect(50, 50, 530, 350), small).ShouldBe((0, 0));
    }
}
