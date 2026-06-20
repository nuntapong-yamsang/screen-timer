using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class RecoveryTests
{
    private static readonly DateTimeOffset Base = new(2026, 6, 18, 9, 0, 0, TimeSpan.Zero);

    private static TimerSettings Settings(double screenMin = 60, double restMin = 10) => new()
    {
        ScreenLimit = TimeSpan.FromMinutes(screenMin),
        RestLimit = TimeSpan.FromMinutes(restMin),
        MaxActiveGap = TimeSpan.FromHours(4),
    };

    [Fact]
    public void Recovery_DrainsAtScreenOverRestRate()
    {
        var engine = new ScreenTimeEngine(Settings(60, 10), Base); // rate = 6 min budget / min locked
        engine.Tick(Base + TimeSpan.FromMinutes(60));   // used = 60
        engine.OnLocked(Base + TimeSpan.FromMinutes(60));

        engine.Tick(Base + TimeSpan.FromMinutes(65));   // 5 min locked -> 30 min drained

        Assert.Equal(TimeSpan.FromMinutes(30), engine.State.UsedScreen);
    }

    [Fact]
    public void Recovery_HappensEvenWhenNotOverBudget()
    {
        // The user's request: recover on lock "even though the screen time is not over".
        var engine = new ScreenTimeEngine(Settings(60, 10), Base);
        engine.Tick(Base + TimeSpan.FromMinutes(30));   // used = 30 (well under the limit)
        engine.OnLocked(Base + TimeSpan.FromMinutes(30));

        engine.Tick(Base + TimeSpan.FromMinutes(33));   // 3 min locked -> 18 drained -> 12

        Assert.Equal(TimeSpan.FromMinutes(12), engine.State.UsedScreen);
    }

    [Fact]
    public void Recovery_FullRestLimit_FullyRecovers()
    {
        var engine = new ScreenTimeEngine(Settings(60, 10), Base);
        engine.Tick(Base + TimeSpan.FromMinutes(60));
        engine.OnLocked(Base + TimeSpan.FromMinutes(60));

        engine.Tick(Base + TimeSpan.FromMinutes(70));   // exactly one rest limit -> back to zero

        Assert.Equal(TimeSpan.Zero, engine.State.UsedScreen);
    }

    [Fact]
    public void Recovery_NeverGoesBelowZero()
    {
        var engine = new ScreenTimeEngine(Settings(60, 10), Base);
        engine.Tick(Base + TimeSpan.FromMinutes(30));
        engine.OnLocked(Base + TimeSpan.FromMinutes(30));

        engine.Tick(Base + TimeSpan.FromMinutes(60));   // way more rest than needed

        Assert.Equal(TimeSpan.Zero, engine.State.UsedScreen);
    }

    [Fact]
    public void Recovery_RespectsConfiguredRatio()
    {
        var engine = new ScreenTimeEngine(Settings(40, 20), Base); // rate = 2 min budget / min locked
        engine.Tick(Base + TimeSpan.FromMinutes(40));   // used = 40
        engine.OnLocked(Base + TimeSpan.FromMinutes(40));

        engine.Tick(Base + TimeSpan.FromMinutes(50));   // 10 min locked × 2 = 20 drained -> 20

        Assert.Equal(TimeSpan.FromMinutes(20), engine.State.UsedScreen);
    }

    [Fact]
    public void Recovery_BelowLimit_AllowsLockToFireAgain()
    {
        var engine = new ScreenTimeEngine(Settings(60, 10), Base);
        engine.Tick(Base + TimeSpan.FromMinutes(60));   // lock fires (LockRequested set)
        engine.OnLocked(Base + TimeSpan.FromMinutes(60));
        engine.Tick(Base + TimeSpan.FromMinutes(62));   // 2 min -> drained 12 -> 48 (below limit)
        engine.OnUnlocked(Base + TimeSpan.FromMinutes(62));

        // Resume and climb back to the limit -> a fresh lock must fire.
        var result = engine.Tick(Base + TimeSpan.FromMinutes(74)); // 48 + 12 = 60
        Assert.True(result.ShouldLock);
    }
}
