# Vernex Retreat

Wellness retreat marketplace (customer site, vendor panel, admin panel). This mono-repo implements a **React** frontend and **.NET** microservices behind a single **API Gateway (BFF)**.

**Sprint 0 status:** gateway health/meta + Swagger, frontend system-status banner, one-command UAT via Docker.

> **New to Docker or sharing UAT with another laptop?** Read [docs/DOCKER_AND_NETWORKING_GUIDE.md](./docs/DOCKER_AND_NETWORKING_GUIDE.md).

## Repository layout

```
apps/
  frontend/          React + Vite (customer UI evolves here)
  gateway-bff/       .NET API Gateway — public /api entrypoint
services/            Future .NET microservices (see services/README.md)
infra/               Docker Compose, migrations (later)
scripts/             UAT and local helper scripts
docs/                Learning guides (Docker, networking)
```

### Services today

| Component | Status |
|-----------|--------|
| `apps/gateway-bff` | **Active** — `/api/health`, `/api/meta`, Swagger at `/api/docs` |
| `services/*` | Placeholders for Sprints 1+ |

## Prerequisites

- [.NET SDK 10](https://dotnet.microsoft.com/download) (or 8+)
- [Node.js 20+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for UAT package)

## Local development (your laptop)

### 1. API Gateway

```powershell
cd apps/gateway-bff
dotnet run
```

- Health: http://localhost:5000/api/health  
- Meta: http://localhost:5000/api/meta  
- Swagger UI: http://localhost:5000/api/docs  

### 2. Frontend

```powershell
cd apps/frontend
copy .env.local.example .env.local   # first time only
npm install
npm run dev
```

Open http://localhost:5173 — the top banner should show **System Healthy** and the environment (e.g. `development`).

`VITE_API_BASE_URL` defaults to `http://localhost:5000/api` if unset.

## Docker UAT (you + wife on same Wi‑Fi)

```powershell
.\scripts\uat-start.ps1
```

### Friendly hostname (recommended)

| URL | Purpose |
|-----|---------|
| http://vernex-retreat.test:5173 | Frontend |
| http://vernex-retreat.test:5000/api/docs | Swagger |

One-time setup (PowerShell **as Administrator** on each machine):

```powershell
# Your PC (Docker host)
.\scripts\setup-uat-hosts.ps1

# Wife's PC — replace with your IPv4 from ipconfig
.\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp 192.168.1.42
```

Then `.\scripts\uat-start.ps1`. She must be on the **same Wi‑Fi**. Allow Windows Firewall for ports **5000** and **5173** on your PC.

You can still use `http://localhost:5173` on your machine without the hosts file. Details: [docs/DOCKER_AND_NETWORKING_GUIDE.md](./docs/DOCKER_AND_NETWORKING_GUIDE.md#4-friendly-dns-name-vernex-retreattest--no-more-confusing-ips).

Stop the stack:

```powershell
docker compose -f infra/docker-compose.uat.yml down
```

### UAT checklist

1. Run `.\scripts\uat-start.ps1` and wait until containers are up.
2. On your PC: open http://localhost:5173 — **System Healthy**, environment **uat**.
3. On her laptop: run `setup-uat-hosts.ps1 -ForTester`, then open `http://vernex-retreat.test:5173` and Swagger URL above.

## Environments

| Name | How | `ASPNETCORE_ENVIRONMENT` / UI |
|------|-----|-------------------------------|
| local-dev | `dotnet run` + `npm run dev` | `Development` |
| uat | `docker-compose.uat.yml` | `Uat` |
| prod | future | `Production` |

## Architecture (target)

- **Frontend** talks only to **gateway-bff** (`/api/...`).
- **Gateway** enforces auth and routes to microservices (added per sprint).
- **PostgreSQL** per service, **Redis** and search later; **outbox** events before a message broker.

See [BACKEND_SPRINT_PLAYBOOK.md](./BACKEND_SPRINT_PLAYBOOK.md) for the full sprint plan.
