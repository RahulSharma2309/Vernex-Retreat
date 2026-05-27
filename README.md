# SereniTrip

Wellness retreat marketplace (customer site, vendor panel, admin panel). This mono-repo implements a **React** frontend and **.NET** microservices behind a single **API Gateway (BFF)**.

**Sprint 0 status:** gateway health/meta + Swagger, frontend system-status banner, one-command UAT via Docker.

## Repository layout

```
apps/
  frontend/          React + Vite (customer UI evolves here)
  gateway-bff/       .NET API Gateway — public /api entrypoint
services/            Future .NET microservices (see services/README.md)
infra/               Docker Compose, migrations (later)
scripts/             UAT and local helper scripts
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

## UAT (wife’s laptop)

One script builds and runs gateway + frontend in Docker:

```powershell
.\scripts\uat-start.ps1
```

Then open:

| URL | Purpose |
|-----|---------|
| http://localhost:5173 | Customer UI + system status banner |
| http://localhost:5000/api/health | Gateway health JSON |
| http://localhost:5000/api/docs | Swagger (gateway) |

### UAT checklist

1. Run `.\scripts\uat-start.ps1` and wait until containers are up.
2. Open http://localhost:5173
3. Confirm the page loads, **System Healthy** is shown, and environment **uat** is visible.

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
