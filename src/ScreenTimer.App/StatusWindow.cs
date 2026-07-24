using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ScreenTimer.Core;

namespace ScreenTimer.App;

/// <summary>
/// A small window showing the live countdown of remaining screen time, the current phase, and a
/// usage bar. Updated once per second from the service's status events.
/// </summary>
internal sealed class StatusWindow : Window
{
    private readonly TextBlock _phase;
    private readonly TextBlock _countdown;
    private readonly TextBlock _detail;
    private readonly ProgressBar _bar;
    private readonly Button _toggleButton;

    /// <summary>Raised when the user clicks the Settings button.</summary>
    public event Action? OpenSettingsRequested;

    /// <summary>Raised when the user clicks the enable/disable button.</summary>
    public event Action? ToggleEnabledRequested;

    public StatusWindow(ScreenTimeStatus initial, TimeSpan screenLimit)
    {
        Title = "Screen Timer";
        Width = 320;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _phase = new TextBlock { FontSize = 14, Opacity = 0.8, HorizontalAlignment = HorizontalAlignment.Center };
        _countdown = new TextBlock { FontSize = 52, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center };
        _detail = new TextBlock { FontSize = 12, Opacity = 0.6, HorizontalAlignment = HorizontalAlignment.Center };
        _bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 8 };

        _toggleButton = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        _toggleButton.Click += (_, _) => ToggleEnabledRequested?.Invoke();

        var settingsButton = new Button { Content = "Settings…", HorizontalAlignment = HorizontalAlignment.Center };
        settingsButton.Click += (_, _) => OpenSettingsRequested?.Invoke();

        Content = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 12,
            Children = { _phase, _countdown, _bar, _detail, _toggleButton, settingsButton },
        };

        Update(initial, screenLimit);
    }

    public void Update(ScreenTimeStatus status, TimeSpan screenLimit)
    {
        _toggleButton.Content = status.Enabled ? "Disable timer" : "Enable timer";

        if (!status.Enabled)
        {
            _phase.Text = "Timer disabled";
            _phase.Foreground = Brushes.Gray;
            _countdown.Text = Format(status.Remaining);
            _countdown.Opacity = 0.5;
            double limitOff = screenLimit.TotalMinutes;
            _bar.Value = limitOff <= 0 ? 0 : Math.Clamp(status.Used.TotalMinutes / limitOff * 100.0, 0, 100);
            _detail.Text = "Paused — not counting screen time";
            return;
        }

        _countdown.Opacity = 1.0;

        if (status.InMeeting)
        {
            _phase.Text = "Meeting in progress — timer paused";
            _phase.Foreground = Brushes.SteelBlue;
        }
        else if (status.Phase == SessionPhase.Resting)
        {
            _phase.Text = "Resting — recovering";
            _phase.Foreground = Brushes.SeaGreen;
        }
        else if (status.IsOverBudget)
        {
            _phase.Text = "Over budget — lock pending";
            _phase.Foreground = Brushes.OrangeRed;
        }
        else
        {
            _phase.Text = "Screen time remaining";
            _phase.Foreground = Brushes.SteelBlue;
        }

        _countdown.Text = Format(status.Remaining);

        double limitMinutes = screenLimit.TotalMinutes;
        _bar.Value = limitMinutes <= 0 ? 0 : Math.Clamp(status.Used.TotalMinutes / limitMinutes * 100.0, 0, 100);
        _detail.Text = $"{Math.Round(status.Used.TotalMinutes)} / {Math.Round(limitMinutes)} min used";
    }

    private static string Format(TimeSpan t)
    {
        if (t < TimeSpan.Zero)
            t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? t.ToString("h\\:mm\\:ss") : t.ToString("mm\\:ss");
    }
}
