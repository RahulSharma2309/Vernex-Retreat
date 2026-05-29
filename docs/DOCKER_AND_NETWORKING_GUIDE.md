# Docker & networking for Vernex Retreat (learning guide)

This document explains **how your app runs in Docker**, **why your wife can open it from her laptop**, and **how database access will work later**—written for someone new to containers and home-LAN testing.

---

## 1. The big picture (three ways to run the same app)

| Mode | What runs | Who can open the UI |
|------|-----------|---------------------|
| **Local dev** | `dotnet run` + `npm run dev` on Windows | Only you (`localhost`) |
| **Docker on your PC** | Gateway + frontend in containers | You **and** others on the same Wi‑Fi (if configured) |
| **Cloud (future)** | Azure/AWS/etc. | Anyone with a public URL + auth |

Right now you use **local dev** day to day and **Docker** when you want a “UAT package” closer to production.

```mermaid
flowchart LR
  subgraph your_pc [Your Windows PC]
    Docker[Docker Desktop]
    C1[Container: gateway-bff :8080]
    C2[Container: frontend nginx :80]
    Docker --> C1
    Docker --> C2
  end
  You[Your browser] -->|localhost:5173| C2
  Wife[Wife's laptop Wi-Fi] -->|vernex-retreat.test:5173| C2
  C2 -->|HTTP API calls| C1
```

---

## 2. What is Docker, in plain language?

**Without Docker:** you install .NET, Node, PostgreSQL, etc. directly on Windows. Versions and paths differ per machine.

**With Docker:** you build an **image** (a recipe: OS slice + your app + dependencies). When you **run** an image, you get a **container**—a isolated mini-process tree that thinks it has its own filesystem and ports.

- **Image** = blueprint (like a `.msi` or installer snapshot).
- **Container** = running instance (like an app you started).
- **Docker Compose** = one file that starts **several** containers together (gateway + frontend + later Postgres).

Your repo uses Compose in `infra/docker-compose.uat.yml`.

---

## 3. What happens when you run `.\scripts\uat-start.ps1`

Step by step:

1. **Uses a fixed UAT hostname** — default `vernex-retreat.test` (not public internet DNS; see §4).
2. **Finds your LAN IP** for hosts-file setup instructions (e.g. `192.168.1.42`).
3. **Sets environment variables** used at **build** and **run** time:
   - `VITE_API_BASE_URL=http://vernex-retreat.test:5000/api` — baked into the React build.
   - `LAN_FRONTEND_ORIGIN=http://vernex-retreat.test:5173` — gateway CORS for that origin.
3. **`docker compose up --build`**:
   - Builds gateway image (.NET publish → runtime image).
   - Builds frontend image (`npm run build` → static files → nginx).
   - Starts both containers.
4. **Port publishing** (the magic line in Compose):

   ```yaml
   ports:
     - "5000:8080"   # host:container
     - "5173:80"
   ```

   Meaning: “On **my Windows PC**, listen on port **5000** and forward traffic into the gateway container’s port **8080**.”

So:

- Inside the container, .NET listens on `8080`.
- On your PC (and LAN), browsers use `http://vernex-retreat.test:5000` once the hosts file is set up.

---

## 4. Friendly DNS name (`vernex-retreat.test`) — no more confusing IPs

### What you have

| Item | Value |
|------|--------|
| **UAT hostname** | `vernex-retreat.test` |
| **Frontend** | http://vernex-retreat.test:5173 |
| **Swagger** | http://vernex-retreat.test:5000/api/docs |
| **API base** | http://vernex-retreat.test:5000/api |

This is **not** registered on the real internet. It is a **local nickname** you teach each computer to understand.

### How it works (hosts file = mini DNS)

Every OS has a file that maps **names → IP** *before* asking the internet:

| OS | File |
|----|------|
| Windows | `C:\Windows\System32\drivers\etc\hosts` |
| macOS / Linux | `/etc/hosts` |

You add one line per machine:

```text
# On YOUR PC (Docker host) — pick one:
127.0.0.1       vernex-retreat.test
# or your LAN IP:
192.168.1.42    vernex-retreat.test

# On WIFE'S PC (same Wi-Fi) — must be YOUR PC's IP:
192.168.1.42    vernex-retreat.test
```

Same **name**, different **IP** on each laptop — that is normal. Her machine must point the name at **your** PC; yours can point at `127.0.0.1` or your LAN IP.

We use the `.test` suffix on purpose ([RFC 6761](https://www.iana.org/assignments/special-use-domain-names/special-use-domain-names.xhtml)): it will not collide with real websites.

```mermaid
flowchart LR
  subgraph dns [Name resolution]
    H[hosts file on laptop]
    H -->|vernex-retreat.test| IP[192.168.1.42]
  end
  Browser[Browser] --> H
  IP --> DockerHost[Your PC Docker ports 5173 and 5000]
```

### Automated setup (recommended)

**On your PC** (PowerShell **as Administrator**):

```powershell
cd "C:\Users\Lenovo\source\repos\Retreat Product"
.\scripts\setup-uat-hosts.ps1
```

Optional: use loopback only on your machine:

```powershell
.\scripts\setup-uat-hosts.ps1 -UseLoopback
```

**On your wife’s laptop** (Administrator), after `ipconfig` on **your** PC shows IPv4 e.g. `192.168.1.42`:

```powershell
.\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp 192.168.1.42
```

Then start Docker on your PC and she bookmarks:

- http://vernex-retreat.test:5173  
- http://vernex-retreat.test:5000/api/docs  

**Remove** the entry later:

```powershell
.\scripts\setup-uat-hosts.ps1 -Remove
```

### Custom hostname

In `.env.uat` at repo root:

```env
UAT_HOSTNAME=vernex.uat
```

Re-run `uat-start.ps1` so the frontend rebuilds with the new name.

### If your Wi‑Fi IP changes

1. Run `setup-uat-hosts.ps1` again on **both** machines (updates the IP in hosts).  
2. Re-run `uat-start.ps1` (rebuild is only needed if you change `UAT_HOSTNAME`, not for IP-only changes).

### Real DNS later (production)

| Stage | How names work |
|-------|----------------|
| Home UAT | `hosts` file + `vernex-retreat.test` |
| Office / cloud | Azure DNS, Route 53, `api.vernexretreat.com` |
| Private network | Router DNS, Pi-hole, or **Tailscale** MagicDNS |

---

## 5. Why `localhost` is a trap for your wife

`localhost` always means **“this device I’m holding.”**

- On **your** PC: `http://localhost:5173` → your Docker frontend. ✓  
- On **wife’s** PC: `http://localhost:5173` → **her** machine, not yours. ✗  

Use **`vernex-retreat.test`** (with hosts file) instead of memorizing IPs. Raw IP URLs still work (`http://192.168.1.42:5173`) but the Docker build uses the **hostname** so everyone shares the same bookmarks.

The frontend JavaScript must **not** use `localhost:5000` on her laptop. `VITE_API_BASE_URL` is set at **Docker build time** to `http://vernex-retreat.test:5000/api`.

---

## 6. CORS (why the banner might say “System unavailable”)

Browsers block a web page on origin A from calling an API on origin B unless the API **allows** A.

- Page: `http://vernex-retreat.test:5173`
- API: `http://vernex-retreat.test:5000`

Different ports = different origins. The gateway CORS list must include `http://vernex-retreat.test:5173` (`LAN_FRONTEND_ORIGIN` in Compose).

**Swagger** is opened directly on port 5000, so CORS does not apply—she can hit Swagger even when CORS is misconfigured (the React banner would still fail).

---

## 7. Run Docker on your system (checklist)

### Prerequisites

1. [Docker Desktop](https://www.docker.com/products/docker-desktop/) installed and running (whale icon in tray).
2. Stop local dev servers if ports clash (`Stop-Process -Name Gateway.Bff` or close terminals using 5000/5173).

### Start UAT stack

```powershell
cd "C:\Users\Lenovo\source\repos\Retreat Product"
.\scripts\uat-start.ps1
```

Wait until you see containers **healthy / started**.

### One-time: set up the hostname (both laptops)

```powershell
# Your PC (Administrator)
.\scripts\setup-uat-hosts.ps1

# Wife's PC (Administrator) — use YOUR ipconfig IPv4
.\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp 192.168.1.42
```

### Open in browser (after hosts + Docker are running)

| What | URL (preferred) | URL (localhost, your PC only) |
|------|-----------------|-------------------------------|
| Frontend | http://vernex-retreat.test:5173 | http://localhost:5173 |
| Swagger | http://vernex-retreat.test:5000/api/docs | http://localhost:5000/api/docs |
| Health JSON | http://vernex-retreat.test:5000/api/health | http://localhost:5000/api/health |

### Wife’s laptop (same home Wi‑Fi)

1. Run `setup-uat-hosts.ps1 -ForTester` on **her** machine (see above).  
2. She uses the **hostname** URLs (not `localhost`).  
3. **Windows Firewall** on **your** PC: allow inbound TCP **5000** and **5173** (Private network).

### Stop stack

```powershell
docker compose -f infra/docker-compose.uat.yml down
```

Or `Ctrl+C` in the terminal where Compose is running.

### Optional: `.env.uat`

```powershell
copy infra\.env.uat.example .env.uat
# edit UAT_HOSTNAME or HOST_LAN_IP if needed, then:
.\scripts\uat-start.ps1
```

---

## 8. Docker vs `dotnet run` / `npm run dev`

| | Local dev | Docker UAT |
|---|-----------|------------|
| Hot reload | Yes (change code → refresh) | No (rebuild image) |
| Matches prod | Approximate | Closer |
| Wife can test | Harder (must expose ports manually) | Hostname + hosts file |
| DB later | Connect to `localhost:5432` | Compose service `postgres:5432` |

Use **local dev** while coding; use **Docker** for “show my wife this sprint.”

---

## 9. Behind the scenes: your two containers

### `gateway-bff`

- Built from `apps/gateway-bff/Dockerfile` (multi-stage: SDK build → aspnet runtime).
- Runs `Gateway.Bff.dll`, listens on **8080 inside** the container.
- Published as **5000** on the host.

### `frontend`

- Built from `apps/frontend/Dockerfile`: Node builds static files → **nginx** serves them on port **80 inside** the container.
- Published as **5173** on the host.
- nginx only serves HTML/JS/CSS; API calls go from the **browser** to the gateway (not through nginx to the API in the current setup).

```mermaid
sequenceDiagram
  participant B as Browser (wife)
  participant F as frontend container :5173
  participant G as gateway container :5000

  B->>F: GET / (HTML, JS, CSS)
  F-->>B: static files
  B->>G: GET /api/health
  G-->>B: JSON status ok
```

---

## 10. Future: SQL databases on your PC (how wife could “see” them)

You will add **PostgreSQL in Docker** (one instance per service or one shared server—playbook uses per-service DBs later). Typical Compose:

```yaml
postgres:
  image: postgres:16
  ports:
    - "5432:5432"
  environment:
    POSTGRES_PASSWORD: dev-only-password
```

### Who talks to whom?

| Client | Connection string host | When |
|--------|------------------------|------|
| .NET service **inside** Docker | `postgres` (service name) | Containers on same Compose network |
| .NET on **Windows** (`dotnet run`) | `localhost` | Local dev against published port |
| **pgAdmin / Azure Data Studio** on your PC | `localhost:5432` | You administrating DB |
| Wife’s laptop | `vernex-retreat.test:5432` or LAN IP | Possible but **discouraged** for dev |

### Recommended patterns (safest → most exposed)

1. **Only you, same PC**  
   DB port **not** published; only containers access it. Best for daily dev.

2. **Wife needs to run read-only checks on LAN (UAT)**  
   - Publish `5432:5432` only while testing.  
   - Strong password, **no** `postgres` superuser for her—read-only user.  
   - Firewall: allow 5432 only on **Private** profile.  
   - She uses pgAdmin with host `vernex-retreat.test` (hosts file) or your LAN IP, port `5432`.  
   - **Never** expose 5432 to the public internet.

3. **Better for “see data from her laptop” without opening Postgres**  
   - Build a small **admin API** behind the gateway (Sprint 9) with login.  
   - Or share **pgAdmin in Docker** on your PC and she uses **Remote Desktop** to your machine (simple for family UAT).

4. **Production-style (later)**  
   - DB in cloud (Azure Database for PostgreSQL).  
   - VPN or **Tailscale** so her laptop joins a private network without public DB ports.

### Mental model

- **Frontend/API ports (5173, 5000)** = meant to be hit by browsers on the LAN during UAT.  
- **Database port (5432)** = powerful; treat like a safe—only open when needed, never on coffee-shop Wi‑Fi.

---

## 11. Glossary

| Term | Meaning |
|------|---------|
| **UAT hostname** | `vernex-retreat.test` — local nickname via hosts file |
| **hosts file** | OS file mapping hostname → IP (local DNS) |
| **Host** | Your Windows machine running Docker Desktop |
| **Container** | Running copy of an image |
| **Port mapping** | `hostPort:containerPort` |
| **Compose network** | Virtual LAN so `gateway-bff` can resolve `postgres` by name |
| **Volume** | Persistent disk for DB data (survives `docker compose down`) |
| **BFF / Gateway** | Single backend entry for the React app (`/api/...`) |

---

## 12. Troubleshooting

| Symptom | Likely cause | Fix |
|---------|--------------|-----|
| “Site can’t be reached” for `vernex-retreat.test` | Hosts file missing/wrong | Run `setup-uat-hosts.ps1` on that laptop |
| Wife’s page loads but banner says unavailable | Hosts OK but old frontend build | `uat-stop` then `uat-start` (rebuild) |
| Connection refused | Firewall or wrong IP in hosts | Update hosts IP; allow ports 5000/5173 |
| `port is already allocated` | Local `dotnet run` or old container | Stop apps; `docker compose down` |
| Swagger works, UI doesn’t | CORS / wrong origin | Open UI via `http://vernex-retreat.test:5173` exactly |
| Docker build slow | First pull of images | Normal once; later builds are cached |

---

## 13. What you’ll add in later sprints

- `postgres` service in Compose + **volumes** for data  
- Gateway routes `/api/auth`, `/api/retreats`, … to microservices  
- Optional **one URL** via reverse proxy (nginx routes `/api` → gateway, `/` → frontend)—simplifies CORS and wife’s bookmarks  

For now, Sprint 0 is intentionally small: **gateway + frontend**, learn hostname, hosts file, ports, and CORS before adding databases.

---

## Quick reference

```powershell
# One-time hostname (Admin) — your PC
.\scripts\setup-uat-hosts.ps1

# One-time hostname (Admin) — wife's PC
.\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp 192.168.1.42

# Start Docker UAT
.\scripts\uat-start.ps1

# Stop
.\scripts\uat-stop.ps1

# See running containers
docker ps

# See logs
docker compose -f infra/docker-compose.uat.yml logs -f gateway-bff
```

Repository: [github.com/RahulSharma2309/Vernex-Retreat](https://github.com/RahulSharma2309/Vernex-Retreat)
