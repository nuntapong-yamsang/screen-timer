using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ScreenTimer.App;

/// <summary>
/// Shown when the screen-time limit is reached. Instead of locking immediately it presents the
/// manifesto with a choice: <b>Lock &amp; take a break</b> (runs <paramref name="onLock"/>) or
/// <b>Continue working</b> (just dismisses). Closing the window counts as "continue working".
/// </summary>
internal sealed class LockPromptWindow : Window
{
    public LockPromptWindow(string manifesto, Action onLock)
    {
        Title = "Time for a break";
        Width = 500;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SystemDecorations = SystemDecorations.BorderOnly;

        var heading = new TextBlock
        {
            Text = "You've reached your screen-time limit",
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brushes.SteelBlue,
            TextWrapping = TextWrapping.Wrap,
        };

        var manifestoBlock = new TextBlock
        {
            Text = $"“{manifesto}”",
            FontSize = 18,
            FontStyle = FontStyle.Italic,
            TextWrapping = TextWrapping.Wrap,
        };

        var hint = new TextBlock
        {
            Text = "Take a break to let your screen-time recover, or keep going for now.",
            FontSize = 13,
            Opacity = 0.7,
            TextWrapping = TextWrapping.Wrap,
        };

        var lockButton = new Button
        {
            Content = "Lock & take a break",
            Padding = new Thickness(18, 8),
            FontWeight = FontWeight.SemiBold,
        };
        lockButton.Click += (_, _) =>
        {
            Close();
            onLock();
        };

        var continueButton = new Button
        {
            Content = "Continue working",
            Padding = new Thickness(18, 8),
        };
        continueButton.Click += (_, _) => Close();

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { continueButton, lockButton },
        };

        Content = new StackPanel
        {
            Margin = new Thickness(28, 24),
            Spacing = 16,
            Children = { heading, manifestoBlock, hint, buttons },
        };
    }
}
