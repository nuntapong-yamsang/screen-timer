namespace ScreenTimer.Core;

/// <summary>
/// The complete, persistable set of user settings — the object the (future) settings UI edits and
/// the storage layer serializes. Defaults are chosen so a brand-new install is immediately usable
/// with sensible, healthy values (feature #4).
/// </summary>
public sealed record AppSettings
{
    /// <summary>Screen-time and rest durations (features #1, #2 of the original spec).</summary>
    public TimerSettings Timer { get; init; } = TimerSettings.Recommended;

    /// <summary>Manifesto library and current selection (features #1–#3 of this round).</summary>
    public ManifestoSettings Manifesto { get; init; } = ManifestoSettings.Default;

    /// <summary>Whether the app launches automatically at login (original spec #3).</summary>
    public bool AutoStartOnLogin { get; init; } = true;

    /// <summary>
    /// Master on/off switch. When false the timer is paused entirely — no screen time is counted, no
    /// warnings or locks fire — until the user re-enables it.
    /// </summary>
    public bool TimerEnabled { get; init; } = true;

    /// <summary>Meeting blocks during which the screen is never locked (no-lock windows).</summary>
    public MeetingSchedule Meetings { get; init; } = MeetingSchedule.Empty;

    /// <summary>SMTP settings for the "your rest is over" email notification.</summary>
    public EmailSettings Email { get; init; } = new();

    /// <summary>A ready-to-use default configuration for a fresh install.</summary>
    public static AppSettings Default { get; } = new();

    /// <summary>
    /// The text the host should display in the lock/warning popup (feature #2). Convenience
    /// accessor so the UI/adapter doesn't reach through the manifesto object.
    /// </summary>
    public string PopupMessage => Manifesto.Selected;

    /// <summary>Validates nested settings.</summary>
    public void Validate() => Timer.Validate();
}
