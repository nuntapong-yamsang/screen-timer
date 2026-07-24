using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ScreenTimer.Core;

namespace ScreenTimer.App;

/// <summary>
/// The tabbed settings window: Timer durations, Manifesto, Meetings (no-lock windows), Email
/// (rest-over notification), and Startup. Raises <see cref="Saved"/> with a new
/// <see cref="AppSettings"/> when the user clicks Save.
/// </summary>
internal sealed class SettingsWindow : Window
{
    public event Action<AppSettings>? Saved;

    private static readonly DayOfWeek[] WeekOrder =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    };

    private readonly NumericUpDown _screenMinutes;
    private readonly NumericUpDown _restMinutes;
    private readonly NumericUpDown _warnMinutes;

    private readonly ComboBox _manifestoBox;
    private readonly TextBox _customManifesto;

    private readonly ListBox _meetingList;
    private readonly TextBox _meetingTitle;
    private readonly TextBox _meetingStart;
    private readonly TextBox _meetingEnd;
    private readonly CheckBox[] _dayChecks;
    private readonly CheckBox _oneTime;
    private readonly DatePicker _meetingDate;
    private readonly TextBlock _meetingError;

    private readonly CheckBox _emailEnabled;
    private readonly TextBox _emailUsername;
    private readonly TextBox _emailPassword;
    private readonly TextBox _emailTo;
    private readonly TextBox _emailHost;
    private readonly NumericUpDown _emailPort;
    private readonly TextBlock _emailStatus;

    private readonly CheckBox _autoStart;

    private ManifestoSettings _manifesto;
    private MeetingSchedule _meetings;
    private readonly bool _timerEnabled;

    public SettingsWindow(AppSettings current, bool autoStartEnabled)
    {
        Title = "Screen Timer — Settings";
        Width = 500;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _manifesto = current.Manifesto;
        _meetings = current.Meetings;
        _timerEnabled = current.TimerEnabled;

        // --- Timer tab ---
        _screenMinutes = new NumericUpDown { Minimum = 1, Maximum = 600, Increment = 5, Value = (decimal)current.Timer.ScreenLimit.TotalMinutes };
        _restMinutes = new NumericUpDown { Minimum = 1, Maximum = 240, Increment = 1, Value = (decimal)current.Timer.RestLimit.TotalMinutes };
        _warnMinutes = new NumericUpDown { Minimum = 0, Maximum = 60, Increment = 1, Value = (decimal)current.Timer.LockWarningLead.TotalMinutes };
        var timerTab = Stack(
            Label("Screen-time limit (minutes)"), _screenMinutes,
            Label("Rest time (minutes)"), _restMinutes,
            Label("Warn before lock (minutes, 0 = off)"), _warnMinutes);

        // --- Manifesto tab ---
        _manifestoBox = new ComboBox { ItemsSource = _manifesto.Options, SelectedItem = _manifesto.Selected, HorizontalAlignment = HorizontalAlignment.Stretch };
        _customManifesto = new TextBox { Watermark = "Write your own manifesto…" };
        var addManifesto = new Button { Content = "Add", Margin = new Thickness(8, 0, 0, 0) };
        addManifesto.Click += (_, _) => AddCustomManifesto();
        var manifestoTab = Stack(
            Label("Manifesto shown when you need a break"), _manifestoBox,
            Row(_customManifesto, addManifesto));

        // --- Meetings tab ---
        _meetingList = new ListBox { Height = 120 };
        _meetingTitle = new TextBox { Watermark = "Title (e.g. Standup)" };
        _meetingStart = new TextBox { Watermark = "Start HH:mm", Width = 110 };
        _meetingEnd = new TextBox { Watermark = "End HH:mm", Width = 110 };
        _dayChecks = WeekOrder.Select(d => new CheckBox
        {
            Content = d.ToString().Substring(0, 3),
            Tag = d,
            Margin = new Thickness(0, 0, 6, 0),
        }).ToArray();
        _oneTime = new CheckBox { Content = "One-time meeting on a specific date" };
        _meetingDate = new DatePicker { IsEnabled = false };
        _oneTime.IsCheckedChanged += (_, _) => _meetingDate.IsEnabled = _oneTime.IsChecked == true;
        _meetingError = new TextBlock { Foreground = Brushes.OrangeRed, TextWrapping = TextWrapping.Wrap };
        var addMeeting = new Button { Content = "Add meeting" };
        addMeeting.Click += (_, _) => AddMeeting();
        var removeMeeting = new Button { Content = "Remove selected", Margin = new Thickness(8, 0, 0, 0) };
        removeMeeting.Click += (_, _) => RemoveMeeting();

        var daysPanel = new WrapPanel();
        foreach (CheckBox c in _dayChecks)
            daysPanel.Children.Add(c);

        var meetingTab = Stack(
            new TextBlock { Text = "The screen won't lock during these windows (online meetings). One-time meetings are removed automatically after they end.", Opacity = 0.7, TextWrapping = TextWrapping.Wrap },
            _meetingList,
            Label("Add a meeting window"),
            _meetingTitle,
            Row(_meetingStart, _meetingEnd),
            new TextBlock { Text = "Recurring — repeat on (leave all unchecked = every day):", Opacity = 0.7 },
            daysPanel,
            Row(_oneTime, _meetingDate),
            Row(addMeeting, removeMeeting),
            _meetingError);
        RefreshMeetingList();

        // --- Email tab ---
        _emailEnabled = new CheckBox { Content = "Email me when my rest is over", IsChecked = current.Email.Enabled };
        _emailUsername = new TextBox { Watermark = "you@gmail.com", Text = current.Email.Username };
        _emailPassword = new TextBox { Watermark = "Gmail app password", Text = current.Email.AppPassword, PasswordChar = '•' };
        _emailTo = new TextBox { Watermark = "Recipient (blank = your address)", Text = current.Email.To };
        _emailHost = new TextBox { Text = current.Email.SmtpHost, Width = 200 };
        _emailPort = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = current.Email.SmtpPort, Width = 110 };
        _emailStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.85 };
        var testEmail = new Button { Content = "Send test email" };
        testEmail.Click += (_, _) => SendTestEmail();

        var emailTab = Stack(
            _emailEnabled,
            new TextBlock { Text = "Use a Gmail App Password (Google Account → Security → 2-Step Verification → App passwords), not your normal password.", Opacity = 0.7, TextWrapping = TextWrapping.Wrap },
            Label("Gmail address"), _emailUsername,
            Label("App password"), _emailPassword,
            Label("Send to"), _emailTo,
            Label("SMTP server / port (advanced)"), Row(_emailHost, _emailPort),
            Row(testEmail), _emailStatus);

        // --- Startup tab ---
        _autoStart = new CheckBox { Content = "Start automatically when I log in", IsChecked = current.AutoStartOnLogin };
        var startupTab = Stack(
            _autoStart,
            new TextBlock { Text = "Adds a per-user startup entry pointing at this app's location.", Opacity = 0.7, TextWrapping = TextWrapping.Wrap });

        var tabs = new TabControl { Margin = new Thickness(0, 0, 0, 8) };
        tabs.Items.Add(Tab("Timer", timerTab));
        tabs.Items.Add(Tab("Manifesto", manifestoTab));
        tabs.Items.Add(Tab("Meetings", meetingTab));
        tabs.Items.Add(Tab("Email", emailTab));
        tabs.Items.Add(Tab("Startup", startupTab));

        var saveButton = new Button { Content = "Save", Padding = new Thickness(18, 6) };
        saveButton.Click += (_, _) => OnSave();
        var cancelButton = new Button { Content = "Cancel", Padding = new Thickness(18, 6) };
        cancelButton.Click += (_, _) => Close();

        var buttonRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children = { cancelButton, saveButton },
        };

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children = { tabs, buttonRow },
        };
    }

    // ---- Layout helpers ----

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 6, 0, 0),
    };

    private static StackPanel Stack(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(12) };
        foreach (Control c in children)
            panel.Children.Add(c);
        return panel;
    }

    private static StackPanel Row(params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (Control c in children)
            panel.Children.Add(c);
        return panel;
    }

    private static TabItem Tab(string header, Control content) => new() { Header = header, Content = content };

    // ---- Manifesto ----

    private void AddCustomManifesto()
    {
        string? text = _customManifesto.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text))
            return;

        _manifesto = _manifesto.AddAndSelect(text);
        _manifestoBox.ItemsSource = _manifesto.Options;
        _manifestoBox.SelectedItem = _manifesto.Selected;
        _customManifesto.Text = string.Empty;
    }

    // ---- Meetings ----

    private void RefreshMeetingList()
    {
        _meetingList.ItemsSource = _meetings.Blocks.Select(FormatBlock).ToList();
    }

    private static string FormatBlock(MeetingBlock b)
    {
        string when = b.Date is { } d
            ? $"{d:yyyy-MM-dd} (once)"
            : b.Days.Count == 0
                ? "every day"
                : string.Join(",", b.Days.Select(x => x.ToString().Substring(0, 3)));
        return $"{b.Start:HH\\:mm}–{b.End:HH\\:mm}   {b.Title}   ({when})";
    }

    private void AddMeeting()
    {
        _meetingError.Text = string.Empty;

        if (!TimeOnly.TryParse(_meetingStart.Text, CultureInfo.InvariantCulture, out TimeOnly start)
            || !TimeOnly.TryParse(_meetingEnd.Text, CultureInfo.InvariantCulture, out TimeOnly end))
        {
            _meetingError.Text = "Enter start and end as HH:mm (e.g. 09:00 and 09:30).";
            return;
        }

        string title = string.IsNullOrWhiteSpace(_meetingTitle.Text) ? "Meeting" : _meetingTitle.Text!.Trim();
        MeetingBlock block;

        if (_oneTime.IsChecked == true)
        {
            if (_meetingDate.SelectedDate is not { } picked)
            {
                _meetingError.Text = "Pick a date for the one-time meeting.";
                return;
            }

            block = new MeetingBlock
            {
                Title = title,
                Start = start,
                End = end,
                Date = DateOnly.FromDateTime(picked.DateTime),
            };
        }
        else
        {
            var days = _dayChecks.Where(c => c.IsChecked == true).Select(c => (DayOfWeek)c.Tag!).ToList();
            block = new MeetingBlock { Title = title, Start = start, End = end, Days = days };
        }

        try
        {
            _meetings = _meetings.Add(block);
        }
        catch (ArgumentException ex)
        {
            _meetingError.Text = ex.Message;
            return;
        }

        RefreshMeetingList();
        _meetingTitle.Text = string.Empty;
        _meetingStart.Text = string.Empty;
        _meetingEnd.Text = string.Empty;
        _oneTime.IsChecked = false;
        _meetingDate.SelectedDate = null;
        foreach (CheckBox c in _dayChecks)
            c.IsChecked = false;
    }

    private void RemoveMeeting()
    {
        int index = _meetingList.SelectedIndex;
        if (index < 0)
            return;
        _meetings = _meetings.RemoveAt(index);
        RefreshMeetingList();
    }

    // ---- Email ----

    private EmailSettings BuildEmail() => new()
    {
        Enabled = _emailEnabled.IsChecked ?? false,
        SmtpHost = string.IsNullOrWhiteSpace(_emailHost.Text) ? "smtp.gmail.com" : _emailHost.Text!.Trim(),
        SmtpPort = (int)(_emailPort.Value ?? 587m),
        Username = _emailUsername.Text?.Trim() ?? string.Empty,
        AppPassword = _emailPassword.Text ?? string.Empty,
        To = _emailTo.Text?.Trim() ?? string.Empty,
    };

    private async void SendTestEmail()
    {
        EmailSettings email = BuildEmail() with { Enabled = true };
        if (!email.IsConfigured)
        {
            _emailStatus.Foreground = Brushes.OrangeRed;
            _emailStatus.Text = "Fill in your Gmail address and app password first.";
            return;
        }

        _emailStatus.Foreground = Brushes.Gray;
        _emailStatus.Text = "Sending test email…";
        try
        {
            await GmailEmailSender.SendAsync(email, "Screen Timer — test email",
                "This is a test from Screen Timer. If you received this, email notifications are working.");
            _emailStatus.Foreground = Brushes.SeaGreen;
            _emailStatus.Text = $"Sent! Check {email.EffectiveRecipient}.";
        }
        catch (Exception ex)
        {
            _emailStatus.Foreground = Brushes.OrangeRed;
            _emailStatus.Text = $"Failed: {ex.Message}";
        }
    }

    // ---- Save ----

    private void OnSave()
    {
        Saved?.Invoke(BuildSettings());
        Close();
    }

    private AppSettings BuildSettings()
    {
        string selected = _manifestoBox.SelectedItem as string ?? _manifesto.Selected;
        ManifestoSettings manifesto = _manifesto.Options.Contains(selected) ? _manifesto.Select(selected) : _manifesto;

        return new AppSettings
        {
            Timer = new TimerSettings
            {
                ScreenLimit = TimeSpan.FromMinutes((double)(_screenMinutes.Value ?? 60m)),
                RestLimit = TimeSpan.FromMinutes((double)(_restMinutes.Value ?? 10m)),
                LockWarningLead = TimeSpan.FromMinutes((double)(_warnMinutes.Value ?? 1m)),
            },
            Manifesto = manifesto,
            AutoStartOnLogin = _autoStart.IsChecked ?? true,
            TimerEnabled = _timerEnabled,
            Meetings = _meetings,
            Email = BuildEmail(),
        };
    }
}
