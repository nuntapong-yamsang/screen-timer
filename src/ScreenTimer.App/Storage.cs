using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ScreenTimer.Core;

namespace ScreenTimer.App;

/// <summary>Resolves the per-user storage folder and file paths under %APPDATA%\ScreenTimer.</summary>
internal sealed record StoragePaths(string Directory, string SettingsFile, string StateFile)
{
    public static StoragePaths Default
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenTimer");
            System.IO.Directory.CreateDirectory(dir);
            return new StoragePaths(dir, Path.Combine(dir, "settings.json"), Path.Combine(dir, "state.json"));
        }
    }
}

/// <summary>
/// JSON-backed settings store. Persists via small DTOs with primitive types so we never depend on
/// the JSON serializer's handling of <see cref="TimeSpan"/>/<see cref="DateOnly"/>. Any read error
/// falls back to <see cref="AppSettings.Default"/> so a corrupt file never bricks the app.
/// </summary>
internal sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path;

    public JsonSettingsStore(string path) => _path = path;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
                return AppSettings.Default;

            SettingsDto? dto = JsonSerializer.Deserialize<SettingsDto>(File.ReadAllText(_path));
            return dto?.ToSettings() ?? AppSettings.Default;
        }
        catch
        {
            return AppSettings.Default;
        }
    }

    public void Save(AppSettings settings)
    {
        File.WriteAllText(_path, JsonSerializer.Serialize(SettingsDto.From(settings), Options));
    }

    private sealed class SettingsDto
    {
        public double ScreenMinutes { get; set; }
        public double RestMinutes { get; set; }
        public double WarnBeforeLockMinutes { get; set; } = 1;
        public List<string> Manifestos { get; set; } = new();
        public string SelectedManifesto { get; set; } = string.Empty;
        public bool AutoStartOnLogin { get; set; }
        public bool TimerEnabled { get; set; } = true;
        public List<MeetingDto> Meetings { get; set; } = new();
        public EmailDto Email { get; set; } = new();

        public static SettingsDto From(AppSettings s) => new()
        {
            ScreenMinutes = s.Timer.ScreenLimit.TotalMinutes,
            RestMinutes = s.Timer.RestLimit.TotalMinutes,
            WarnBeforeLockMinutes = s.Timer.LockWarningLead.TotalMinutes,
            Manifestos = new List<string>(s.Manifesto.Options),
            SelectedManifesto = s.Manifesto.Selected,
            AutoStartOnLogin = s.AutoStartOnLogin,
            TimerEnabled = s.TimerEnabled,
            Meetings = s.Meetings.Blocks.Select(MeetingDto.From).ToList(),
            Email = EmailDto.From(s.Email),
        };

        public AppSettings ToSettings()
        {
            ManifestoSettings manifesto = ManifestoSettings.Default;
            if (Manifestos.Count > 0)
            {
                manifesto = new ManifestoSettings { Options = Manifestos };
                manifesto = Manifestos.Contains(SelectedManifesto)
                    ? manifesto.Select(SelectedManifesto)
                    : manifesto with { Selected = Manifestos[0] };
            }

            return new AppSettings
            {
                Timer = new TimerSettings
                {
                    ScreenLimit = TimeSpan.FromMinutes(ScreenMinutes <= 0 ? 60 : ScreenMinutes),
                    RestLimit = TimeSpan.FromMinutes(RestMinutes <= 0 ? 10 : RestMinutes),
                    LockWarningLead = TimeSpan.FromMinutes(WarnBeforeLockMinutes < 0 ? 0 : WarnBeforeLockMinutes),
                },
                Manifesto = manifesto,
                AutoStartOnLogin = AutoStartOnLogin,
                TimerEnabled = TimerEnabled,
                Meetings = new MeetingSchedule { Blocks = Meetings.Select(m => m.ToBlock()).ToList() },
                Email = Email.ToSettings(),
            };
        }
    }

    private sealed class MeetingDto
    {
        public string Title { get; set; } = "Meeting";
        public string Start { get; set; } = "09:00";
        public string End { get; set; } = "10:00";
        public List<int> Days { get; set; } = new();
        public string? Date { get; set; }

        public static MeetingDto From(MeetingBlock b) => new()
        {
            Title = b.Title,
            Start = b.Start.ToString("HH:mm", CultureInfo.InvariantCulture),
            End = b.End.ToString("HH:mm", CultureInfo.InvariantCulture),
            Days = b.Days.Select(d => (int)d).ToList(),
            Date = b.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };

        public MeetingBlock ToBlock() => new()
        {
            Title = string.IsNullOrWhiteSpace(Title) ? "Meeting" : Title,
            Start = ParseTime(Start, new TimeOnly(9, 0)),
            End = ParseTime(End, new TimeOnly(10, 0)),
            Days = Days.Select(d => (DayOfWeek)d).ToList(),
            Date = TryParseDate(Date),
        };

        private static TimeOnly ParseTime(string value, TimeOnly fallback) =>
            TimeOnly.TryParse(value, CultureInfo.InvariantCulture, out TimeOnly t) ? t : fallback;

        private static DateOnly? TryParseDate(string? value) =>
            !string.IsNullOrWhiteSpace(value)
            && DateOnly.TryParse(value, CultureInfo.InvariantCulture, out DateOnly d)
                ? d
                : null;
    }

    private sealed class EmailDto
    {
        public bool Enabled { get; set; }
        public string SmtpHost { get; set; } = "smtp.gmail.com";
        public int SmtpPort { get; set; } = 587;
        public string Username { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;

        /// <summary>App password, encrypted at rest with Windows DPAPI (current-user scope).</summary>
        public string AppPasswordProtected { get; set; } = string.Empty;

        public static EmailDto From(EmailSettings e) => new()
        {
            Enabled = e.Enabled,
            SmtpHost = e.SmtpHost,
            SmtpPort = e.SmtpPort,
            Username = e.Username,
            To = e.To,
            AppPasswordProtected = Protect(e.AppPassword),
        };

        public EmailSettings ToSettings() => new()
        {
            Enabled = Enabled,
            SmtpHost = string.IsNullOrWhiteSpace(SmtpHost) ? "smtp.gmail.com" : SmtpHost,
            SmtpPort = SmtpPort <= 0 ? 587 : SmtpPort,
            Username = Username,
            To = To,
            AppPassword = Unprotect(AppPasswordProtected),
        };
    }

    // ---- DPAPI helpers: keep the app password encrypted on disk (per-user) ----

    private static string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            return string.Empty;
        try
        {
            byte[] encrypted = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(plain), optionalEntropy: null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encrypted);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string Unprotect(string protectedBase64)
    {
        if (string.IsNullOrEmpty(protectedBase64))
            return string.Empty;
        try
        {
            byte[] decrypted = ProtectedData.Unprotect(
                Convert.FromBase64String(protectedBase64), optionalEntropy: null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(decrypted);
        }
        catch
        {
            return string.Empty;
        }
    }
}

/// <summary>JSON-backed timer-state store. Returns <c>null</c> when there is no saved state.</summary>
internal sealed class JsonStateStore : IStateStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path;

    public JsonStateStore(string path) => _path = path;

    public TimerState? Load()
    {
        try
        {
            if (!File.Exists(_path))
                return null;

            return JsonSerializer.Deserialize<StateDto>(File.ReadAllText(_path))?.ToState();
        }
        catch
        {
            return null;
        }
    }

    public void Save(TimerState state)
    {
        File.WriteAllText(_path, JsonSerializer.Serialize(StateDto.From(state), Options));
    }

    private sealed class StateDto
    {
        public double UsedScreenSeconds { get; set; }
        public int Phase { get; set; }
        public string Day { get; set; } = string.Empty;
        public DateTimeOffset LastTick { get; set; }
        public DateTimeOffset? RestStartedAt { get; set; }
        public bool LockRequested { get; set; }
        public bool RestCompleteNotified { get; set; }

        public static StateDto From(TimerState s) => new()
        {
            UsedScreenSeconds = s.UsedScreen.TotalSeconds,
            Phase = (int)s.Phase,
            Day = s.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            LastTick = s.LastTick,
            RestStartedAt = s.RestStartedAt,
            LockRequested = s.LockRequested,
            RestCompleteNotified = s.RestCompleteNotified,
        };

        public TimerState ToState() => new()
        {
            UsedScreen = TimeSpan.FromSeconds(UsedScreenSeconds),
            Phase = (SessionPhase)Phase,
            Day = DateOnly.ParseExact(Day, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            LastTick = LastTick,
            RestStartedAt = RestStartedAt,
            LockRequested = LockRequested,
            RestCompleteNotified = RestCompleteNotified,
        };
    }
}
