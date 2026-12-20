namespace MonitorMaintainer.Core.Abstractions;

/// <summary>An active sound output device.</summary>
public sealed record AudioEndpoint(string Id, string Name, bool IsActive = true);

/// <summary>Sound outputs (Core Audio on Windows).</summary>
public interface IAudioEndpointApi
{
    /// <summary>Output devices; with <paramref name="includeInactive"/> also unplugged ones Windows still knows (e.g. TV audio while the TV is off).</summary>
    IReadOnlyList<AudioEndpoint> ListOutputs(bool includeInactive = false);

    /// <summary>The current default output, or <c>null</c> when there is none.</summary>
    AudioEndpoint? GetDefaultOutput();

    /// <summary>Makes the device the default for all roles (console, multimedia, communication).</summary>
    /// <exception cref="AudioApiException">Windows refused the change.</exception>
    void SetDefaultOutput(string endpointId);
}

/// <summary>A sound API call failed.</summary>
public sealed class AudioApiException : Exception
{
    public AudioApiException()
    {
    }

    public AudioApiException(string message)
        : base(message)
    {
    }

    public AudioApiException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
