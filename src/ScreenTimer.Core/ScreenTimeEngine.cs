namespace ScreenTimer.Core;

/// <summary>
/// The OS-agnostic core of the screen-time app. It is a pure state machine: it never reads
/// the wall clock, locks the screen, or shows UI itself — callers pass the current time in and
/// act on the returned results. This keeps it deterministic and fully unit-testable, and lets the
/// same logic drive Windows today and macOS/Linux/cloud later (requirement #7).
///
/// <para>Typical host loop:</para>
/// <list type="bullet">
///   <item>call <see cref="Tick(System.DateTimeOffset, bool)"/> on a short interval while the app runs;</item>
///   <item>call <see cref="OnLocked"/> when the OS reports the session locked;</item>
///   <item>call <see cref="OnUnlocked"/> when the OS reports the session unlocked.</item>
/// </list>
/// After every call, persist <see cref="State"/> so progress survives restarts.
/// </summary>
public sealed class ScreenTimeEngine
{
    private readonly TimerSettings _settings;

    /// <summary>The live, persistable state. Snapshot/serialize this after each operation.</summary>
    public TimerState State { get; }

    /// <summary>Current settings (durations) the engine evaluates against.</summary>
    public TimerSettings Settings => _settings;

    /// <summary>
    /// Creates an engine, either fresh or restored from persisted <paramref name="state"/>.
    /// </summary>
    /// <param name="settings">Screen and rest limits.</param>
    /// <param name="now">The current time, supplied by the host.</param>
    /// <param name="state">
    /// Persisted state to resume from, or <c>null</c> to start a new budget for the day of
    /// <paramref name="now"/>.
    /// </param>
    public ScreenTimeEngine(TimerSettings settings, DateTimeOffset now, TimerState? state = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _settings = settings;

        State = state ?? new TimerState
        {
            Day = DateOnly.FromDateTime(now.DateTime),
            LastTick = now,
            Phase = SessionPhase.Active,
        };
    }

    /// <summary>Time remaining before the screen limit is reached (never negative).</summary>
    public TimeSpan Remaining =>
        State.UsedScreen >= _settings.ScreenLimit
            ? TimeSpan.Zero
            : _settings.ScreenLimit - State.UsedScreen;

    /// <summary>True once the screen-time budget has been fully consumed.</summary>
    public bool IsOverBudget => State.UsedScreen >= _settings.ScreenLimit;

    /// <summary>
    /// Advances the engine to <paramref name="now"/>. While the session is active this adds the
    /// elapsed time to the budget and reports whether the screen should now be locked.
    /// </summary>
    public TickResult Tick(DateTimeOffset now) => Tick(now, inMeeting: false);

    /// <summary>
    /// Advances the engine to <paramref name="now"/>, taking meeting state into account.
    /// While <paramref name="inMeeting"/> is true the screen-time budget is paused (no time is
    /// added) and the screen is never locked — so an online meeting is never interrupted. Any lock
    /// that was due is simply deferred until the meeting ends.
    /// </summary>
    public TickResult Tick(DateTimeOffset now, bool inMeeting)
    {
        ApplyDailyReset(now);

        if (State.Phase == SessionPhase.Active && !inMeeting)
            AccumulateActive(now);
        else if (State.Phase == SessionPhase.Resting)
            RecoverDuringRest(now);

        // Detect the moment the rest becomes long enough (requirement: notify when rest is over).
        bool restJustCompleted = DetectRestCompletion(now);

        State.LastTick = now;

        bool lockWarning = DetectLockWarning(inMeeting);

        bool shouldLock = false;
        if (State.Phase == SessionPhase.Active && !inMeeting && IsOverBudget && !State.LockRequested)
        {
            shouldLock = true;
            State.LockRequested = true;
        }

        return new TickResult(shouldLock, State.UsedScreen, Remaining, restJustCompleted, lockWarning);
    }

    /// <summary>
    /// Returns true exactly once when the remaining active budget first drops to within the
    /// configured warning lead (e.g. 1 minute left). The flag re-arms whenever the remaining budget
    /// climbs back above the lead (after a reset or recovery), so each approach to the limit warns once.
    /// </summary>
    private bool DetectLockWarning(bool inMeeting)
    {
        if (_settings.LockWarningLead <= TimeSpan.Zero)
            return false;

        if (State.Phase != SessionPhase.Active || inMeeting)
            return false;

        if (Remaining > _settings.LockWarningLead)
        {
            State.LockWarningNotified = false; // re-arm: comfortably under budget again
            return false;
        }

        // Now within the lead. Warn once, but only while there is still time left (not already locking).
        if (Remaining <= TimeSpan.Zero || State.LockWarningNotified)
            return false;

        State.LockWarningNotified = true;
        return true;
    }

    /// <summary>
    /// Returns true exactly once, on the first tick where the current rest has reached the rest
    /// limit while the session is still locked. Drives the "your rest is over" email.
    /// </summary>
    private bool DetectRestCompletion(DateTimeOffset now)
    {
        if (State.Phase != SessionPhase.Resting || State.RestCompleteNotified || State.RestStartedAt is not { } start)
            return false;

        if (now - start < _settings.RestLimit)
            return false;

        State.RestCompleteNotified = true;
        return true;
    }

    /// <summary>
    /// Advances the clock without accumulating screen time or recovering — used while the timer is
    /// disabled, so the paused period is never billed against (or credited to) the budget. Still
    /// applies the daily reset.
    /// </summary>
    public void Idle(DateTimeOffset now)
    {
        ApplyDailyReset(now);
        State.LastTick = now;
    }

    /// <summary>
    /// Records that the session has been locked. Captures any active time accrued since the last
    /// tick, then enters the resting phase. Calling this while already resting is a no-op.
    /// </summary>
    public void OnLocked(DateTimeOffset now)
    {
        ApplyDailyReset(now);

        if (State.Phase == SessionPhase.Resting)
        {
            State.LastTick = now;
            return;
        }

        AccumulateActive(now);
        State.Phase = SessionPhase.Resting;
        State.RestStartedAt = now;
        State.RestCompleteNotified = false;
        State.LastTick = now;
    }

    /// <summary>
    /// Records that the session has been unlocked (the user returned). The budget has been
    /// recovering throughout the rest (see <see cref="RecoverDuringRest"/>); this settles the final
    /// slice and reports the outcome: a full rest (≥ rest limit) guarantees a reset (requirement #5),
    /// while a shorter rest leaves the partially-recovered budget and warns if any remains
    /// (requirement #6). A new day starting during the rest always resets. A no-op when already active.
    /// </summary>
    public UnlockResult OnUnlocked(DateTimeOffset now)
    {
        bool wasResting = State.Phase == SessionPhase.Resting;
        TimeSpan restTaken = wasResting && State.RestStartedAt is { } start
            ? Max(TimeSpan.Zero, now - start)
            : TimeSpan.Zero;

        if (wasResting)
            RecoverDuringRest(now); // settle recovery up to the unlock moment

        State.Phase = SessionPhase.Active;
        State.RestStartedAt = null;
        State.RestCompleteNotified = false;
        State.LastTick = now;

        // A new calendar day always wins: the budget is fresh regardless of rest length.
        if (ApplyDailyReset(now))
            return new UnlockResult(BudgetReset: true, ShowWarning: false, restTaken);

        if (!wasResting)
            return new UnlockResult(BudgetReset: false, ShowWarning: false, restTaken);

        if (restTaken >= _settings.RestLimit)
        {
            ResetBudget(); // a full rest always lands at exactly zero
            return new UnlockResult(BudgetReset: true, ShowWarning: false, restTaken);
        }

        // Rest too short: the budget is only partially recovered. Warn if any remains.
        bool warn = State.UsedScreen > TimeSpan.Zero;
        return new UnlockResult(BudgetReset: false, ShowWarning: warn, restTaken);
    }

    /// <summary>
    /// Drains the screen-time budget while the session is locked. The budget recovers at
    /// <c>ScreenLimit / RestLimit</c> (e.g. 60/10 = 6 minutes of budget per minute locked), so a
    /// full rest of <see cref="TimerSettings.RestLimit"/> fully recovers a full
    /// <see cref="TimerSettings.ScreenLimit"/>, and a shorter rest recovers proportionally. Once the
    /// budget drops back below the limit, a future lock is allowed to fire again.
    /// </summary>
    private void RecoverDuringRest(DateTimeOffset now)
    {
        TimeSpan delta = now - State.LastTick;
        if (delta <= TimeSpan.Zero)
            return;

        if (delta > _settings.MaxActiveGap)
            delta = _settings.MaxActiveGap;

        double rate = (double)_settings.ScreenLimit.Ticks / _settings.RestLimit.Ticks;
        State.UsedScreen -= TimeSpan.FromTicks((long)(delta.Ticks * rate));
        if (State.UsedScreen < TimeSpan.Zero)
            State.UsedScreen = TimeSpan.Zero;

        if (!IsOverBudget)
            State.LockRequested = false;
    }

    /// <summary>Adds the active time elapsed since the last tick, clamped by <see cref="TimerSettings.MaxActiveGap"/>.</summary>
    private void AccumulateActive(DateTimeOffset now)
    {
        TimeSpan delta = now - State.LastTick;
        if (delta <= TimeSpan.Zero)
            return;

        if (delta > _settings.MaxActiveGap)
            delta = _settings.MaxActiveGap;

        State.UsedScreen += delta;
    }

    /// <summary>Resets the budget to zero if <paramref name="now"/> falls on a new calendar day.</summary>
    /// <returns>True if a reset happened.</returns>
    private bool ApplyDailyReset(DateTimeOffset now)
    {
        DateOnly today = DateOnly.FromDateTime(now.DateTime);
        if (today == State.Day)
            return false;

        State.Day = today;
        ResetBudget();
        // Discard the gap that crossed midnight: the new day starts fresh from `now`, so the
        // un-accounted time before the rollover is never billed against the new budget.
        State.LastTick = now;
        return true;
    }

    private void ResetBudget()
    {
        State.UsedScreen = TimeSpan.Zero;
        State.LockRequested = false;
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a >= b ? a : b;
}
