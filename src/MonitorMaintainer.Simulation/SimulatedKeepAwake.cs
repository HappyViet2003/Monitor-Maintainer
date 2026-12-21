using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Simulation;

/// <summary>Simulated power request: only remembers whether the display would be kept on.</summary>
public sealed class SimulatedKeepAwake : IKeepAwakeApi
{
    public bool IsSet { get; private set; }

    /// <summary>When set, <see cref="Set"/> fails with this message.</summary>
    public string? SetError { get; set; }

    public void Set(bool keepAwake)
    {
        if (SetError is not null)
        {
            throw new InvalidOperationException(SetError);
        }

        IsSet = keepAwake;
    }
}
