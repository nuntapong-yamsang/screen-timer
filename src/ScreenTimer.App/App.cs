using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace ScreenTimer.App;

/// <summary>
/// Code-only Avalonia application (no XAML, for build simplicity). It installs the Fluent theme and,
/// once the desktop lifetime is ready, hands off to <see cref="TrayController"/> which owns the tray
/// icon, the screen-time service, and the windows. The app runs headless in the tray — there is no
/// main window — so shutdown is explicit (via the tray's Exit item).
/// </summary>
public sealed class App : Application
{
    private TrayController? _tray;

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Default;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _tray = new TrayController(desktop);
            _tray.Start();
            desktop.Exit += (_, _) => _tray?.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
