using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ScreenTimer.Core;

namespace ScreenTimer.Windows;

/// <summary>
/// Windows implementation of <see cref="IScreenController"/>. Locks the workstation via the user32
/// <c>LockWorkStation</c> API (requirement #4) and reports lock/unlock through
/// <see cref="SystemEvents.SessionSwitch"/> — which fires for both app-initiated and manual
/// (Win+L) locks, exactly the "rest = locked session" signal the engine expects.
/// </summary>
/// <remarks>
/// <see cref="SystemEvents"/> needs a running message loop on the thread that constructs it; in the
/// Avalonia app that is the UI thread, so the events arrive there. Always <see cref="Dispose"/> to
/// detach from the static <see cref="SystemEvents"/> event and avoid leaks.
/// </remarks>
public sealed class WindowsScreenController : IScreenController, IDisposable
{
    public event EventHandler? SessionLocked;
    public event EventHandler? SessionUnlocked;

    public WindowsScreenController()
    {
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    /// <inheritdoc />
    public void Lock()
    {
        if (!LockWorkStation())
            throw new Win32Exception(Marshal.GetLastWin32Error(), "LockWorkStation failed.");
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        switch (e.Reason)
        {
            case SessionSwitchReason.SessionLock:
                SessionLocked?.Invoke(this, EventArgs.Empty);
                break;
            case SessionSwitchReason.SessionUnlock:
                SessionUnlocked?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();

    public void Dispose() => SystemEvents.SessionSwitch -= OnSessionSwitch;
}
