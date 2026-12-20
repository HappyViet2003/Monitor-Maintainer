using System.IO.Abstractions.TestingHelpers;
using MonitorMaintainer.Core.Displays;
using MonitorMaintainer.Core.Infrastructure;
using MonitorMaintainer.Core.Tests.Support;

namespace MonitorMaintainer.Core.Tests.Displays;

public class ModeCacheTests
{
    private static readonly AppPaths Paths = new(@"C:\mm");
    private readonly MockFileSystem _fs = new();
    private readonly Sim _sim = new();

    [Fact]
    public void Remembers_the_modes_of_the_tv_after_it_was_switched_off()
    {
        var tvOff = _sim.Monitor("LG TV SSCR2");
        var cache = new ModeCache(Paths, _fs);
        cache.Get(tvOff).ShouldBeNull();

        _sim.SwitchToTv();
        var live = _sim.Monitor("LG TV SSCR2").SupportedModes;
        cache.Update(_sim.Inventory).ShouldBeTrue();
        cache.Update(_sim.Inventory).ShouldBeFalse();
        cache.Save();

        var reloaded = new ModeCache(Paths, _fs);
        reloaded.Load();
        reloaded.Get(tvOff).ShouldBe(live);
    }

    [Fact]
    public void Live_modes_win_over_remembered_ones()
    {
        var aoc = _sim.Monitor("Q27G2SG4");

        new ModeCache(Paths, _fs).Get(aoc).ShouldBe(aoc.SupportedModes);
    }

    [Fact]
    public void Missing_or_damaged_cache_starts_empty()
    {
        var cache = new ModeCache(Paths, _fs);
        cache.Load();
        cache.Get(_sim.Monitor("LG TV SSCR2")).ShouldBeNull();

        _fs.AddFile(Paths.ModesCacheFile, new MockFileData("[ kaputt"));
        cache.Load();
        cache.Get(_sim.Monitor("LG TV SSCR2")).ShouldBeNull();
    }

    [Fact]
    public void Standard_modes_cover_common_tv_and_monitor_modes()
    {
        ModeCache.StandardModes.ShouldContain(new DisplayMode(3840, 2160, 120));
        ModeCache.StandardModes.ShouldContain(new DisplayMode(1920, 1080, 60));
    }

    [Fact]
    public void Requires_arguments()
    {
        var cache = new ModeCache(Paths, _fs);
        Should.Throw<ArgumentNullException>(() => cache.Update(null!));
        Should.Throw<ArgumentNullException>(() => cache.Get(null!));
    }
}
