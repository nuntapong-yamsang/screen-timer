using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class ScreenTimeEngineTests
{
    // A fixed, timezone-stable base time so DateOnly.FromDateTime(now.DateTime) is deterministic.
    private static readonly DateTimeOffset Base = new(2026, 6, 18, 9, 0, 0, TimeSpan.Zero);

    private static TimerSettings Settings(
        double screenMinutes = 60,
        double restMinutes = 10,
        double maxGapMinutes = 120) => new()
    {
        ScreenLimit = TimeSpan.FromMinutes(screenMinutes),
        RestLimit = TimeSpan.FromMinutes(restMinutes),
        MaxActiveGap = TimeSpan.FromMinutes(maxGapMinutes),
    };

    private static ScreenTimeEngine NewEngine(TimerSettings? settings = null, DateTimeOffset? now = null) =>
        new(settings ?? Settings(), now ?? Base);

    // ---- Active accumulation (requirement #1) ----

    [Fact]
    public void Tick_WhileActive_AccumulatesScreenTime()
    {
        var engine = NewEngine();

        var result = engine.Tick(Base + TimeSpan.FromMinutes(20));

        Assert.Equal(TimeSpan.FromMinutes(20), engine.State.UsedScreen);
        Assert.Equal(TimeSpan.FromMinutes(40), result.Remaining);
        Assert.False(result.ShouldLock);
    }

    [Fact]
    public void Remaining_NeverGoesNegative()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(90)); // 30 min over a 60 min limit

        Assert.Equal(TimeSpan.Zero, engine.Remaining);
        Assert.True(engine.IsOverBudget);
    }

    // ---- Auto-lock at the limit (requirement #4) ----

    [Fact]
    public void Tick_AtScreenLimit_RequestsLockExactlyOnce()
    {
        var engine = NewEngine();

        var atLimit = engine.Tick(Base + TimeSpan.FromMinutes(60));
        var afterLimit = engine.Tick(Base + TimeSpan.FromMinutes(61));

        Assert.True(atLimit.ShouldLock);
        Assert.False(afterLimit.ShouldLock); // not asked to lock again
        Assert.True(engine.State.LockRequested);
    }

    [Fact]
    public void Tick_BelowLimit_DoesNotRequestLock()
    {
        var engine = NewEngine();
        var result = engine.Tick(Base + TimeSpan.FromMinutes(59));
        Assert.False(result.ShouldLock);
    }

    // ---- Adequate rest resets the budget (requirement #5) ----

    [Fact]
    public void Unlock_AfterAdequateRest_ResetsBudget()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(60)); // hit the limit -> locked by host
        engine.OnLocked(Base + TimeSpan.FromMinutes(60));

        var unlock = engine.OnUnlocked(Base + TimeSpan.FromMinutes(75)); // 15 min rest >= 10 min

        Assert.True(unlock.BudgetReset);
        Assert.False(unlock.ShowWarning);
        Assert.Equal(TimeSpan.Zero, engine.State.UsedScreen);
        Assert.False(engine.State.LockRequested);
        Assert.Equal(TimeSpan.FromMinutes(15), unlock.RestTaken);
    }

    [Fact]
    public void Unlock_AfterAdequateRest_BeforeHittingLimit_AlsoResets()
    {
        // Requirement #5 is general: any adequate rest resets, even mid-budget.
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(30));
        engine.OnLocked(Base + TimeSpan.FromMinutes(30));

        var unlock = engine.OnUnlocked(Base + TimeSpan.FromMinutes(45)); // 15 min rest

        Assert.True(unlock.BudgetReset);
        Assert.Equal(TimeSpan.Zero, engine.State.UsedScreen);
    }

    // ---- Insufficient rest warns and keeps the budget (requirement #6) ----

    [Fact]
    public void Unlock_AfterShortRest_KeepsBudgetAndWarns()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(60));
        engine.OnLocked(Base + TimeSpan.FromMinutes(60));

        var unlock = engine.OnUnlocked(Base + TimeSpan.FromMinutes(64)); // 4 min rest < 10 min

        Assert.False(unlock.BudgetReset);
        Assert.True(unlock.ShowWarning);
        // Partially recovered: 4 min rest × (60/10) = 24 min drained, 60 - 24 = 36.
        Assert.Equal(TimeSpan.FromMinutes(36), engine.State.UsedScreen);
        Assert.Equal(TimeSpan.FromMinutes(4), unlock.RestTaken);
    }

    [Fact]
    public void AfterShortRest_PartiallyRecovers_NoImmediateRelock_ThenRelocksWhenSpent()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(60));         // hit the limit
        engine.OnLocked(Base + TimeSpan.FromMinutes(60));
        engine.OnUnlocked(Base + TimeSpan.FromMinutes(64));   // 4 min rest -> recovered to 36

        // Back below the limit, so no instant re-lock when the user resumes.
        var soon = engine.Tick(Base + TimeSpan.FromMinutes(65));
        Assert.False(soon.ShouldLock);
        Assert.False(engine.IsOverBudget);

        // Once the recovered budget is used up, it correctly locks again.
        var later = engine.Tick(Base + TimeSpan.FromMinutes(89)); // 36 + 24 = 60
        Assert.True(later.ShouldLock);
    }

    [Fact]
    public void Unlock_WhileNotResting_IsNoOpWithoutWarning()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(10));

        var unlock = engine.OnUnlocked(Base + TimeSpan.FromMinutes(11));

        Assert.False(unlock.BudgetReset);
        Assert.False(unlock.ShowWarning);
        Assert.Equal(TimeSpan.FromMinutes(10), engine.State.UsedScreen);
    }

    // ---- Locking captures the in-flight active slice ----

    [Fact]
    public void OnLocked_CountsActiveTimeSinceLastTick()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(10));

        engine.OnLocked(Base + TimeSpan.FromMinutes(25)); // 15 more active minutes before lock

        Assert.Equal(TimeSpan.FromMinutes(25), engine.State.UsedScreen);
        Assert.Equal(SessionPhase.Resting, engine.State.Phase);
    }

    [Fact]
    public void RestTime_DoesNotCountAsScreenTime()
    {
        var engine = NewEngine();
        engine.OnLocked(Base + TimeSpan.FromMinutes(5));  // 5 min active, then locked
        engine.Tick(Base + TimeSpan.FromMinutes(30));     // ticks while resting must not accrue
        engine.OnUnlocked(Base + TimeSpan.FromMinutes(8)); // (already unlocked path)

        Assert.True(engine.State.UsedScreen <= TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));
    }

    // ---- Daily reset ----

    [Fact]
    public void Tick_OnNewDay_ResetsBudget()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(40));

        var nextDay = new DateTimeOffset(2026, 6, 19, 8, 0, 0, TimeSpan.Zero);
        var result = engine.Tick(nextDay);

        Assert.Equal(TimeSpan.Zero, engine.State.UsedScreen);
        Assert.Equal(new DateOnly(2026, 6, 19), engine.State.Day);
        Assert.False(result.ShouldLock);
    }

    [Fact]
    public void Unlock_WhenNewDayStartedDuringRest_ResetsRegardlessOfRestLength()
    {
        var engine = NewEngine(now: new DateTimeOffset(2026, 6, 18, 23, 50, 0, TimeSpan.Zero));
        engine.Tick(new DateTimeOffset(2026, 6, 18, 23, 55, 0, TimeSpan.Zero));
        engine.OnLocked(new DateTimeOffset(2026, 6, 18, 23, 58, 0, TimeSpan.Zero));

        // Only 4 minutes of rest (< 10), but the day rolled over.
        var unlock = engine.OnUnlocked(new DateTimeOffset(2026, 6, 19, 0, 2, 0, TimeSpan.Zero));

        Assert.True(unlock.BudgetReset);
        Assert.False(unlock.ShowWarning);
        Assert.Equal(TimeSpan.Zero, engine.State.UsedScreen);
    }

    // ---- Downtime is not billed (MaxActiveGap clamp) ----

    [Fact]
    public void Tick_WithLongGapWhileActive_ClampsToMaxActiveGap()
    {
        var engine = NewEngine(Settings(maxGapMinutes: 1));

        // App was asleep/closed for an hour while unlocked; only 1 minute should count.
        engine.Tick(Base + TimeSpan.FromHours(1));

        Assert.Equal(TimeSpan.FromMinutes(1), engine.State.UsedScreen);
    }

    [Fact]
    public void Tick_WithBackwardsClock_DoesNotReduceUsedScreen()
    {
        var engine = NewEngine();
        engine.Tick(Base + TimeSpan.FromMinutes(20));

        engine.Tick(Base + TimeSpan.FromMinutes(19)); // clock went backwards

        Assert.Equal(TimeSpan.FromMinutes(20), engine.State.UsedScreen);
    }

    // ---- Persistence round-trip (requirement #6 across restarts) ----

    [Fact]
    public void State_CanBeRestored_AndContinues()
    {
        var first = NewEngine();
        first.Tick(Base + TimeSpan.FromMinutes(45));
        TimerState saved = first.State.Clone();

        // Simulate app restart 5 minutes later, restoring persisted state.
        var resumeAt = Base + TimeSpan.FromMinutes(50);
        var restored = new ScreenTimeEngine(Settings(), resumeAt, saved);

        Assert.Equal(TimeSpan.FromMinutes(45), restored.State.UsedScreen);

        var result = restored.Tick(Base + TimeSpan.FromMinutes(51));
        Assert.True(result.UsedScreen > TimeSpan.FromMinutes(45));
    }

    // ---- Settings validation ----

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-5, 10)]
    [InlineData(60, 0)]
    [InlineData(60, -1)]
    public void Settings_Validate_RejectsNonPositiveDurations(double screen, double rest)
    {
        var settings = new TimerSettings
        {
            ScreenLimit = TimeSpan.FromMinutes(screen),
            RestLimit = TimeSpan.FromMinutes(rest),
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => settings.Validate());
    }

    [Fact]
    public void Constructor_RejectsInvalidSettings()
    {
        var bad = new TimerSettings { ScreenLimit = TimeSpan.Zero, RestLimit = TimeSpan.FromMinutes(10) };
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenTimeEngine(bad, Base));
    }
}
