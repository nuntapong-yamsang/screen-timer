using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class LockWarningTests
{
    private static readonly DateTimeOffset Base = new(2026, 6, 18, 9, 0, 0, TimeSpan.Zero);

    private static TimerSettings Settings(double screenMin = 60, double restMin = 10, double warnMin = 1) => new()
    {
        ScreenLimit = TimeSpan.FromMinutes(screenMin),
        RestLimit = TimeSpan.FromMinutes(restMin),
        LockWarningLead = TimeSpan.FromMinutes(warnMin),
        MaxActiveGap = TimeSpan.FromHours(4),
    };

    [Fact]
    public void Warning_FiresOnce_WhenOneMinuteRemains()
    {
        var engine = new ScreenTimeEngine(Settings(), Base);

        var before = engine.Tick(Base + TimeSpan.FromMinutes(58)); // 2 min left -> no warning
        var at = engine.Tick(Base + TimeSpan.FromMinutes(59));     // 1 min left -> warn
        var after = engine.Tick(Base + TimeSpan.FromSeconds(59 * 60 + 30)); // 30s left -> already warned

        Assert.False(before.LockWarningImminent);
        Assert.True(at.LockWarningImminent);
        Assert.False(after.LockWarningImminent);
    }

    [Fact]
    public void Warning_DoesNotFire_WhenDisabled()
    {
        var engine = new ScreenTimeEngine(Settings(warnMin: 0), Base);
        var result = engine.Tick(Base + TimeSpan.FromSeconds(59 * 60 + 30));
        Assert.False(result.LockWarningImminent);
    }

    [Fact]
    public void Warning_DoesNotFire_DuringMeeting()
    {
        var engine = new ScreenTimeEngine(Settings(), Base);
        engine.Tick(Base + TimeSpan.FromMinutes(58));
        var result = engine.Tick(Base + TimeSpan.FromMinutes(59), inMeeting: true);
        Assert.False(result.LockWarningImminent);
    }

    [Fact]
    public void Warning_ReArms_AfterRecoveryBelowLead()
    {
        var engine = new ScreenTimeEngine(Settings(), Base);
        engine.Tick(Base + TimeSpan.FromMinutes(59)); // warns (1 min left)

        // Lock briefly, recover below the limit, then climb back to the lead again.
        engine.OnLocked(Base + TimeSpan.FromMinutes(59));
        engine.OnUnlocked(Base + TimeSpan.FromSeconds(59 * 60 + 30)); // 30s rest -> recovers 3 min -> 56 used
        engine.Tick(Base + TimeSpan.FromMinutes(62));                 // 58.5 used, 1.5 min left -> re-arm
        var again = engine.Tick(Base + TimeSpan.FromMinutes(63));     // 59.5 used, 0.5 min left -> warn again

        Assert.True(again.LockWarningImminent);
    }

    [Fact]
    public void Warning_NotEmittedExactlyAtZero()
    {
        // If a single big tick jumps straight to the limit, it locks rather than warns.
        var engine = new ScreenTimeEngine(Settings(), Base);
        var result = engine.Tick(Base + TimeSpan.FromMinutes(60)); // 0 left
        Assert.False(result.LockWarningImminent);
        Assert.True(result.ShouldLock);
    }
}
