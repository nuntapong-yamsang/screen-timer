namespace ScreenTimer.Contracts;

/// <summary>Response from the server health endpoints.</summary>
public sealed record HealthResponse(string Status, string Service, string Version, DateTimeOffset TimeUtc);

/// <summary>
/// The transport shape of a user's configuration, shared between the server API and (later) the
/// desktop client. Uses primitive types (minutes, strings) so it serializes cleanly across the wire.
/// </summary>
public sealed record ConfigDto
{
    public double ScreenMinutes { get; init; } = 60;
    public double RestMinutes { get; init; } = 10;
    public double WarnBeforeLockMinutes { get; init; } = 1;
    public List<string> Manifestos { get; init; } = new();
    public string SelectedManifesto { get; init; } = string.Empty;
    public bool Enabled { get; init; } = true;
    public List<MeetingDto> Meetings { get; init; } = new();
}

/// <summary>Transport shape of one meeting block (recurring weekdays or a one-off date).</summary>
public sealed record MeetingDto
{
    public string Title { get; init; } = "Meeting";
    public string Start { get; init; } = "09:00";
    public string End { get; init; } = "10:00";
    public List<int> Days { get; init; } = new();
    public string? Date { get; init; }
}
