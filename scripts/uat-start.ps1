$ErrorActionPreference = "Stop"
. "$PSScriptRoot\uat-hosts.lib.ps1"

$repoRoot    = Split-Path -Parent $PSScriptRoot
$composeFile = Join-Path $repoRoot "infra\docker-compose.uat.yml"
$envFile     = Join-Path $repoRoot ".env.uat"

if (Test-Path $envFile) {
    Get-Content $envFile | ForEach-Object {
        if ($_ -match '^\s*([^#][^=]+)=(.*)$') {
            Set-Item -Path "env:$($matches[1].Trim())" -Value $matches[2].Trim()
        }
    }
}

$hostname = Get-UatHostname
$ip       = if ($env:HOST_LAN_IP) { $env:HOST_LAN_IP } else { Get-LanIpAddress }

$env:HOST_LAN_IP         = $ip
$env:UAT_HOSTNAME        = $hostname
$env:VITE_API_BASE_URL   = "/api"
$env:LAN_FRONTEND_ORIGIN = "http://${hostname}:5173"

# ── Open Windows Firewall for all exposed ports (silently skips if rule exists) ──
$firewallPorts = @(
    @{ Port = 1433; Name = "VernexRetreat-SQLServer" },
    @{ Port = 5000; Name = "VernexRetreat-Gateway"   },
    @{ Port = 5001; Name = "VernexRetreat-AuthSvc"   },
    @{ Port = 5002; Name = "VernexRetreat-UserSvc"   },
    @{ Port = 5173; Name = "VernexRetreat-Frontend"  }
)

foreach ($rule in $firewallPorts) {
    $existing = Get-NetFirewallRule -DisplayName $rule.Name -ErrorAction SilentlyContinue
    if (-not $existing) {
        try {
            New-NetFirewallRule -DisplayName $rule.Name `
                -Direction Inbound -Protocol TCP -LocalPort $rule.Port `
                -Action Allow -Profile Private -ErrorAction Stop | Out-Null
            Write-Host "  Firewall: opened port $($rule.Port)  ($($rule.Name))" -ForegroundColor DarkGreen
        } catch {
            Write-Host "  Firewall: could not open port $($rule.Port) - re-run as Administrator" -ForegroundColor DarkYellow
        }
    }
}

# ── Check whether hosts file already has the entry ────────────────────────────
$hostsPath    = Get-HostsFilePath
$hostsContent = Get-Content $hostsPath -Raw -ErrorAction SilentlyContinue
$hostsReady   = $hostsContent -match [regex]::Escape($hostname)

# ── Print access table ────────────────────────────────────────────────────────
Write-Host ""
Write-Host "================================================================" -ForegroundColor Cyan
Write-Host "  VERNEX RETREAT  -  UAT ACCESS GUIDE" -ForegroundColor Cyan
Write-Host "================================================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "  DNS hostname : $hostname" -ForegroundColor Yellow
Write-Host "  Your LAN IP  : $ip" -ForegroundColor DarkGray
Write-Host ""
Write-Host "  BROWSER LINKS  (use hostname after hosts-file setup)" -ForegroundColor Cyan
Write-Host "  --------------------------------------------------------" -ForegroundColor Cyan
Write-Host "  Frontend         ->  http://${hostname}:5173" -ForegroundColor Green
Write-Host "  Gateway Swagger  ->  http://${hostname}:5000/api/docs" -ForegroundColor Green
Write-Host "  Auth Swagger     ->  http://${hostname}:5001/swagger" -ForegroundColor Green
Write-Host "  User Swagger     ->  http://${hostname}:5002/swagger" -ForegroundColor Green
Write-Host ""
Write-Host "  SQL SERVER  (SSMS / Azure Data Studio)" -ForegroundColor Magenta
Write-Host "  --------------------------------------------------------" -ForegroundColor Magenta
Write-Host "  Server (DNS) :  ${hostname},1433" -ForegroundColor Magenta
Write-Host "  Server (IP)  :  ${ip},1433" -ForegroundColor Magenta
Write-Host "  Login        :  sa" -ForegroundColor Magenta
Write-Host "  Password     :  VernexRetreat@2024!" -ForegroundColor Magenta
Write-Host "  Databases    :  auth_db   user_db" -ForegroundColor Magenta
Write-Host "  NOTE: tick 'Trust Server Certificate' in the connection dialog" -ForegroundColor Magenta
Write-Host ""
Write-Host "  ONE-TIME SETUP (run once per machine as Administrator)" -ForegroundColor DarkGray
Write-Host "  --------------------------------------------------------" -ForegroundColor DarkGray

if ($hostsReady) {
    Write-Host "  [OK] Hosts file on THIS PC already has '$hostname'" -ForegroundColor Green
} else {
    Write-Host "  [!]  Hosts file on THIS PC is NOT set up yet." -ForegroundColor Yellow
    Write-Host "       Run (as Admin):  .\scripts\setup-uat-hosts.ps1" -ForegroundColor Yellow
}

Write-Host ""
Write-Host "  Wife's laptop - run as Admin on her PC:" -ForegroundColor DarkGray
$wifeCmd = "  .\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp " + $ip
Write-Host $wifeCmd -ForegroundColor White
Write-Host ""
Write-Host "  To stop : .\scripts\uat-stop.ps1" -ForegroundColor DarkGray
Write-Host "  Fresh DB: .\scripts\uat-stop.ps1 -WipeDatabase" -ForegroundColor DarkGray
Write-Host "================================================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "  Starting Docker stack (SQL Server takes ~40 s to become healthy)..." -ForegroundColor White
Write-Host ""

Set-Location $repoRoot
docker compose -f $composeFile up --build
