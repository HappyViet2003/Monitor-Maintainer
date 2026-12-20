using System.Text.Json;
using System.Text.Json.Serialization;
using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Diagnostics;

/// <summary>
/// Recorded raw answers of the Windows display APIs. Used to replay real hardware in the
/// simulation (specs, E2E, <c>--simulate</c>) and exported via <c>--export</c>.
/// </summary>
public sealed record HardwareFixture(
    int SchemaVersion,
    string? Notes,
    IReadOnlyList<RawDisplayPath> Paths,
    IReadOnlyList<FixtureTarget> Targets,
    IReadOnlyList<FixtureSource> Sources,
    IReadOnlyList<FixtureMonitorModes> InactiveMonitorModes)
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <exception cref="InvalidDataException">The JSON is not a valid fixture.</exception>
    public static HardwareFixture FromJson(string json)
    {
        HardwareFixture? fixture;
        try
        {
            fixture = JsonSerializer.Deserialize<HardwareFixture>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Die Hardware-Aufnahme ist kein gültiges JSON.", ex);
        }

        if (fixture is null || fixture.Paths is null || fixture.Targets is null || fixture.Sources is null)
        {
            throw new InvalidDataException("Die Hardware-Aufnahme ist unvollständig.");
        }

        if (fixture.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Unbekannte Version der Hardware-Aufnahme: {fixture.SchemaVersion}.");
        }

        return fixture with { InactiveMonitorModes = fixture.InactiveMonitorModes ?? [] };
    }
}

/// <summary>Recorded target (monitor) answers.</summary>
public sealed record FixtureTarget(AdapterId Adapter, uint TargetId, RawTargetName? Name, RawAdvancedColor? AdvancedColor);

/// <summary>Recorded source (GDI device) answers.</summary>
public sealed record FixtureSource(
    AdapterId Adapter,
    uint SourceId,
    string? GdiDeviceName,
    RawDisplayMode? CurrentMode,
    IReadOnlyList<RawDisplayMode> SupportedModes);

/// <summary>Modes of a monitor that is currently switched off (known from an earlier session).</summary>
public sealed record FixtureMonitorModes(string DevicePath, IReadOnlyList<RawDisplayMode> SupportedModes);
