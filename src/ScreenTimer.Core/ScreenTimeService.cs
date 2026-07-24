namespace ScreenTimer.Core;

/// <summary>A snapshot of the current screen-time situation, for display in the UI.</summary>
/// <param name="Phase">Whether the user is active or resting.</param>
/// <param name="Used">Screen time consumed against the current budget.</param>
/// <param name="Remaining">Time left before the screen locks.</param>
/// <param name="IsOverBudget">True once the budget is fully consumed.</param>
/// <param name="InMeeting">True when a meeting block is currently active (budget paused, no lock).</param>
/// <param name="Enabled">False when the timer has been switched off by the user.</param>
public readonly record struct ScreenTimeStatus(
    SessionPhase Phase, TimeSpan Used, TimeSpan Remaining, bool IsOverBudget, bool InMeeting, bool Enabled);

/// <summary>
/// Orchestrates the whole runtime: it drives the <see cref="ScreenTimeEngine"/> from a clock and the
/// OS session events, persists state after every change, performs the actual lock, and raises events
/// the UI listens to (status updates and the manifesto/warning popups). It has no UI or OS
/// dependencies of its own — everything comes through interfaces — so it is fully unit-testable.
/// </summary>
public sealed class ScreenTimeService : IDisposable
{
    private readonly IScreenController _controller;
    private readonly IClock _clock;
    private readonly IStateStore _stateStore;

    private AppSettings _settings;
    private ScreenTimeEngine _engine;
    private bool _started;

    /// <summary>Raised after every poll/session change with the latest status (for the UI).</summary>
    public event Action<ScreenTimeStatus>? StatusChanged;

    /// <summary>
    /// Raised when the screen-time limit is reached (requirement #4). Instead of locking
    /// immediately, the host shows the manifesto popup with "Lock &amp; take a break" / "Continue
    /// working" choices. Carries the selected manifesto. Fires once per budget run. The host calls
    /// <see cref="Lock"/> if the user chooses to take the break.
    /// </summary>
    public event Action<string>? LockPrompt;

    /// <summary>
    /// Raised when the user returns after too short a rest (requirement #6). Carries the manifesto
    /// for the warning popup (feature #2).
    /// </summary>
    public event Action<string>? RestWarning;

    /// <summary>Raised when the budget resets after an adequate rest (requirement #5).</summary>
    public event Action? Rested;

    /// <summary>
    /// Raised when the service changes its own settings (currently: pruning expired one-off
    /// meetings). The host should persist the supplied settings.
    /// </summary>
    public event Action<AppSettings>? SettingsChanged;

    /// <summary>
    /// Raised once when the screen is about to lock (the remaining budget reached the warning lead,
    /// e.g. 1 minute). Carries the time remaining so the host can show a "locking soon" popup.
    /// </summary>
    public event Action<TimeSpan>? LockWarning;

    /// <summary>
    /// Raised once when the current rest reaches the rest limit while still locked — the host sends
    /// the "your rest is over" email in response.
    /// </summary>
    public event Action? RestCompleted;

    public ScreenTimeService(
        AppSettings settings,
        IScreenController controller,
        IClock clock,
        IStateStore stateStore)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _settings = settings;
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));

        _engine = new ScreenTimeEngine(settings.Timer, _clock.Now, _stateStore.Load());
    }

    /// <summary>Current status snapshot.</summary>
    public ScreenTimeStatus Status => new(
        _engine.State.Phase, _engine.State.UsedScreen, _engine.Remaining, _engine.IsOverBudget,
        _settings.TimerEnabled && _settings.Meetings.IsActiveAt(_clock.Now),
        _settings.TimerEnabled);

    /// <summary>Whether the timer is currently enabled.</summary>
    public bool IsEnabled => _settings.TimerEnabled;

    /// <summary>Begins listening to OS session events. Call once at startup.</summary>
    public void Start()
    {
        if (_started)
            return;
        _controller.SessionLocked += OnSessionLocked;
        _controller.SessionUnlocked += OnSessionUnlocked;
        _started = true;
        RaiseStatus();
    }

    /// <summary>
    /// Advances the engine to "now" and locks the screen if the budget has just been reached.
    /// The host calls this on a short interval (e.g. once per second).
    /// </summary>
    public void Poll()
    {
        DateTimeOffset now = _clock.Now;

        // When the timer is switched off, advance time without counting it and do nothing else.
        if (!_settings.TimerEnabled)
        {
            _engine.Idle(now);
            _stateStore.Save(_engine.State);
            RaiseStatus();
            return;
        }

        // Drop one-off meetings that have ended, and let the host persist the change.
        MeetingSchedule pruned = _settings.Meetings.Prune(now);
        if (!ReferenceEquals(pruned, _settings.Meetings))
        {
            _settings = _settings with { Meetings = pruned };
            SettingsChanged?.Invoke(_settings);
        }

        bool inMeeting = _settings.Meetings.IsActiveAt(now);

        TickResult result = _engine.Tick(now, inMeeting);
        _stateStore.Save(_engine.State);

        if (result.LockWarningImminent)
            LockWarning?.Invoke(result.Remaining);

        if (result.ShouldLock)
            LockPrompt?.Invoke(_settings.PopupMessage);

        if (result.RestJustCompleted)
            RestCompleted?.Invoke();

        RaiseStatus();
    }

    /// <summary>
    /// Locks the workstation now. The host calls this when the user chooses to take the break from
    /// the lock prompt. The resulting OS lock event drives the rest/recovery phase.
    /// </summary>
    public void Lock() => _controller.Lock();

    /// <summary>
    /// Turns the timer on or off. While off, nothing is counted, warned, or locked. Re-enabling
    /// resumes from the current budget without billing the paused period. Persisted via
    /// <see cref="SettingsChanged"/>.
    /// </summary>
    public void SetEnabled(bool enabled)
    {
        if (_settings.TimerEnabled == enabled)
            return;

        _settings = _settings with { TimerEnabled = enabled };
        _engine.Idle(_clock.Now); // reset the tick baseline so the paused gap isn't counted
        SettingsChanged?.Invoke(_settings);
        RaiseStatus();
    }

    /// <summary>
    /// Replaces the current settings (e.g. after the user edits durations or the manifesto). The
    /// in-progress budget is preserved — only the limits the engine evaluates against change.
    /// </summary>
    public void UpdateSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _settings = settings;
        _engine = new ScreenTimeEngine(settings.Timer, _clock.Now, _engine.State);
        _stateStore.Save(_engine.State);
        RaiseStatus();
    }

    /// <summary>The active settings.</summary>
    public AppSettings Settings => _settings;

    private void OnSessionLocked(object? sender, EventArgs e)
    {
        _engine.OnLocked(_clock.Now);
        _stateStore.Save(_engine.State);
        RaiseStatus();
    }

    private void OnSessionUnlocked(object? sender, EventArgs e)
    {
        UnlockResult result = _engine.OnUnlocked(_clock.Now);
        _stateStore.Save(_engine.State);

        if (result.ShowWarning)
            RestWarning?.Invoke(_settings.PopupMessage);
        else if (result.BudgetReset)
            Rested?.Invoke();

        RaiseStatus();
    }

    private void RaiseStatus() => StatusChanged?.Invoke(Status);

    public void Dispose()
    {
        if (!_started)
            return;
        _controller.SessionLocked -= OnSessionLocked;
        _controller.SessionUnlocked -= OnSessionUnlocked;
        _started = false;
    }
}
