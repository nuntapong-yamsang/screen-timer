using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class MeetingAndRestTests
{
    private static readonly DateTimeOffset Base = new(2026, 6, 18, 9, 0, 0, TimeSpan.Zero); // Thursday

    private static TimerSettings Settings(double screenMin = 60, double restMin = 10) => new()
    {
        ScreenLimit = TimeSpan.FromMinutes(screenMin),
        RestLimit = TimeSpan.FromMinutes(restMin),
        MaxActiveGap = TimeSpan.FromHours(2),
    };

    // ---- Meetings pause the budget and suppress the lock ----

    [Fact]
    public void Tick_InMeeting_DoesNotAccumulateOrLock()
    {
        var engine = new ScreenTimeEngine(Settings(), Base);

        var result = engine.Tick(Base + TimeSpan.FromMinutes(90), inMeeting: true);

        Assert.False(result.ShouldLock);
        Assert.Equal(TimeSpan.Zero, engine.State.UsedScreen); // budget paused
    }

    [Fact]
    public void Tick_LockIsDeferredUntilMeetingEnds()
    {
        var engine = new ScreenTimeEngine(Settings(), Base);

        // Accrue almost the whole budget before the meeting starts.
        engine.Tick(Base + TimeSpan.FromMinutes(59), inMeeting: false);

        // Meeting spans the moment the budget would be hit -> paused, no lock.
        var during = engine.Tick(Base + TimeSpan.FromMinutes(90), inMeeting: true);
        Assert.False(during.ShouldLock);
        Assert.Equal(TimeSpan.FromMinutes(59), engine.State.UsedScreen);

        // Meeting ends, the next tick crosses the limit -> lock now fires.
        var after = engine.Tick(Base + TimeSpan.FromMinutes(91), inMeeting: false);
        Assert.True(after.ShouldLock);
    }

    [Fact]
    public void Tick_TimeBeforeMeeting_StillCounts()
    {
        var engine = new ScreenTimeEngine(Settings(), Base);

        engine.Tick(Base + TimeSpan.FromMinutes(20), inMeeting: false); // 20 min counted
        engine.Tick(Base + TimeSpan.FromMinutes(50), inMeeting: true);  // 30 min meeting, paused

        Assert.Equal(TimeSpan.FromMinutes(20), engine.State.UsedScreen);
    }

    // ---- MeetingSchedule / MeetingBlock matching ----

    [Fact]
    public void MeetingBlock_Recurring_MatchesOnlyOnGivenWeekdayAndTime()
    {
        var block = new MeetingBlock
        {
            Title = "Standup",
            Start = new TimeOnly(9, 0),
            End = new TimeOnly(9, 30),
            Days = new[] { DayOfWeek.Thursday },
        };

        Assert.True(block.IsActiveAt(new DateTimeOffset(2026, 6, 18, 9, 15, 0, TimeSpan.Zero)));  // Thu in range
        Assert.False(block.IsActiveAt(new DateTimeOffset(2026, 6, 18, 9, 45, 0, TimeSpan.Zero))); // Thu out of range
        Assert.False(block.IsActiveAt(new DateTimeOffset(2026, 6, 19, 9, 15, 0, TimeSpan.Zero))); // Friday
    }

    [Fact]
    public void MeetingBlock_OneOffDate_MatchesOnlyThatDate()
    {
        var block = new MeetingBlock
        {
            Start = new TimeOnly(14, 0),
            End = new TimeOnly(15, 0),
            Date = new DateOnly(2026, 6, 18),
            Days = new[] { DayOfWeek.Monday }, // ignored when Date is set
        };

        Assert.True(block.IsActiveAt(new DateTimeOffset(2026, 6, 18, 14, 30, 0, TimeSpan.Zero)));
        Assert.False(block.IsActiveAt(new DateTimeOffset(2026, 6, 19, 14, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void MeetingBlock_EmptyDays_AppliesEveryDay()
    {
        var block = new MeetingBlock { Start = new TimeOnly(12, 0), End = new TimeOnly(13, 0) };

        Assert.True(block.IsActiveAt(new DateTimeOffset(2026, 6, 18, 12, 30, 0, TimeSpan.Zero)));
        Assert.True(block.IsActiveAt(new DateTimeOffset(2026, 6, 20, 12, 30, 0, TimeSpan.Zero))); // Saturday too
    }

    [Fact]
    public void MeetingSchedule_AddRemove_AndIsActive()
    {
        var schedule = MeetingSchedule.Empty
            .Add(new MeetingBlock { Start = new TimeOnly(9, 0), End = new TimeOnly(10, 0) });

        Assert.Single(schedule.Blocks);
        Assert.True(schedule.IsActiveAt(Base + TimeSpan.FromMinutes(30)));

        var emptied = schedule.RemoveAt(0);
        Assert.Empty(emptied.Blocks);
        Assert.False(emptied.IsActiveAt(Base + TimeSpan.FromMinutes(30)));
    }

    [Fact]
    public void MeetingBlock_InvalidRange_Throws()
    {
        var block = new MeetingBlock { Start = new TimeOnly(10, 0), End = new TimeOnly(9, 0) };
        Assert.Throws<ArgumentException>(() => block.Validate());
    }

    // ---- Rest-complete detection (drives the email) ----

    [Fact]
    public void Tick_WhileResting_SignalsRestCompleteOnceWhenLimitReached()
    {
        var engine = new ScreenTimeEngine(Settings(restMin: 10), Base);
        engine.OnLocked(Base);

        var before = engine.Tick(Base + TimeSpan.FromMinutes(9));   // not yet
        var at = engine.Tick(Base + TimeSpan.FromMinutes(10));      // reaches limit
        var after = engine.Tick(Base + TimeSpan.FromMinutes(15));   // still resting, already notified

        Assert.False(before.RestJustCompleted);
        Assert.True(at.RestJustCompleted);
        Assert.False(after.RestJustCompleted); // fires only once
    }

    [Fact]
    public void Tick_WhileActive_NeverSignalsRestComplete()
    {
        var engine = new ScreenTimeEngine(Settings(), Base);
        var result = engine.Tick(Base + TimeSpan.FromMinutes(30));
        Assert.False(result.RestJustCompleted);
    }

    [Fact]
    public void RestComplete_ResetsForEachNewRest()
    {
        var engine = new ScreenTimeEngine(Settings(restMin: 10), Base);

        engine.OnLocked(Base);
        Assert.True(engine.Tick(Base + TimeSpan.FromMinutes(10)).RestJustCompleted);
        engine.OnUnlocked(Base + TimeSpan.FromMinutes(12));

        // Second rest should be able to signal again.
        var t2 = Base + TimeSpan.FromMinutes(20);
        engine.OnLocked(t2);
        Assert.True(engine.Tick(t2 + TimeSpan.FromMinutes(10)).RestJustCompleted);
    }

    // ---- Service-level integration: meeting + rest-complete event ----

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset Now { get; set; } = Base;
    }

    private sealed class FakeController : IScreenController
    {
        public int LockCount { get; private set; }
        public event EventHandler? SessionLocked;
        public event EventHandler? SessionUnlocked;
        public void Lock() { LockCount++; SessionLocked?.Invoke(this, EventArgs.Empty); }
        public void RaiseUnlocked() => SessionUnlocked?.Invoke(this, EventArgs.Empty);
    }

    private sealed class NullStateStore : IStateStore
    {
        public TimerState? Load() => null;
        public void Save(TimerState state) { }
    }

    [Fact]
    public void Service_DoesNotLockDuringMeeting()
    {
        var clock = new FakeClock();
        var ctrl = new FakeController();
        var settings = new AppSettings
        {
            Timer = Settings(),
            Meetings = MeetingSchedule.Empty.Add(
                new MeetingBlock { Start = new TimeOnly(9, 0), End = new TimeOnly(11, 0) }),
        };
        var svc = new ScreenTimeService(settings, ctrl, clock, new NullStateStore());
        svc.Start();

        clock.Now = Base + TimeSpan.FromMinutes(60); // over budget but inside the 9–11 meeting
        svc.Poll();

        Assert.Equal(0, ctrl.LockCount);
        Assert.True(svc.Status.InMeeting);
    }

    [Fact]
    public void Service_RaisesRestCompleted_WhenRestLimitReached()
    {
        var clock = new FakeClock();
        var ctrl = new FakeController();
        var settings = new AppSettings { Timer = Settings(restMin: 10) };
        var svc = new ScreenTimeService(settings, ctrl, clock, new NullStateStore());
        svc.Start();

        bool restOver = false;
        svc.RestCompleted += () => restOver = true;

        // Reach the limit (prompt), the user chooses to lock, then poll past the rest limit.
        clock.Now = Base + TimeSpan.FromMinutes(60);
        svc.Poll();           // raises the lock prompt
        svc.Lock();           // user takes the break -> locks
        clock.Now = Base + TimeSpan.FromMinutes(75); // 15 min into rest > 10
        svc.Poll();

        Assert.True(restOver);
    }
}
