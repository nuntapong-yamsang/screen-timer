namespace ScreenTimer.Core;

/// <summary>
/// SMTP settings for the "your rest is over" email. Defaults target Gmail; the user supplies their
/// address and an app password. The app password is sensitive — the storage layer encrypts it at
/// rest (Windows DPAPI); it is only ever held in plaintext in memory.
/// </summary>
public sealed record EmailSettings
{
    /// <summary>Whether the rest-over email is sent at all.</summary>
    public bool Enabled { get; init; }

    /// <summary>SMTP server host.</summary>
    public string SmtpHost { get; init; } = "smtp.gmail.com";

    /// <summary>SMTP server port (587 = STARTTLS submission).</summary>
    public int SmtpPort { get; init; } = 587;

    /// <summary>SMTP username — for Gmail, your full email address.</summary>
    public string Username { get; init; } = string.Empty;

    /// <summary>App password (not your normal account password).</summary>
    public string AppPassword { get; init; } = string.Empty;

    /// <summary>Recipient address. Falls back to <see cref="Username"/> when blank.</summary>
    public string To { get; init; } = string.Empty;

    /// <summary>The effective recipient (To, or Username if To is blank).</summary>
    public string EffectiveRecipient => string.IsNullOrWhiteSpace(To) ? Username : To;

    /// <summary>True when enough is configured to attempt a send.</summary>
    public bool IsConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(SmtpHost)
        && SmtpPort > 0
        && !string.IsNullOrWhiteSpace(Username)
        && !string.IsNullOrWhiteSpace(AppPassword)
        && !string.IsNullOrWhiteSpace(EffectiveRecipient);
}
