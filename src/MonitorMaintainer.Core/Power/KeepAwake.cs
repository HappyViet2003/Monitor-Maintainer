using System.Globalization;
using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Power;

/// <summary>A choice in the "Bildschirm anlassen" menu; <see cref="Duration"/> <c>null</c> means until switched off.</summary>
public sealed record KeepAwakeOption(string Label, TimeSpan? Duration);

/// <summary>Raised when keep-awake starts or ends; <see cref="Expired"/> is true when the time ran out.</summary>
public sealed class KeepAwakeChangedEventArgs(bool expired) : EventArgs
{
    public bool Expired { get; } = expired;
}

/// <summary>
/// "Bildschirm anlassen": keeps the display on and the PC awake for a while or until switched off.
/// Not remembered across restarts. <see cref="Changed"/> may be raised on a timer thread.
/// </summary>
public sealed class KeepAwake(IKeepAwakeApi api, TimeProvider time) : IDisposable
{
    private readonly Lock _lock = new();
    private ITimer? _timer;
    private int _generation;

    public event EventHandler<KeepAwakeChangedEventArgs>? Changed;

    public static IReadOnlyList<KeepAwakeOption> Options { get; } =
    [
        new("30 Minuten", TimeSpan.FromMinutes(30)),
        new("1 Stunde", TimeSpan.FromHours(1)),
        new("2 Stunden", TimeSpan.FromHours(2)),
        new("4 Stunden", TimeSpan.FromHours(4)),
        new("Unbegrenzt", null),
    ];

    public bool IsActive { get; private set; }

    /// <summary>The chosen duration while active; <c>null</c> when unlimited or inactive.</summary>
    public TimeSpan? Duration { get; private set; }

    /// <summary>When keep-awake ends; <c>null</c> when unlimited or inactive.</summary>
    public DateTimeOffset? Until { get; private set; }

    /// <summary>Starts or replaces keep-awake; <paramref name="duration"/> <c>null</c> keeps it on until <see cref="Stop"/>.</summary>
    /// <exception cref="InvalidOperationException">Windows refused the request; nothing changed.</exception>
    public void Start(TimeSpan? duration)
    {
        if (duration is { } positive)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(positive, TimeSpan.Zero, nameof(duration));
        }

        lock (_lock)
        {
            api.Set(true);
            _timer?.Dispose();
            var generation = ++_generation;
            IsActive = true;
            Duration = duration;
            Until = duration is { } d ? time.GetUtcNow() + d : null;
            _timer = duration is { } due ? time.CreateTimer(_ => Expire(generation), null, due, Timeout.InfiniteTimeSpan) : null;
        }

        Changed?.Invoke(this, new KeepAwakeChangedEventArgs(expired: false));
    }

    /// <summary>Lets the display turn off again.</summary>
    /// <exception cref="InvalidOperationException">Windows refused to clear the request.</exception>
    public void Stop()
    {
        lock (_lock)
        {
            if (!IsActive)
            {
                return;
            }

            Reset();
            api.Set(false);
        }

        Changed?.Invoke(this, new KeepAwakeChangedEventArgs(expired: false));
    }

    /// <summary>True when <paramref name="option"/> is the running choice (for the menu check mark).</summary>
    public bool IsSelected(KeepAwakeOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        return IsActive && Duration == option.Duration;
    }

    /// <summary>"Bildschirm bleibt an bis 14:30", "… (unbegrenzt)" or <c>null</c> when inactive.</summary>
    public string? Describe()
    {
        if (!IsActive)
        {
            return null;
        }

        if (Until is not { } until)
        {
            return "Bildschirm bleibt an (unbegrenzt)";
        }

        var local = TimeZoneInfo.ConvertTime(until, time.LocalTimeZone);
        return string.Create(CultureInfo.InvariantCulture, $"Bildschirm bleibt an bis {local:HH:mm}");
    }

    public void Dispose()
    {
        lock (_lock)
        {
            var wasActive = IsActive;
            Reset();
            if (wasActive)
            {
                api.Set(false);
            }
        }
    }

    private void Expire(int generation)
    {
        lock (_lock)
        {
            if (generation != _generation)
            {
                return; // Replaced or stopped (Reset counts up) while the timer fired.
            }

            Reset();
            try
            {
                api.Set(false);
            }
            catch (InvalidOperationException)
            {
                // Runs on a timer thread; Windows drops the request with the process at the latest.
            }
        }

        Changed?.Invoke(this, new KeepAwakeChangedEventArgs(expired: true));
    }

    private void Reset()
    {
        _timer?.Dispose();
        _timer = null;
        _generation++;
        IsActive = false;
        Duration = null;
        Until = null;
    }
}
