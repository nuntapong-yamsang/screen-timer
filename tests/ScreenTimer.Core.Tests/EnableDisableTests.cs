using Xunit;
using ScreenTimer.Core;

namespace ScreenTimer.Core.Tests;

public class EnableDisableTests
{
    private static readonly DateTimeOffset Base = new(2026, 6, 18, 9, 0, 0, TimeSpan.Zero);

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset Now { get; set; } = Base;
        public void Advance(TimeSpan by) => Now += by;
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

    private static AppSettings Settings(bool enabled = true) => new()
    {
        Timer = new TimerSettings
        {
            ScreenLimit = TimeSpan.FromMinutes(60),
            RestLimit = TimeSpan.FromMinutes(10),
            MaxActiveGap = TimeSpan.FromHours(4),
        },
        TimerEnabled = enabled,
    };

    private static (ScreenTimeService svc, FakeClock clock, FakeController ctrl) New(bool enabled = true)
    {
        var clock = new FakeClock();
        var ctrl = new FakeController();
        var svc = new ScreenTimeService(Settings(enabled), ctrl, clock, new NullStateStore());
        svc.Start();
        return (svc, clock, ctrl);
    }

    [Fact]
    public void Disabled_DoesNotAccumulateOrLock()
    {
        var (svc, clock, ctrl) = New(enabled: false);
        int prompts = 0;
        svc.LockPrompt += _ => prompts++;

        clock.Advance(TimeSpan.FromMinutes(120));
        svc.Poll();

        Assert.Equal(TimeSpan.Zero, svc.Status.Used);
        Assert.Equal(0, ctrl.LockCount);
        Assert.Equal(0, prompts);
        Assert.False(svc.Status.Enabled);
    }

    [Fact]
    public void SetEnabled_RaisesSettingsChanged_AndUpdatesState()
    {
        var (svc, _, _) = New(enabled: true);
        AppSettings? saved = null;
        svc.SettingsChanged += s => saved = s;

        svc.SetEnabled(false);

        Assert.False(svc.IsEnabled);
        Assert.False(svc.Status.Enabled);
        Assert.NotNull(saved);
        Assert.False(saved!.TimerEnabled);
    }

    [Fact]
    public void SetEnabled_NoOp_WhenAlreadyInThatState()
    {
        var (svc, _, _) = New(enabled: true);
        bool raised = false;
        svc.SettingsChanged += _ => raised = true;

        svc.SetEnabled(true);

        Assert.False(raised);
    }

    [Fact]
    public void ReEnabling_DoesNotBillThePausedGap()
    {
        var (svc, clock, _) = New(enabled: true);

        clock.Advance(TimeSpan.FromMinutes(10));
        svc.Poll();                                   // used = 10
        Assert.Equal(TimeSpan.FromMinutes(10), svc.Status.Used);

        svc.SetEnabled(false);
        clock.Advance(TimeSpan.FromMinutes(100));      // long pause
        svc.Poll();                                    // disabled -> not counted
        svc.SetEnabled(true);

        clock.Advance(TimeSpan.FromMinutes(5));
        svc.Poll();                                    // used = 10 + 5, not 10 + 100 + 5

        Assert.Equal(TimeSpan.FromMinutes(15), svc.Status.Used);
    }
}
