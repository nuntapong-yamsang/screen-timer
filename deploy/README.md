# Deploying the Screen Timer server (Phase 1)

Phase 1 stands up the server foundation: an ASP.NET Core API backed by PostgreSQL, in Docker.
Auth, the web UI, push, and the tunnel come in later phases.

## Run on the Ubuntu server (192.168.1.120)

```bash
# 1. Get the code
git clone <your-public-repo-url> screen-timer
cd screen-timer/deploy

# 2. Create your secrets file (gitignored) from the template and set a strong password
cp .env.example .env
nano .env            # set POSTGRES_PASSWORD

# 3. Build and start (server + postgres)
docker compose up -d --build

# 4. Check it
curl http://localhost:8080/health       # -> {"status":"ok","service":"screentime-server",...}
curl http://localhost:8080/health/db    # -> {"status":"ok","service":"postgres",...}
curl http://localhost:8080/api/config/default   # default config, computed by ScreenTimer.Core
```

From another machine on the LAN, replace `localhost` with `192.168.1.120`.

## What's running

| Service | Purpose |
|---------|---------|
| `postgres` | PostgreSQL 16, data persisted in the `pgdata` volume |
| `server` | ASP.NET Core API on port 8080; applies EF migrations on startup |

## Endpoints (Phase 1)

- `GET /health` — liveness + version
- `GET /health/db` — verifies the database connection
- `GET /api/config/default` — the default configuration, produced by the shared `ScreenTimer.Core`
  engine (proves the same domain logic runs on the server)

## Useful commands

```bash
docker compose logs -f server     # tail server logs
docker compose down               # stop (keeps data)
docker compose down -v            # stop and DELETE the database volume
docker compose up -d --build      # rebuild after pulling new code
```

## Notes

- `.env` holds secrets and is **gitignored** — never commit it (this repo is public).
- Port 8080 is exposed for setup/testing. In the Cloudflare Tunnel phase it will be fronted by
  `cloudflared` and the public port can be removed.
- The database schema is created/updated automatically via EF Core migrations on server startup.
