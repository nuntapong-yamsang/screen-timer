# Screen Timer

A screen-time / rest-break enforcement app. Windows first; macOS, Linux, and cloud sync planned.

📖 **End-user instructions: [docs/USER_GUIDE.md](docs/USER_GUIDE.md)**

## Status

Windows app is functional and runs in the system tray: core state machine, Windows
session/lock adapter, auto-start, JSON persistence, and the Avalonia tray UI + popups.
Cross-platform adapters and cloud sync are future work.

## Design

| Concern | Choice |
|---|---|
| Runtime | .NET 8 / C# |
| UI (planned) | Avalonia (tray + settings window) |
| Local storage (planned) | SQLite |
| Cloud (planned) | ASP.NET Core Web API + PostgreSQL |

The solution is split so the platform-specific pieces stay swappable:

```
src/ScreenTimer.Core      # pure state machine + orchestrator — no OS calls, no clock reads
src/ScreenTimer.Windows   # P/Invoke: LockWorkStation, SystemEvents session events, Run key
src/ScreenTimer.App       # Avalonia tray app: tray menu, settings window, popups, JSON storage
tests/ScreenTimer.Core.Tests
```

The Core also hosts `ScreenTimeService` (the orchestrator) behind interfaces (`IClock`,
`IScreenController`, `IAutoStartManager`, `IStateStore`), so the whole runtime is unit-tested with
fakes and the Windows pieces stay thin.

## Run it

```bash
dotnet run --project src/ScreenTimer.App
```

The app lives in the system tray (no main window). Right-click the tray icon for **Settings…**
(durations, manifesto, auto-start) and **Exit**. Settings and timer state are stored as JSON under
`%APPDATA%\ScreenTimer\`.

## How the core works

`ScreenTimeEngine` is a deterministic state machine. It never reads the wall clock or touches the
OS — the host passes the current time in and acts on the returned results. Two phases:

- **Active** (unlocked): `Tick(now)` accumulates screen time. When the remaining budget first drops to
  the warning lead (default 1 min, `TimerSettings.LockWarningLead`, 0 = off) it returns
  `LockWarningImminent = true` once for a "locks soon" popup; when the budget is reached it returns
  `ShouldLock = true` once and the host locks the workstation (**req #4**).
- **Resting** (locked): the budget **continuously recovers** while the screen is locked, draining at
  `ScreenLimit / RestLimit` (e.g. 60/10 = 6 min of budget per minute locked). So a full rest of one
  rest limit fully recovers a full screen limit, and a shorter rest recovers proportionally — recovery
  happens on **any** lock, even before the budget is used up. On `OnUnlocked(now)`:
  - rest ≥ limit → budget is reset to zero (**req #5**)
  - rest < limit → budget is left at its partially-recovered value and `ShowWarning = true` (**req #6**).
    Because it recovered below the limit, the user isn't re-locked immediately; the screen locks again
    only once they burn back through the recovered budget.

## Settings & manifesto

`AppSettings` is the persistable configuration the UI edits:

- **`Timer`** — screen/rest durations. `TimerSettings.Recommended` provides best-practice defaults
  (60 min screen / 10 min rest, the "short break every hour" guideline) so a fresh install is
  immediately healthy.
- **`Manifesto`** — a library of motivational statements (`Manifestos.Presets`) the user picks from
  or extends with their own (`Add` / `Select` / `AddAndSelect`). `Selected` is the text shown in the
  lock/warning popup.
- **`AutoStartOnLogin`** — toggles the Windows Run-key auto-start (acted on by the Windows adapter).

**Popup contract (feature #2):** when the engine returns `ShouldLock` (screen locks at the limit) or
`ShowWarning` (login during an insufficient rest), the host displays `AppSettings.PopupMessage`
(the selected manifesto).

## Meetings & email notification

- **No-lock during meetings:** `AppSettings.Meetings` holds `MeetingBlock`s (recurring weekdays or a
  one-off date, with a start/end time). While a block is active the engine **pauses** the screen-time
  budget and never locks — so an online meeting is never interrupted. A lock that was due is deferred
  until the meeting ends. Edit these in Settings → **Meetings**.
- **"Rest is over" email:** the engine raises a one-shot signal the moment a rest reaches the rest
  limit while still locked; the app then emails you via Gmail SMTP. Configure it in Settings →
  **Email** (Gmail address + an **app password**, not your login password). The app password is
  encrypted at rest with Windows DPAPI — never stored in plaintext. Use **Send test email** to verify.

## Other rules baked in

- **Daily reset** — the budget also resets at the start of each calendar day.
- **Crash/reboot safe** — `TimerState` is a serializable POCO; persist it after every call so an
  unfinished budget survives a restart.
- **Downtime not billed** — a long gap between ticks (app asleep/closed while unlocked) is clamped
  by `MaxActiveGap`, so time the app wasn't running isn't counted as screen time.

Mapping to the spec: #1 `ScreenLimit`, #2 `RestLimit`, #3 auto-start (Run key via
`WindowsAutoStartManager`), #4 auto-lock (`WindowsScreenController.LockWorkStation`), #5 reset on
adequate rest, #6 warn + keep budget, #7 the Core/adapter split (Windows done; others pluggable).

## Build & test

Requires the .NET 8 SDK.

```bash
dotnet test
```
# screen-timer
