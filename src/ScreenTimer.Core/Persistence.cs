namespace ScreenTimer.Core;

/// <summary>Loads and saves user settings (durations, manifestos, auto-start flag).</summary>
public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
}

/// <summary>
/// Loads and saves the live timer state. Persisting after every change is what lets an unfinished
/// budget survive an app restart or reboot (requirement #6).
/// </summary>
public interface IStateStore
{
    /// <summary>Returns the saved state, or <c>null</c> if there is none (fresh install).</summary>
    TimerState? Load();
    void Save(TimerState state);
}
