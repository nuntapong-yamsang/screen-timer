namespace ScreenTimer.Server.Data;

/// <summary>A person, identified by their Microsoft Entra object id (multi-tenant).</summary>
public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Entra/Microsoft account object id — the stable unique identifier per user.</summary>
    public string EntraObjectId { get; set; } = string.Empty;

    public string? DisplayName { get; set; }
    public string? Email { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public UserConfig? Config { get; set; }
    public List<Device> Devices { get; set; } = new();
}

/// <summary>A Windows client belonging to a user.</summary>
public sealed class Device
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>The ntfy topic this device's notifications are published to.</summary>
    public string? NtfyTopic { get; set; }

    public DateTimeOffset? LastSeenAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A user's configuration (durations, manifestos, manual meetings). One per user.</summary>
public sealed class UserConfig
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public double ScreenMinutes { get; set; } = 60;
    public double RestMinutes { get; set; } = 10;
    public double WarnBeforeLockMinutes { get; set; } = 1;
    public bool Enabled { get; set; } = true;

    /// <summary>JSON array of manifesto strings (stored as jsonb).</summary>
    public string ManifestosJson { get; set; } = "[]";
    public string SelectedManifesto { get; set; } = string.Empty;

    /// <summary>JSON array of manual meeting blocks (stored as jsonb).</summary>
    public string MeetingsJson { get; set; } = "[]";

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>The latest known timer state for a user (mirrors <c>TimerState</c> for notifications).</summary>
public sealed class TimerStateRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public double UsedSeconds { get; set; }
    public int Phase { get; set; } // 0 = Active, 1 = Resting
    public DateOnly Day { get; set; }
    public DateTimeOffset LastTick { get; set; }
    public DateTimeOffset? RestStartedAt { get; set; }
    public bool LockRequested { get; set; }
    public bool RestCompleteNotified { get; set; }
    public bool LockWarningNotified { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A scheduled or sent push notification (e.g. "rest is over").</summary>
public sealed class NotificationJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string Type { get; set; } = string.Empty; // e.g. "rest-over", "limit-reached"
    public DateTimeOffset FireAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string Status { get; set; } = "pending"; // pending | sent | cancelled | failed
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A meeting imported from the user's Outlook calendar (materialized as a no-lock window).</summary>
public sealed class CalendarMeeting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string SourceEventId { get; set; } = string.Empty;
    public string? Title { get; set; }
    public DateTimeOffset StartUtc { get; set; }
    public DateTimeOffset EndUtc { get; set; }
    public DateTimeOffset SyncedAt { get; set; } = DateTimeOffset.UtcNow;
}
