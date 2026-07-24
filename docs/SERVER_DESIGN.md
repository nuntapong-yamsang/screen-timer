# Screen Timer — Server & Multi-User Design

This document describes the evolution of Screen Timer from a single-PC desktop app into a
**client + always-on server** system, so that notifications work even when the PC is off, settings
live centrally, and multiple users are supported.

## Decisions (locked)

| Topic | Decision |
|-------|----------|
| Notifications | **Push only, via self-hosted ntfy** (no email) |
| Microsoft sign-in | **Identity + `Calendars.Read` + `offline_access`**, accounts = **both personal & work** (`common`) |
| Calendar | Server auto-imports Outlook meetings as no-lock windows (in addition to manual ones) |
| Android app | **ntfy** (FOSS, self-hosted, HTTP-push) |
| Web UI | **Blazor** (ASP.NET Core, reuses `ScreenTimer.Core`) |
| Storage | **PostgreSQL** (source of truth); client caches for offline |
| Repo | **One public monorepo**; secrets never committed |
| Hosting | **Docker Compose** on Ubuntu `192.168.1.120` |
| Public access | **Cloudflare Tunnel** → `screentime.pveportal.com` |
| Multi-tenancy | Per-user isolation keyed by Entra object id |

## Why this shape

The PC can't notify after shutdown because today the logic runs on the PC. Moving the
**authoritative timer, config, and notifications to the always-on server** fixes that. The existing
`ScreenTimer.Core` engine is platform-agnostic .NET, so **the server runs the same engine** — no
rewrite of the core logic.

## Architecture

```
  ┌─ Windows client (existing Avalonia app + sync layer) ────────────────┐
  │  • local engine: lock screen + popups (works offline)                 │
  │  • reports lock/unlock/heartbeat events to server                     │
  │  • on shutdown/session-end, sends "away at T" before exiting          │
  │  • pulls config from server, caches locally                           │
  └───────────────┬───────────────────────────────────────────────────────┘
                  │ HTTPS + Entra access token
        Cloudflare Tunnel (cloudflared)  ──►  screentime.pveportal.com
                  │
  ┌───────────────▼─── Ubuntu 192.168.1.120 · Docker Compose ────────────┐
  │  screentime-server (ASP.NET Core Web API + Blazor UI)                 │
  │    • REST API for clients      • Blazor config UI                     │
  │    • Entra OIDC auth (Microsoft.Identity.Web)                         │
  │    • NotificationWorker (BackgroundService): schedule + send push     │
  │    • CalendarSyncWorker: Graph Calendars.Read → no-lock windows       │
  │  postgres   (users, devices, config, timer state, notif log, tokens)  │
  │  ntfy       (push server; server POSTs to per-user topic)             │
  │  cloudflared(public tunnel + TLS)                                     │
  └───────────────────────────────────┬───────────────────────────────────┘
                                       │ push
                               Android phone (ntfy app)

  Microsoft Entra ID (OIDC) — sign-in for both the Windows client and the web UI
```

## Shutdown-resilient notification flow

1. Client detects lock / session-end / shutdown and reports **"away at T"** to the server (with a
   heartbeat every ~60s as a fallback signal).
2. Server records the rest start and **schedules the "rest is over" push for `T + RestLimit`**.
3. The `NotificationWorker` fires the ntfy push at the scheduled time — **independent of PC power
   state**.
4. When the user returns and the client reports "unlocked at T2", the server computes the rest taken
   and updates the budget (full reset / partial recovery, same rules as today).

Fallback: if heartbeats stop without an explicit "away" event (hard power-off), the server treats the
last-seen time as the away time.

## Component responsibilities

- **Windows client** — the only piece that can lock the screen; keeps the local engine for instant,
  offline behavior; syncs events and config with the server. Local email is retired (server pushes).
- **Server API** — device registration, event ingestion (lock/unlock/heartbeat), config CRUD, all
  behind Entra-validated tokens with strict per-user scoping.
- **Web UI (Blazor)** — per-user config editor for the same values as the desktop settings (timer,
  rest, warn-before-lock, manifesto, manual meetings, enabled) plus device and notification setup.
- **NotificationWorker** — schedules and sends push via ntfy.
- **CalendarSyncWorker** — periodically reads the user's Outlook calendar and materializes meeting
  events as no-lock windows.

## Data model (initial)

- `User` (Entra oid, display name, created)
- `Device` (id, user, name, last-seen, ntfy topic)
- `Config` (user, screen/rest/warn durations, manifestos, enabled, manual meetings)
- `TimerState` (user/device, used, phase, rest-started-at, day, flags)
- `NotificationJob` (user, type, fire-at, sent-at, status)
- `CalendarMeeting` (user, source event id, start, end, title) — refreshed by sync
- `MsToken` (user, protected refresh token for background Graph calls)

## Auth flow

- **Web UI + client** authenticate via Entra OIDC (`common`), scopes:
  `openid profile email offline_access Calendars.Read`.
- API validates JWT bearer tokens; every request is scoped to the caller's user.
- `offline_access` yields a refresh token the server stores (encrypted) so `CalendarSyncWorker` can
  read the calendar in the background.

## Repository layout (monorepo, public)

```
src/ScreenTimer.Core          # shared engine + models (reused by client AND server)
src/ScreenTimer.Windows       # Windows adapter
src/ScreenTimer.App           # desktop client (+ new sync layer)
src/ScreenTimer.Server        # ASP.NET Core API + Blazor UI + workers   (NEW)
src/ScreenTimer.Contracts     # shared DTOs for the client/server API     (NEW)
deploy/                       # docker-compose.yml, cloudflared config, .env.example  (NEW)
installer/                    # Inno Setup script + first-run OAuth wizard (NEW)
docs/
```

**Secret hygiene (public repo):** never commit the Entra client secret, DB password, Cloudflare
tunnel token, or ntfy credentials. Use a gitignored `deploy/.env` with a committed
`deploy/.env.example`, and Docker secrets.

## Deployment (Docker Compose on 192.168.1.120)

Services: `server`, `postgres`, `ntfy`, `cloudflared`. TLS and the public hostname are handled by
Cloudflare; no inbound ports opened on the home network. Optionally add **Cloudflare Access** in
front for a second auth gate, plus rate limiting.

## Windows installer (#10)

**Inno Setup** installer that:
1. installs the client (signed, to avoid the Smart App Control issue), 
2. runs a first-run wizard capturing the server URL,
3. opens the browser for Microsoft sign-in (OIDC **auth code + PKCE**, loopback redirect),
4. stores the token and registers the device with the server.

## What you'll need to provision

- An **Entra app registration** (`common` audience; redirect URIs for the web UI and the client
  loopback; scopes above) → gives a client id (and a secret for the web/confidential part).
- A **Cloudflare tunnel** for `screentime.pveportal.com` (tunnel token + DNS route).
- The **ntfy Android app** on your phone, subscribed to your topic.
- Docker + Docker Compose on the Ubuntu server.

## Phased delivery plan

1. **Server foundation** ✅ *(done)* — ASP.NET Core (`src/ScreenTimer.Server`), shared DTOs
   (`src/ScreenTimer.Contracts`), PostgreSQL + EF Core models & initial migration, health endpoints,
   reuse of `ScreenTimer.Core`, and `deploy/docker-compose.yml` (server + postgres). See
   `deploy/README.md`.
2. **Auth** — Entra OIDC (`common`, identity + Calendars.Read + offline_access), per-user isolation.
3. **Web UI** — Blazor config editor (all current settings, per user).
4. **Client sync** — desktop app reports events + pulls config; retire local email.
5. **Push notifications** — ntfy container + `NotificationWorker` (schedule/send), device→topic setup.
6. **Calendar import** — `CalendarSyncWorker` (Graph) → no-lock windows.
7. **Cloudflare Tunnel** — `cloudflared` → `screentime.pveportal.com` (+ optional Access).
8. **Installer** — Inno Setup + first-run OAuth wizard.

Recommended start: Phases 1–2 (server + auth), which everything else builds on.
