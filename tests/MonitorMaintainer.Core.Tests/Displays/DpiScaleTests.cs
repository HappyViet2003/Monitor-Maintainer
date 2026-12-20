using MonitorMaintainer.Core.Abstractions;
using MonitorMaintainer.Core.Displays;

namespace MonitorMaintainer.Core.Tests.Displays;

public class DpiScaleTests
{
    [Fact]
    public void Describes_recommended_current_and_range_in_percent()
    {
        var info = DpiScale.Describe(new RawDpiScale(-2, 1, 5));

        info.ShouldBe(new DpiScaleInfo(Recommended: 150, Current: 175, Minimum: 100, Maximum: 300));
        info.Allowed.ShouldBe([100, 125, 150, 175, 200, 225, 250, 300]);
    }

    [Fact]
    public void Current_value_outside_the_range_is_clamped()
    {
        DpiScale.Describe(new RawDpiScale(0, -3, 1)).Current.ShouldBe(100);
        DpiScale.Describe(new RawDpiScale(0, 9, 1)).Current.ShouldBe(125);
        DpiScale.Describe(new RawDpiScale(-20, 0, 40)).ShouldBe(new DpiScaleInfo(500, 500, 100, 500));
    }

    [Theory]
    [InlineData(100, -1)]
    [InlineData(125, 0)]
    [InlineData(175, 2)]
    public void Converts_allowed_percent_values_to_relative_steps(int percent, int relative) =>
        DpiScale.ToRelative(percent, new RawDpiScale(-1, 0, 2)).ShouldBe(relative);

    [Theory]
    [InlineData(200)]
    [InlineData(110)]
    public void Refuses_values_outside_the_range_or_the_table(int percent) =>
        DpiScale.ToRelative(percent, new RawDpiScale(-1, 0, 2)).ShouldBeNull();

    [Fact]
    public void Requires_values()
    {
        Should.Throw<ArgumentNullException>(() => DpiScale.Describe(null!));
        Should.Throw<ArgumentNullException>(() => DpiScale.ToRelative(100, null!));
    }
}
