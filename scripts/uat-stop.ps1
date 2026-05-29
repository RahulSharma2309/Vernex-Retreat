$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$composeFile = Join-Path $repoRoot "infra\docker-compose.uat.yml"
Set-Location $repoRoot

# Default: keep SQL Server data volume intact so DB data survives restarts.
# Pass -WipeDatabase to also delete the sqldata volume (fresh start).
param([switch]$WipeDatabase)

if ($WipeDatabase) {
    Write-Host "Stopping and wiping SQL Server data volume..." -ForegroundColor Yellow
    docker compose -f $composeFile down -v
    Write-Host "Data wiped. Next start will create fresh databases." -ForegroundColor Yellow
} else {
    docker compose -f $composeFile down
    Write-Host "Vernex Retreat UAT stopped. SQL Server data preserved." -ForegroundColor Green
    Write-Host "Run with -WipeDatabase to also clear the database." -ForegroundColor DarkGray
}
