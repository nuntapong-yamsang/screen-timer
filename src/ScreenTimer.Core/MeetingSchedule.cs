namespace ScreenTimer.Core;

/// <summary>
/// A single no-lock time block (an online meeting). It applies either on specific weekdays
/// (recurring) or on one specific date. While "now" falls inside an active block the engine pauses
/// the budget and never locks the screen.
/// </summary>
public sealed record MeetingBlock
{
    /// <summary>Label shown in the UI (e.g. "Daily standup").</summary>
    public string Title { get; init; } = "Meeting";

    /// <summary>Start time of day (inclusive).</summary>
    public TimeOnly Start { get; init; }

    /// <summary>End time of day (exclusive).</summary>
    public TimeOnly End { get; init; }

    /// <summary>
    /// Weekdays this block recurs on. Empty means it applies every day (unless <see cref="Date"/> is
    /// set). Ignored when <see cref="Date"/> is set.
    /// </summary>
    public IReadOnlyList<DayOfWeek> Days { get; init; } = Array.Empty<DayOfWeek>();

    /// <summary>If set, this block is a one-off that only applies on this date.</summary>
    public DateOnly? Date { get; init; }

    /// <summary>True if <paramref name="now"/> (local) falls within this block.</summary>
    public bool IsActiveAt(DateTimeOffset now)
    {
        if (End <= Start)
            return false; // ignore malformed / overnight blocks

        DateOnly date = DateOnly.FromDateTime(now.DateTime);
        TimeOnly time = TimeOnly.FromDateTime(now.DateTime);

        if (Date is { } only)
        {
            if (only != date)
                return false;
        }
        else if (Days.Count > 0 && !Days.Contains(now.DayOfWeek))
        {
            return false;
        }

        return time >= Start && time < End;
    }

    /// <summary>
    /// True for a one-off block (<see cref="Date"/> set) whose date and end time are already in the
    /// past. Recurring blocks never expire.
    /// </summary>
    public bool IsExpired(DateTimeOffset now) =>
        Date is { } date && date.ToDateTime(End) <= now.DateTime;

    /// <summary>Validates the block; throws when the time range is empty or inverted.</summary>
    public void Validate()
    {
        if (End <= Start)
            throw new ArgumentException($"Meeting '{Title}' must end after it starts ({Start}–{End}).");
    }
}

/// <summary>
/// The user's set of meeting blocks (feature: don't lock during online meetings). Immutable; the
/// helpers return a new instance for binding to a settings UI and persisting.
/// </summary>
public sealed record MeetingSchedule
{
    /// <summary>All configured meeting blocks.</summary>
    public IReadOnlyList<MeetingBlock> Blocks { get; init; } = Array.Empty<MeetingBlock>();

    /// <summary>An empty schedule (no meetings).</summary>
    public static MeetingSchedule Empty { get; } = new();

    /// <summary>True if any block is active at <paramref name="now"/>.</summary>
    public bool IsActiveAt(DateTimeOffset now)
    {
        foreach (MeetingBlock block in Blocks)
        {
            if (block.IsActiveAt(now))
                return true;
        }

        return false;
    }

    /// <summary>Returns a copy with <paramref name="block"/> appended.</summary>
    public MeetingSchedule Add(MeetingBlock block)
    {
        block.Validate();
        return this with { Blocks = new List<MeetingBlock>(Blocks) { block } };
    }

    /// <summary>Returns a copy with the block at <paramref name="index"/> removed (no-op if out of range).</summary>
    public MeetingSchedule RemoveAt(int index)
    {
        if (index < 0 || index >= Blocks.Count)
            return this;

        var list = new List<MeetingBlock>(Blocks);
        list.RemoveAt(index);
        return this with { Blocks = list };
    }

    /// <summary>
    /// Removes one-off meetings that have already ended (recurring meetings are kept). Returns the
    /// same instance when nothing is expired, so callers can cheaply detect "no change".
    /// </summary>
    public MeetingSchedule Prune(DateTimeOffset now)
    {
        if (!Blocks.Any(b => b.IsExpired(now)))
            return this;

        return this with { Blocks = Blocks.Where(b => !b.IsExpired(now)).ToList() };
    }
}
