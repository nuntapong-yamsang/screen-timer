using System.Net;
using System.Net.Mail;
using ScreenTimer.Core;

namespace ScreenTimer.App;

/// <summary>
/// Sends the "your rest is over" email over SMTP (Gmail by default). Uses the built-in
/// <see cref="SmtpClient"/> with STARTTLS — for Gmail the password must be an
/// <see href="https://support.google.com/accounts/answer/185833">app password</see>, not the normal
/// account password.
/// </summary>
internal static class GmailEmailSender
{
    public static async Task SendAsync(EmailSettings settings, string subject, string body)
    {
        using var message = new MailMessage(settings.Username, settings.EffectiveRecipient, subject, body);

        // Gmail displays app passwords as "abcd efgh ijkl mnop"; the spaces are presentational only,
        // so strip all whitespace — typing them in is a common cause of "Authentication Required".
        string password = new string(settings.AppPassword.Where(c => !char.IsWhiteSpace(c)).ToArray());

        using var client = new SmtpClient(settings.SmtpHost, settings.SmtpPort)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Credentials = new NetworkCredential(settings.Username.Trim(), password),
        };

        await client.SendMailAsync(message);
    }

    /// <summary>The standard rest-over message.</summary>
    public static (string Subject, string Body) RestOverMessage(TimeSpan restLength) => (
        "Screen Timer — your rest is over",
        $"You've rested for {restLength.TotalMinutes:N0} minutes. Your screen-time timer will reset, " +
        "so you can return to your screen now.");
}
