using Microsoft.Win32;
using ScreenTimer.Core;

namespace ScreenTimer.Windows;

/// <summary>
/// Implements auto-start at login (requirement #3) via the per-user "Run" registry key
/// (<c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>). Per-user means no admin rights
/// are needed.
/// </summary>
public sealed class WindowsAutoStartManager : IAutoStartManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly string _appName;
    private readonly string _executablePath;

    /// <param name="appName">The value name written under the Run key (e.g. "ScreenTimer").</param>
    /// <param name="executablePath">Full path to the executable to launch at login.</param>
    public WindowsAutoStartManager(string appName, string executablePath)
    {
        _appName = appName;
        _executablePath = executablePath;
    }

    public bool IsEnabled
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(_appName) is string value && !string.IsNullOrWhiteSpace(value);
        }
    }

    public void Enable()
    {
        using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
        key.SetValue(_appName, $"\"{_executablePath}\"");
    }

    public void Disable()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(_appName, throwOnMissingValue: false);
    }
}
