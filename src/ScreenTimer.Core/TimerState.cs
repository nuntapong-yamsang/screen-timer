namespace ScreenTimer.Core;

/// <summary>Whether the user is currently at the screen or resting (session locked).</summary>
public enum SessionPhase
{
    /// <summary>Session is unlocked; screen time accumulates.</summary>
    Active,

    /// <summary>Session is locked; the user is resting away from the screen.</summary>
    Resting,
}

/// <summary>
/// The full persistable state of the engine. This is a plain mutable POCO so it can be
/// serialized to local storage (SQLite/JSON) after every operation and restored on launch,
/// which is what lets an unfinished budget survive a reboot (requirement #6).
/// </summary>
public sealed class TimerState
{
    /// <summary>Screen time consumed so far against the current budget.</summary>
    public TimeSpan UsedScreen { get; set; }

    /// <summary>Current phase of the session.</summary>
    public SessionPhase Phase { get; set; } = SessionPhase.Active;

    /// <summary>The calendar day the budget belongs to; used for the daily reset.</summary>
    public DateOnly Day { get; set; }

    /// <summary>Timestamp of the last processed operation; used to measure elapsed active time.</summary>
    public DateTimeOffset LastTick { get; set; }

    /// <summary>When the current rest started, or <c>null</c> when the session is active.</summary>
    public DateTimeOffset? RestStartedAt { get; set; }

    /// <summary>
    /// True once a lock has been requested for the current budget. Prevents repeated lock
    /// requests: after the user dismisses an insufficient rest and keeps working
    /// (the "warn only" decision), the engine does not lock them again until the budget resets.
    /// </summary>
    public bool LockRequested { get; set; }

    /// <summary>
    /// True once the "rest is over" notification has fired for the current rest, so it is sent at
    /// most once per rest. Reset when a new rest starts or the session unlocks.
    /// </summary>
    public bool RestCompleteNotified { get; set; }

    /// <summary>
    /// True once the "screen locks soon" warning has fired for the current budget run, so it shows
    /// at most once. Cleared whenever the remaining budget rises back above the warning lead.
    /// </summary>
    public bool LockWarningNotified { get; set; }

    /// <summary>Creates a deep copy (useful for tests and snapshots).</summary>
    public TimerState Clone() => new()
    {
        UsedScreen = UsedScreen,
        Phase = Phase,
        Day = Day,
        LastTick = LastTick,
        RestStartedAt = RestStartedAt,
        LockRequested = LockRequested,
        RestCompleteNotified = RestCompleteNotified,
        LockWarningNotified = LockWarningNotified,
    };
}
