using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class ScreenTimeServiceTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 6, 18, 9, 0, 0, TimeSpan.Zero);
        public void Advance(TimeSpan by) => Now += by;
    }

    private sealed class FakeController : IScreenController
    {
        public int LockCount { get; private set; }
        public event EventHandler? SessionLocked;
        public event EventHandler? SessionUnlocked;

        // Simulate the OS: locking fires the lock event, as Windows would.
        public void Lock()
        {
            LockCount++;
            SessionLocked?.Invoke(this, EventArgs.Empty);
        }

        public void RaiseUnlocked() => SessionUnlocked?.Invoke(this, EventArgs.Empty);
        public void RaiseManualLock() => SessionLocked?.Invoke(this, EventArgs.Empty);
    }

    private sealed class FakeStateStore : IStateStore
    {
        public TimerState? Saved { get; private set; }
        public int SaveCount { get; private set; }
        public TimerState? Load() => Saved;
        public void Save(TimerState state)
        {
            Saved = state.Clone();
            SaveCount++;
        }
    }

    private static AppSettings Settings(double screenMin = 60, double restMin = 10, string manifesto = "Rest your eyes.")
        => new()
        {
            Timer = new TimerSettings
            {
                ScreenLimit = TimeSpan.FromMinutes(screenMin),
                RestLimit = TimeSpan.FromMinutes(restMin),
                MaxActiveGap = TimeSpan.FromHours(2),
            },
            Manifesto = ManifestoSettings.Default.AddAndSelect(manifesto),
        };

    private static (ScreenTimeService svc, FakeClock clock, FakeController ctrl, FakeStateStore store) NewService(
        AppSettings? settings = null)
    {
        var clock = new FakeClock();
        var ctrl = new FakeController();
        var store = new FakeStateStore();
        var svc = new ScreenTimeService(settings ?? Settings(), ctrl, clock, store);
        svc.Start();
        return (svc, clock, ctrl, store);
    }

    [Fact]
    public void Poll_RaisesLockPrompt_WithoutAutoLocking_WhenBudgetReached()
    {
        var (svc, clock, ctrl, _) = NewService();
        string? shown = null;
        svc.LockPrompt += m => shown = m;

        clock.Advance(TimeSpan.FromMinutes(60));
        svc.Poll();

        Assert.Equal("Rest your eyes.", shown);
        Assert.Equal(0, ctrl.LockCount);                 // no automatic lock — the user decides
        Assert.Equal(SessionPhase.Active, svc.Status.Phase);

        // When the user chooses to take the break, the host calls Lock().
        svc.Lock();
        Assert.Equal(1, ctrl.LockCount);
        Assert.Equal(SessionPhase.Resting, svc.Status.Phase);
    }

    [Fact]
    public void Poll_RaisesLockPromptOnce_ForSameBudget()
    {
        var (svc, clock, _, _) = NewService();
        int prompts = 0;
        svc.LockPrompt += _ => prompts++;

        clock.Advance(TimeSpan.FromMinutes(60));
        svc.Poll();                              // prompt
        clock.Advance(TimeSpan.FromMinutes(2));  // still over budget, kept working
        svc.Poll();

        Assert.Equal(1, prompts);
    }

    [Fact]
    public void Unlock_AfterAdequateRest_RaisesRested_AndResetsBudget()
    {
        var (svc, clock, ctrl, _) = NewService();
        bool rested = false;
        svc.Rested += () => rested = true;

        clock.Advance(TimeSpan.FromMinutes(60));
        svc.Poll();                              // prompt
        svc.Lock();                              // user takes the break
        clock.Advance(TimeSpan.FromMinutes(15)); // 15 min rest >= 10
        ctrl.RaiseUnlocked();

        Assert.True(rested);
        Assert.Equal(TimeSpan.Zero, svc.Status.Used);
        Assert.False(svc.Status.IsOverBudget);
    }

    [Fact]
    public void Unlock_AfterShortRest_Warns_AndPartiallyRecovers()
    {
        var (svc, clock, ctrl, _) = NewService();
        string? warning = null;
        svc.RestWarning += m => warning = m;

        clock.Advance(TimeSpan.FromMinutes(60));
        svc.Poll();                             // prompt at 60
        svc.Lock();                             // user takes the break
        clock.Advance(TimeSpan.FromMinutes(3)); // 3 min rest < 10 -> recovers 18
        ctrl.RaiseUnlocked();

        Assert.Equal("Rest your eyes.", warning);
        Assert.False(svc.Status.IsOverBudget);                      // recovered below the limit
        Assert.Equal(TimeSpan.FromMinutes(42), svc.Status.Used);    // 60 - 3×6 = 42
    }

    [Fact]
    public void ManualLock_CountsAsRest_AndCanResetBudget()
    {
        var (svc, clock, ctrl, _) = NewService();
        clock.Advance(TimeSpan.FromMinutes(30));
        ctrl.RaiseManualLock();                  // user pressed Win+L
        clock.Advance(TimeSpan.FromMinutes(12)); // adequate rest
        ctrl.RaiseUnlocked();

        Assert.Equal(TimeSpan.Zero, svc.Status.Used);
    }

    [Fact]
    public void Poll_PersistsStateEveryTime()
    {
        var (svc, clock, _, store) = NewService();
        clock.Advance(TimeSpan.FromMinutes(5));
        svc.Poll();

        Assert.True(store.SaveCount > 0);
        Assert.NotNull(store.Saved);
    }

    [Fact]
    public void NewService_RestoresPersistedState()
    {
        var clock = new FakeClock();
        var ctrl = new FakeController();
        var store = new FakeStateStore();
        store.Save(new TimerState
        {
            UsedScreen = TimeSpan.FromMinutes(45),
            Phase = SessionPhase.Active,
            Day = DateOnly.FromDateTime(clock.Now.DateTime),
            LastTick = clock.Now,
        });

        var svc = new ScreenTimeService(Settings(), ctrl, clock, store);

        Assert.Equal(TimeSpan.FromMinutes(45), svc.Status.Used);
    }

    [Fact]
    public void UpdateSettings_KeepsProgress_AndUsesNewManifesto()
    {
        var (svc, clock, ctrl, _) = NewService();
        clock.Advance(TimeSpan.FromMinutes(30));
        svc.Poll();

        svc.UpdateSettings(Settings(screenMin: 90, manifesto: "New mantra."));

        Assert.Equal(TimeSpan.FromMinutes(30), svc.Status.Used); // progress preserved
        Assert.Equal("New mantra.", svc.Settings.PopupMessage);
    }

    [Fact]
    public void Dispose_StopsHandlingSessionEvents()
    {
        var (svc, clock, ctrl, store) = NewService();
        svc.Dispose();
        int before = store.SaveCount;

        ctrl.RaiseUnlocked(); // should be ignored after dispose

        Assert.Equal(before, store.SaveCount);
    }
}
