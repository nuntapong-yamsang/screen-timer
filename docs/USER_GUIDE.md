# Screen Timer — User Guide

Screen Timer helps you take regular breaks from the screen. It tracks how long you've been using
your PC, locks the screen when you've used your limit, and lets your "screen-time budget" recover
while you rest. It also shows motivational manifestos, avoids interrupting online meetings, and can
email you when your rest is over.

---

## 1. Installing and launching

The app runs from the system tray (there's no big main window — just a small countdown window you
can open).

**To start it:** double-click the **Screen Timer** shortcut on your desktop.

A blue clock icon appears in the system tray (bottom-right of the taskbar). On Windows 11 it may be
hidden under the **`^` ("show hidden icons")** arrow — click that to find it, and you can drag it
onto the visible taskbar.

> **Requirements:** the .NET 8 runtime must be installed. The app launches through the Microsoft-
> signed .NET host so that **Smart App Control** allows it (the app's own `.exe` is unsigned and
> would otherwise be blocked). This is handled by the `run.vbs` launcher the shortcut points to.

**To quit:** right-click the tray icon → **Exit**.

---

## 2. The tray icon

Hover the icon to see your status (e.g. *"42 min left"*, *"Resting…"*, *"In meeting — paused"*).

Right-click for the menu:

| Item | What it does |
|------|--------------|
| *(status line)* | Current state at a glance |
| **Show countdown…** | Opens the countdown window (see below) |
| **Disable timer / Enable timer** | Turns the timer off or on (see below) |
| **Settings…** | Opens settings |
| **Exit** | Quits the app |

**Left-click** the icon to open the countdown window.

---

## 3. The countdown window

Shows a live, once-per-second countdown of your remaining screen time, the current phase
(*Screen time remaining* / *Resting — recovering* / *Meeting in progress — timer paused* /
*Over budget* / *Timer disabled*), a usage bar, and how many minutes you've used out of your limit.
There's a **Disable timer / Enable timer** button and a **Settings…** button.

### Disabling the timer
Click **Disable timer** (in the countdown window or the tray menu) to switch the timer off
completely — no screen time is counted, and no warnings or locks happen. The status shows
*Disabled*. Click **Enable timer** to turn it back on; it resumes from where it left off (the
disabled period isn't counted). This choice is remembered across restarts, so if you disable it,
remember to re-enable it later.

---

## 4. Settings

Open **Settings…** from the tray. Settings are organized into tabs.

### Timer
- **Screen-time limit (minutes)** — how long you can use the screen before it locks.
- **Rest time (minutes)** — how long a full rest takes.
- **Warn before lock (minutes, 0 = off)** — how far ahead to show the "locks soon" popup (default 1).

### Manifesto
A list of short motivational statements. Pick the one shown in the break/warning popups, or type
your own and click **Add** to add and select it.

### Meetings
Time windows during which the screen **won't** lock (so online meetings aren't interrupted). During
a meeting your screen-time budget is **paused** (it doesn't count down).

To add a meeting:
1. Enter a **Title**, **Start** and **End** time (24-hour `HH:mm`, e.g. `09:00` and `09:30`).
2. Choose recurrence:
   - **Recurring:** tick the weekdays it repeats on (leave all unticked = every day).
   - **One-time:** tick **"One-time meeting on a specific date"** and pick the **date**.
3. Click **Add meeting**.

Select a meeting in the list and click **Remove selected** to delete it.

> **One-time meetings are removed automatically** once they have ended — you don't need to clean
> them up.

### Email
Get an email when your rest is over (so you know you can come back).

1. Tick **"Email me when my rest is over"**.
2. Enter your **Gmail address**.
3. Enter a **Gmail App Password** (16 characters) — **not** your normal password. See
   [Setting up the Gmail app password](#setting-up-the-gmail-app-password) below.
4. Optionally set **Send to** (defaults to your own address).
5. Click **Send test email** to confirm it works (you should see a green "Sent!").

> Your app password is stored **encrypted** on disk (Windows DPAPI, per-user) — never in plain text.

### Startup
- **Start automatically when I log in.** Note: under the current launch method this checkbox isn't
  the recommended way to auto-start — instead use a shortcut to the launcher in your Startup folder.
  Ask if you'd like this set up.

Click **Save** to apply, or **Cancel** to discard.

---

## 5. How it works

- **Screen-time budget.** While you use the PC, your used time climbs toward the screen-time limit.
- **Lock-soon warning.** When you reach the warning lead (default 1 minute left), a popup appears.
- **At the limit — your choice.** When you hit the limit, a manifesto popup appears with two buttons:
  **Lock & take a break** (locks the screen now) or **Continue working** (dismiss and keep going). It
  does **not** lock you out automatically. If you continue, you won't be prompted again until your
  budget recovers and you reach the limit afresh.
- **Recovery while locked.** While the screen is locked, your budget *recovers* (drains back down) at
  the rate `Screen limit ÷ Rest limit`. With 60/10, that's 6 minutes of budget recovered per minute
  locked — so a full 10-minute rest fully clears a 60-minute budget, and shorter rests recover
  proportionally. This happens on **any** lock, even before the limit is reached.
- **Coming back early.** If you return before a full rest, you get a warning and your budget keeps
  the partially-recovered value (you're not instantly re-locked; the screen locks again once you use
  the recovered budget back up).
- **Daily reset.** The budget also resets at the start of each new day.
- **Meetings.** During a scheduled meeting window the budget is paused and the screen never locks.
- **Rest-over email.** When your rest reaches the rest limit, you get the email (if configured).

---

## 6. Setting up the Gmail app password

Gmail no longer accepts your normal password over SMTP. You need an **app password**, which requires
2-Step Verification.

1. Turn on **2-Step Verification**: <https://myaccount.google.com/security>
2. Create an app password: <https://myaccount.google.com/apppasswords> → name it "Screen Timer" →
   **Create**.
3. Google shows a **16-character** code (e.g. `abcd efgh ijkl mnop`). Paste it into the **App
   password** field. (Spaces don't matter — they're stripped automatically.)
4. Keep server `smtp.gmail.com` and port `587`.

---

## 7. Troubleshooting

**"Smart App Control blocked this app."** The app must run through the signed .NET host. Launch it
via the **Screen Timer** desktop shortcut (which uses `run.vbs`), not by double-clicking the raw
`ScreenTimer.exe`.

**Test email fails with "Authentication Required" / "5.7.0".** You're not using a valid app password.
Follow [section 6](#setting-up-the-gmail-app-password). Make sure 2-Step Verification is actually on
and the password is the 16-character one.

**Test email fails with a connection/timeout error.** Something is blocking outbound port 587 (a
firewall, VPN, or network policy). Try a different network.

**The app isn't in the tray.** Click the `^` arrow near the clock to reveal hidden icons. If it's not
there at all, relaunch from the desktop shortcut.

**"This looks like an old version."** Always launch via the **Screen Timer** desktop shortcut, which
runs the current build from `C:\Users\nunta\Apps\ScreenTimer\app\`. Don't launch any loose
`ScreenTimer.exe` you may have lying around. Only one instance can run at a time.

---

## 8. Where your data is stored

Everything lives under `%APPDATA%\ScreenTimer\`:

| File | Contents |
|------|----------|
| `settings.json` | Your settings (durations, manifestos, meetings, email — password encrypted) |
| `state.json` | The live timer state (so progress survives a restart) |
| `log.txt` | Diagnostic log (e.g. email send results) |

Deleting these resets the app to defaults.
