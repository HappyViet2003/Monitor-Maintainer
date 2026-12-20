using System.Reflection;
using MonitorMaintainer.Core.Diagnostics;

namespace MonitorMaintainer.Simulation;

/// <summary>Sanitized hardware recordings shipped with the simulation.</summary>
public static class HardwareFixtures
{
    /// <summary>RTX 2080 with AOC Q27G2SG4 (DP), LG UltraGear (DP) and an inactive LG TV (HDMI).</summary>
    public const string Rtx2080AocLgTv = "rtx2080-aoc-lg-tv";

    public static IReadOnlyList<string> Names { get; } = [Rtx2080AocLgTv];

    /// <exception cref="ArgumentException">No fixture with that name exists.</exception>
    public static HardwareFixture Load(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var assembly = typeof(HardwareFixtures).Assembly;
        var resource = $"MonitorMaintainer.Simulation.Fixtures.{name}.json";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new ArgumentException($"Unbekannte Hardware-Aufnahme \"{name}\".", nameof(name));
        using var reader = new StreamReader(stream);
        return HardwareFixture.FromJson(reader.ReadToEnd());
    }

    public static SimulatedDisplayHardware CreateHardware(string name = Rtx2080AocLgTv) => new(Load(name));
}
