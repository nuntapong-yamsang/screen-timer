using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
using ScreenTimer.Core;
using ScreenTimer.Windows;

namespace ScreenTimer.App;

/// <summary>
/// Owns the running app: builds the tray icon and menu, constructs the <see cref="ScreenTimeService"/>
/// with the Windows controller + JSON persistence, polls it once a second, and turns the service's
/// events into on-screen popups. All UI work is marshaled to the UI thread because session events
/// can arrive on a background thread.
/// </summary>
internal sealed class TrayController : IDisposable
{
    private const string AppName = "ScreenTimer";

    private readonly IClassicDesktopStyleApplicationLifetime _desktop;
    private readonly ISettingsStore _settingsStore;
    private readonly WindowsScreenController _controller;
    private readonly IAutoStartManager _autoStart;
    private readonly ScreenTimeService _service;
    private readonly DispatcherTimer _pollTimer;

    private TrayIcon? _trayIcon;
    private NativeMenuItem? _statusItem;
    private NativeMenuItem? _toggleItem;
    private SettingsWindow? _settingsWindow;
    private StatusWindow? _statusWindow;
    private LockPromptWindow? _lockPromptWindow;

    public TrayController(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _desktop = desktop;

        StoragePaths paths = StoragePaths.Default;
        _settingsStore = new JsonSettingsStore(paths.SettingsFile);
        IStateStore stateStore = new JsonStateStore(paths.StateFile);
        _controller = new WindowsScreenController();
        _autoStart = new WindowsAutoStartManager(AppName, Environment.ProcessPath ?? string.Empty);

        AppSettings settings = _settingsStore.Load();
        SyncAutoStart(settings.AutoStartOnLogin);

        _service = new ScreenTimeService(settings, _controller, SystemClock.Instance, stateStore);
        _service.StatusChanged += s => Dispatcher.UIThread.Post(() => OnStatusChanged(s));
        _service.LockPrompt += m => Dispatcher.UIThread.Post(() => ShowLockPrompt(m));
        _service.RestWarning += m => Dispatcher.UIThread.Post(() => new MessagePopupWindow(
            "You came back too soon", m,
            "You returned before finishing your rest, so the screen-time timer wasn't fully reset.",
            alert: true, autoClose: null).Show());
        _service.LockWarning += remaining => Dispatcher.UIThread.Post(() => new MessagePopupWindow(
            "Heads up — screen locks soon", _service.Settings.PopupMessage,
            $"About {Math.Max(1, (int)Math.Round(remaining.TotalMinutes))} minute(s) of screen time left. Wrap up or take your break now.",
            alert: false, autoClose: TimeSpan.FromSeconds(20)).Show());
        _service.RestCompleted += OnRestCompleted;
        _service.SettingsChanged += s => Dispatcher.UIThread.Post(() => _settingsStore.Save(s));

        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pollTimer.Tick += (_, _) => _service.Poll();
    }

    public void Start()
    {
        _trayIcon = BuildTrayIcon();
        _service.Start();
        _pollTimer.Start();
    }

    private TrayIcon BuildTrayIcon()
    {
        _statusItem = new NativeMenuItem("Starting…") { IsEnabled = false };

        var countdownItem = new NativeMenuItem("Show countdown…");
        countdownItem.Click += (_, _) => ShowStatusWindow();

        _toggleItem = new NativeMenuItem(_service.IsEnabled ? "Disable timer" : "Enable timer");
        _toggleItem.Click += (_, _) => ToggleEnabled();

        var settingsItem = new NativeMenuItem("Settings…");
        settingsItem.Click += (_, _) => ShowSettings();

        var exitItem = new NativeMenuItem("Exit");
        exitItem.Click += (_, _) => _desktop.Shutdown();

        var menu = new NativeMenu();
        menu.Items.Add(_statusItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(countdownItem);
        menu.Items.Add(_toggleItem);
        menu.Items.Add(settingsItem);
        menu.Items.Add(exitItem);

        var icon = new TrayIcon
        {
            Icon = LoadTrayIcon(),
            ToolTipText = "Screen Timer",
            IsVisible = true,
            Menu = menu,
        };
        icon.Clicked += (_, _) => ShowStatusWindow();
        return icon;
    }

    private static WindowIcon LoadTrayIcon()
    {
        using Stream stream = AssetLoader.Open(new Uri("avares://ScreenTimer.App/Assets/tray.ico"));
        return new WindowIcon(stream);
    }

    private void OnStatusChanged(ScreenTimeStatus status)
    {
        string text = !status.Enabled
            ? "Disabled"
            : status.InMeeting
                ? "In meeting — paused"
                : status.Phase == SessionPhase.Resting
                    ? "Resting…"
                    : status.IsOverBudget
                        ? "Over budget — take a break"
                        : $"{Math.Max(0, (int)Math.Ceiling(status.Remaining.TotalMinutes))} min left";

        if (_statusItem is not null)
            _statusItem.Header = text;
        if (_toggleItem is not null)
            _toggleItem.Header = status.Enabled ? "Disable timer" : "Enable timer";
        if (_trayIcon is not null)
            _trayIcon.ToolTipText = $"Screen Timer — {text}";
        _statusWindow?.Update(status, _service.Settings.Timer.ScreenLimit);
    }

    private void ToggleEnabled()
    {
        _service.SetEnabled(!_service.IsEnabled);
    }

    private void ShowLockPrompt(string manifesto)
    {
        if (_lockPromptWindow is not null)
        {
            _lockPromptWindow.Activate();
            return;
        }

        _lockPromptWindow = new LockPromptWindow(manifesto, () => _service.Lock());
        _lockPromptWindow.Closed += (_, _) => _lockPromptWindow = null;
        _lockPromptWindow.Show();
    }

    private void ShowStatusWindow()
    {
        if (_statusWindow is not null)
        {
            _statusWindow.Activate();
            return;
        }

        _statusWindow = new StatusWindow(_service.Status, _service.Settings.Timer.ScreenLimit);
        _statusWindow.OpenSettingsRequested += ShowSettings;
        _statusWindow.ToggleEnabledRequested += ToggleEnabled;
        _statusWindow.Closed += (_, _) => _statusWindow = null;
        _statusWindow.Show();
    }

    private void OnRestCompleted()
    {
        EmailSettings email = _service.Settings.Email;
        if (!email.IsConfigured)
        {
            Log("RestCompleted: email not configured — skipping notification.");
            return;
        }

        TimeSpan restLength = _service.Settings.Timer.RestLimit;
        // Send off the UI thread; never let email I/O block polling or crash the app.
        _ = Task.Run(async () =>
        {
            try
            {
                (string subject, string body) = GmailEmailSender.RestOverMessage(restLength);
                await GmailEmailSender.SendAsync(email, subject, body);
                Log($"Rest-over email sent to {email.EffectiveRecipient}.");
            }
            catch (Exception ex)
            {
                Log($"Rest-over email FAILED: {ex.Message}");
            }
        });
    }

    private void ShowSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_service.Settings, _autoStart.IsEnabled);
        _settingsWindow.Saved += updated =>
        {
            _settingsStore.Save(updated);
            SyncAutoStart(updated.AutoStartOnLogin);
            _service.UpdateSettings(updated);
        };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void SyncAutoStart(bool enabled)
    {
        try
        {
            Log($"SyncAutoStart(enabled={enabled}) processPath='{Environment.ProcessPath}' wasEnabled={_autoStart.IsEnabled}");
            if (enabled)
                _autoStart.Enable();
            else
                _autoStart.Disable();
            Log($"SyncAutoStart done; nowEnabled={_autoStart.IsEnabled}");
        }
        catch (Exception ex)
        {
            // Auto-start is a convenience; never let a registry hiccup crash startup — but do record it.
            Log($"SyncAutoStart FAILED: {ex}");
        }
    }

    private static void Log(string message)
    {
        try
        {
            string path = System.IO.Path.Combine(StoragePaths.Default.Directory, "log.txt");
            System.IO.File.AppendAllText(path, $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never throw.
        }
    }

    public void Dispose()
    {
        _pollTimer.Stop();
        _service.Dispose();
        _controller.Dispose();
        if (_trayIcon is not null)
        {
            _trayIcon.IsVisible = false;
            _trayIcon.Dispose();
        }
    }
}
