using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class MeetingPruneTests
{
    private static MeetingBlock OneOff(DateOnly date, int startHour, int endHour) => new()
    {
        Title = "One-off",
        Date = date,
        Start = new TimeOnly(startHour, 0),
        End = new TimeOnly(endHour, 0),
    };

    private static MeetingBlock Recurring(int startHour, int endHour) => new()
    {
        Title = "Daily",
        Start = new TimeOnly(startHour, 0),
        End = new TimeOnly(endHour, 0),
    };

    [Fact]
    public void OneOff_IsExpired_OnlyAfterItsEnd()
    {
        var block = OneOff(new DateOnly(2026, 6, 18), 9, 10);

        Assert.False(block.IsExpired(new DateTimeOffset(2026, 6, 18, 9, 30, 0, TimeSpan.Zero))); // during
        Assert.False(block.IsExpired(new DateTimeOffset(2026, 6, 18, 9, 59, 0, TimeSpan.Zero))); // just before end
        Assert.True(block.IsExpired(new DateTimeOffset(2026, 6, 18, 10, 1, 0, TimeSpan.Zero)));  // after end
        Assert.True(block.IsExpired(new DateTimeOffset(2026, 6, 19, 0, 0, 0, TimeSpan.Zero)));   // next day
    }

    [Fact]
    public void Recurring_NeverExpires()
    {
        var block = Recurring(9, 10);
        Assert.False(block.IsExpired(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Prune_RemovesPastOneOffs_KeepsRecurringAndFutureOneOffs()
    {
        var schedule = MeetingSchedule.Empty
            .Add(OneOff(new DateOnly(2026, 6, 17), 9, 10))   // yesterday -> expired
            .Add(Recurring(9, 10))                            // stays
            .Add(OneOff(new DateOnly(2026, 6, 20), 9, 10));  // future -> stays

        var now = new DateTimeOffset(2026, 6, 18, 12, 0, 0, TimeSpan.Zero);
        var pruned = schedule.Prune(now);

        Assert.Equal(2, pruned.Blocks.Count);
        Assert.DoesNotContain(pruned.Blocks, b => b.Date == new DateOnly(2026, 6, 17));
    }

    [Fact]
    public void Prune_ReturnsSameInstance_WhenNothingExpired()
    {
        var schedule = MeetingSchedule.Empty.Add(Recurring(9, 10));
        var pruned = schedule.Prune(new DateTimeOffset(2026, 6, 18, 12, 0, 0, TimeSpan.Zero));
        Assert.Same(schedule, pruned);
    }

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset Now { get; set; }
    }

    private sealed class FakeController : IScreenController
    {
        public event EventHandler? SessionLocked;
        public event EventHandler? SessionUnlocked;
        public void Lock() { }
    }

    private sealed class NullStateStore : IStateStore
    {
        public TimerState? Load() => null;
        public void Save(TimerState state) { }
    }

    [Fact]
    public void Service_PrunesExpiredOneOff_AndRaisesSettingsChanged()
    {
        var clock = new FakeClock { Now = new DateTimeOffset(2026, 6, 18, 12, 0, 0, TimeSpan.Zero) };
        var settings = new AppSettings
        {
            Timer = new TimerSettings { ScreenLimit = TimeSpan.FromMinutes(60), RestLimit = TimeSpan.FromMinutes(10) },
            Meetings = MeetingSchedule.Empty.Add(OneOff(new DateOnly(2026, 6, 17), 9, 10)), // already past
        };
        var svc = new ScreenTimeService(settings, new FakeController(), clock, new NullStateStore());
        svc.Start();

        AppSettings? changed = null;
        svc.SettingsChanged += s => changed = s;

        svc.Poll();

        Assert.NotNull(changed);
        Assert.Empty(changed!.Meetings.Blocks);
        Assert.Empty(svc.Settings.Meetings.Blocks);
    }
}
