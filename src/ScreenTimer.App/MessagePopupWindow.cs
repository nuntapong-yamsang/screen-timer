using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace ScreenTimer.App;

/// <summary>
/// A topmost, centered, undecorated popup that shows the user's manifesto plus a short hint.
/// Used for three moments: the pre-lock "locks soon" heads-up, the lock itself, and the
/// "you came back too soon" warning.
/// </summary>
internal sealed class MessagePopupWindow : Window
{
    /// <param name="heading">Bold title line.</param>
    /// <param name="manifesto">The user's manifesto, shown as a quote.</param>
    /// <param name="hint">A short explanatory line under the manifesto.</param>
    /// <param name="alert">True for an attention/orange accent, false for the calm blue accent.</param>
    /// <param name="autoClose">If set, the popup closes itself after this long; otherwise it waits for the button.</param>
    public MessagePopupWindow(string heading, string manifesto, string hint, bool alert, TimeSpan? autoClose)
    {
        Title = heading;
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SystemDecorations = SystemDecorations.BorderOnly;

        var headingBlock = new TextBlock
        {
            Text = heading,
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = alert ? Brushes.OrangeRed : Brushes.SteelBlue,
        };

        var manifestoBlock = new TextBlock
        {
            Text = $"“{manifesto}”",
            FontSize = 18,
            FontStyle = FontStyle.Italic,
            TextWrapping = TextWrapping.Wrap,
        };

        var hintBlock = new TextBlock
        {
            Text = hint,
            FontSize = 13,
            Opacity = 0.7,
            TextWrapping = TextWrapping.Wrap,
        };

        var okButton = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(18, 6),
        };
        okButton.Click += (_, _) => Close();

        Content = new StackPanel
        {
            Margin = new Thickness(28, 24),
            Spacing = 16,
            Children = { headingBlock, manifestoBlock, hintBlock, okButton },
        };

        if (autoClose is { } delay)
        {
            var timer = new DispatcherTimer { Interval = delay };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                Close();
            };
            timer.Start();
        }
    }
}
