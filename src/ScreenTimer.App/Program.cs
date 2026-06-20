using System.Threading;
using Avalonia;

namespace ScreenTimer.App;

internal static class Program
{
    // Avalonia requires an STA thread on Windows.
    [STAThread]
    public static void Main(string[] args)
    {
        // Single-instance guard: if another copy is already running, exit quietly so we never end up
        // with two instances fighting over the timer state.
        using var mutex = new Mutex(initiallyOwned: true, "ScreenTimer.App.SingleInstance", out bool isNew);
        if (!isNew)
            return;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
