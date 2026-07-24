# Screen Timer — Provisioning & Deployment Handoff

**Audience:** the person who holds the credentials (server SSH, Microsoft/Entra, Cloudflare, GitHub).
**Purpose:** perform the access/secret-dependent setup that can't be done from the chat assistant,
then hand a small set of **non-secret** identifiers back so development can continue.

> **Golden rule:** secrets (passwords, client secrets, tunnel tokens, refresh tokens) go **only** onto
> the server in a gitignored `.env` (or Docker secrets). They must **never** be committed to the
> public repo or pasted into the chat. Only the *non-secret identifiers* listed in
> [§6 Values to hand back](#6-values-to-hand-back) should be shared back.

---

## 0. Context (what this project is)

Screen Timer is a screen-time / rest-break app. It started as a Windows desktop app and is evolving
into a **client + always-on server** so notifications work even when the PC is off.

- **Full architecture:** `docs/SERVER_DESIGN.md`
- **Language/stack:** .NET 8 everywhere. Server = ASP.NET Core + EF Core + PostgreSQL. Web UI (later)
  = Blazor. Push (later) = self-hosted **ntfy**. Auth = **Microsoft Entra OIDC** (`common`).
- **Server host:** Ubuntu at `192.168.1.120` (Docker).
- **Public URL (via Cloudflare Tunnel):** `screentime.pveportal.com`.
- **Repo:** public GitHub monorepo — **URL: `<FILL IN — the public repo URL>`**.
- **Dev machine repo path (Windows):** `C:\Users\nunta\Data\source-code\personal\screen-timer`.

**Current status:** *Phase 1 (server foundation) is code-complete and builds.* The remaining phases
are auth, web UI, client sync, push, calendar import, Cloudflare tunnel, and the Windows installer.

---

## 1. TASK — Deploy Phase 1 on the Ubuntu server (needed now)

Requires: SSH to `192.168.1.120`, Docker + Docker Compose installed, and a strong DB password.

```bash
# On 192.168.1.120
git clone <FILL IN — public repo URL> screen-timer
cd screen-timer/deploy

cp .env.example .env
#  edit .env and set a strong POSTGRES_PASSWORD  (SECRET — stays on the server)
nano .env

docker compose up -d --build

# verify
curl http://localhost:8080/health        # expect: {"status":"ok","service":"screentime-server",...}
curl http://localhost:8080/health/db     # expect: {"status":"ok","service":"postgres",...}
curl http://localhost:8080/api/config/default
```

**Success =** both health endpoints return `"status":"ok"`. If `/health/db` is not ok, run
`docker compose logs server` and `docker compose logs postgres`.

**Secret produced here:** `POSTGRES_PASSWORD` → lives only in `/…/screen-timer/deploy/.env` on the box.

---

## 2. TASK — Register the app in Microsoft Entra (unblocks Phase 2: sign-in)

Requires: a Microsoft account that can create app registrations (portal: <https://entra.microsoft.com>).

1. **Entra admin center** → **Applications → App registrations → New registration**.
2. **Name:** `Screen Timer`.
3. **Supported account types:** *Accounts in any organizational directory (any Entra tenant –
   multitenant) **and** personal Microsoft accounts* — this is the `common` audience.
4. **Register.**
5. **Add platforms** (Authentication → Add a platform):
   - **Web** → redirect URIs:
     - `https://screentime.pveportal.com/signin-oidc`
     - (optional local dev) `https://localhost:8443/signin-oidc`
     - Front-channel logout URL (optional): `https://screentime.pveportal.com/signout-callback-oidc`
     - Leave **Implicit grant** unchecked (we use the auth-code flow).
   - **Mobile and desktop applications** (for the Windows client/installer, PKCE loopback) →
     redirect URI: `http://localhost` and check the MSAL `nativeclient` option if offered.
6. **Authentication → Advanced settings → Allow public client flows: Yes** (for the desktop loopback).
7. **API permissions → Add a permission → Microsoft Graph → Delegated permissions**, add:
   `openid`, `profile`, `email`, `offline_access`, `Calendars.Read`. (Personal & most work users
   consent at first sign-in; a work-tenant admin may need to grant consent for their org.)
8. **Certificates & secrets → New client secret** → copy the **Value** immediately (shown once).
   This is a **SECRET** → goes into the server `.env` only.

**Record (see §6):** Application (client) ID, Directory (tenant) ID, and confirm the redirect URIs.
**Secret produced here:** the client secret **Value** → server `.env` only (env key will be
`AzureAd__ClientSecret` — see §5).

---

## 3. TASK — Create the Cloudflare Tunnel (unblocks Phase 7: public URL)

Requires: a Cloudflare account with the **`pveportal.com`** zone managed in Cloudflare DNS.

1. **Cloudflare Zero Trust** → **Networks → Tunnels → Create a tunnel** → connector **Cloudflared** →
   name `screentime`.
2. Copy the **tunnel token** (a long string) — **SECRET** → server `.env` only.
3. **Public hostname** for the tunnel:
   - Subdomain `screentime`, domain `pveportal.com` → hostname `screentime.pveportal.com`
   - Service: `HTTP` → `server:8080` (the Docker service name; wired up in Phase 7).
4. Cloudflare auto-creates the DNS record. (The `cloudflared` container is added to the compose
   stack in Phase 7 — nothing to run yet; just have the tunnel + token ready.)

**Record (see §6):** confirm the public hostname is `screentime.pveportal.com`.
**Secret produced here:** the tunnel token → server `.env` only (env key `TUNNEL_TOKEN`).

---

## 4. TASK — ntfy on the phone (for Phase 5: push notifications)

Requires: an Android phone.

1. Install **ntfy** (Google Play or F-Droid).
2. We will self-host ntfy on the server (added in Phase 5), reachable via the tunnel. For now, just
   have the app installed. A unique per-user **topic** name will be generated by the server; the
   phone subscribes to it then. (Treat the topic name as semi-secret — anyone who knows it could
   send/read notifications on that topic.)

Nothing to record yet.

---

## 5. Where secrets live (server-side only)

All secrets go in `screen-timer/deploy/.env` on the Ubuntu box (gitignored). Current + upcoming keys:

| Key | Secret? | Set in which task | Notes |
|-----|:------:|------------------|-------|
| `POSTGRES_PASSWORD` | 🔒 yes | §1 | Postgres password |
| `POSTGRES_DB` / `POSTGRES_USER` | no | §1 | defaults fine (`screentime`) |
| `AzureAd__ClientId` | no | §2 | Application (client) ID |
| `AzureAd__TenantId` | no | §2 | use the literal `common` |
| `AzureAd__ClientSecret` | 🔒 yes | §2 | client secret Value |
| `TUNNEL_TOKEN` | 🔒 yes | §3 | Cloudflare tunnel token |

> The `AzureAd__*` and `TUNNEL_TOKEN` keys are **not consumed by the code yet** — they arrive with
> Phases 2 and 7. Recording them now (in the server `.env`) means those phases will "just work". The
> exact key names above are what the upcoming code will read.

---

## 6. Values to hand back

These are **non-secret identifiers**. They can be pasted into the chat or written to a
non-secret config so development of Phase 2+ can proceed:

- [ ] **Public repo URL** (so deploy docs can reference it)
- [ ] **Application (client) ID** (a GUID)
- [ ] **Directory (tenant) ID** (a GUID) — informational; the app uses `common`
- [ ] **Confirmation** that redirect URIs from §2 were added exactly as written
- [ ] **Confirmation** the Cloudflare hostname is `screentime.pveportal.com`
- [ ] **Result** of the Phase 1 health checks (`/health` and `/health/db` → ok?)

**Do NOT hand back / never put in chat or the repo:** `POSTGRES_PASSWORD`, the Entra
**client secret**, the **tunnel token**, or any ntfy credentials/tokens. Those stay in the server
`.env` only.

---

## 7. Dev environment notes (if the persona also builds/runs code)

- **.NET SDK 8** is required. On the current Windows dev machine `dotnet` is **not on PATH**; it's at
  `C:\Program Files\dotnet\dotnet.exe`. On Linux/other machines, a normal `dotnet` install is fine.
- Build everything: `dotnet build ScreenTimer.sln`
- Run server tests / core tests: `dotnet test tests/ScreenTimer.Core.Tests/ScreenTimer.Core.Tests.csproj`
- EF migrations tool: `dotnet tool install --global dotnet-ef` (already used to create the initial
  migration). Migrations live in `src/ScreenTimer.Server/Data/Migrations` and apply automatically on
  server startup.
- The desktop client is unrelated to this handoff (it's the existing Windows tray app).

---

## 8. What happens after the values come back

With the non-secret identifiers from §6 (and secrets already placed on the server), development
continues with **Phase 2 (Entra sign-in + per-user isolation)**, then the web UI, client sync, ntfy
push, calendar import, the tunnel, and the installer — per `docs/SERVER_DESIGN.md`.
