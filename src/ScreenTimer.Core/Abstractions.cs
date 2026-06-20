namespace ScreenTimer.Core;

/// <summary>Supplies the current time. Lets the orchestrator be driven by a fake clock in tests.</summary>
public interface IClock
{
    DateTimeOffset Now { get; }
}

/// <summary>Default clock backed by the system wall clock.</summary>
public sealed class SystemClock : IClock
{
    public static SystemClock Instance { get; } = new();
    public DateTimeOffset Now => DateTimeOffset.Now;
}

/// <summary>
/// Abstracts the OS screen/session: locking the workstation and being notified when the session
/// is locked or unlocked. The Windows implementation wraps user32 + SystemEvents; other platforms
/// provide their own (requirement #7).
/// </summary>
public interface IScreenController
{
    /// <summary>Locks the workstation now (requirement #4).</summary>
    void Lock();

    /// <summary>Raised when the session becomes locked (auto-lock or manual).</summary>
    event EventHandler? SessionLocked;

    /// <summary>Raised when the session becomes unlocked (the user returns / logs in).</summary>
    event EventHandler? SessionUnlocked;
}

/// <summary>Controls whether the app launches automatically at login (requirement #3).</summary>
public interface IAutoStartManager
{
    bool IsEnabled { get; }
    void Enable();
    void Disable();
}
