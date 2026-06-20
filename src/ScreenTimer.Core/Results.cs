namespace ScreenTimer.Core;

/// <summary>Outcome of advancing the engine clock while the session is active.</summary>
/// <param name="ShouldLock">
/// True when the screen-time budget has just been reached and the host should lock the
/// workstation (requirement #4). Raised once per budget.
/// </param>
/// <param name="UsedScreen">Screen time consumed so far against the current budget.</param>
/// <param name="Remaining">Time left before the limit is reached (never negative).</param>
/// <param name="RestJustCompleted">
/// True on the single tick where the current rest reaches the rest limit while still locked —
/// the trigger for the "your rest is over" email notification.
/// </param>
/// <param name="LockWarningImminent">
/// True on the single tick where the remaining budget first drops to the configured warning lead
/// (e.g. 1 minute left) — the trigger for the "screen locks soon" popup.
/// </param>
public readonly record struct TickResult(
    bool ShouldLock,
    TimeSpan UsedScreen,
    TimeSpan Remaining,
    bool RestJustCompleted = false,
    bool LockWarningImminent = false);

/// <summary>Outcome of the session being unlocked (the user returning from a rest).</summary>
/// <param name="BudgetReset">
/// True when the screen-time budget was reset to zero — either because the rest was long
/// enough (requirement #5) or because a new day began during the rest (daily reset).
/// </param>
/// <param name="ShowWarning">
/// True when the rest was too short and the budget was kept, so the host should warn the
/// user on login (requirement #6).
/// </param>
/// <param name="RestTaken">How long the rest actually lasted.</param>
public readonly record struct UnlockResult(bool BudgetReset, bool ShowWarning, TimeSpan RestTaken);
