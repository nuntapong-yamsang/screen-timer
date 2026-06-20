namespace ScreenTimer.Core;

/// <summary>
/// User-configurable settings for the screen-time engine. Immutable; create a new
/// instance to change settings (the engine reads them on every operation).
/// </summary>
public sealed record TimerSettings
{
    /// <summary>
    /// How long the screen may be used before the engine asks for a lock (requirement #1).
    /// </summary>
    public required TimeSpan ScreenLimit { get; init; }

    /// <summary>
    /// How long a rest (locked session) must last to reset the screen-time budget (requirement #2).
    /// </summary>
    public required TimeSpan RestLimit { get; init; }

    /// <summary>
    /// Safety clamp for a single active tick. If the engine has not ticked for longer than this
    /// (e.g. the app was suspended or closed while the session was unlocked), only this much time
    /// is counted as screen time, so downtime is never billed against the budget.
    /// </summary>
    public TimeSpan MaxActiveGap { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long before the screen locks to show the "locking soon" warning. Default is 1 minute;
    /// set to <see cref="TimeSpan.Zero"/> to disable the pre-lock warning.
    /// </summary>
    public TimeSpan LockWarningLead { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Best-practice defaults for digital well-being (feature #4): 60 minutes of screen time
    /// followed by a 10-minute screen-free rest — the commonly recommended "short break every
    /// hour" guidance. (Other well-known cadences: the 52/17 rule for sustained focus, and the
    /// 20-20-20 rule for eye micro-breaks; both can be offered as presets later.)
    /// </summary>
    public static TimerSettings Recommended { get; } = new()
    {
        ScreenLimit = TimeSpan.FromMinutes(60),
        RestLimit = TimeSpan.FromMinutes(10),
    };

    /// <summary>Validates that the configured durations are usable.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A duration is zero or negative.</exception>
    public void Validate()
    {
        if (ScreenLimit <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(ScreenLimit), ScreenLimit, "Screen limit must be positive.");
        if (RestLimit <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(RestLimit), RestLimit, "Rest limit must be positive.");
        if (MaxActiveGap <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(MaxActiveGap), MaxActiveGap, "Max active gap must be positive.");
        if (LockWarningLead < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(LockWarningLead), LockWarningLead, "Lock warning lead cannot be negative.");
    }
}
