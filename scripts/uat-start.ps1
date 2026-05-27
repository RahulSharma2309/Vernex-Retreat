$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$composeFile = Join-Path $repoRoot "infra\docker-compose.uat.yml"

Write-Host "Starting SereniTrip UAT stack (gateway + frontend)..." -ForegroundColor Cyan
Write-Host "  Frontend:  http://localhost:5173" -ForegroundColor Green
Write-Host "  Gateway:   http://localhost:5000/api/health" -ForegroundColor Green
Write-Host "  Swagger:   http://localhost:5000/api/docs" -ForegroundColor Green
Write-Host ""

Set-Location $repoRoot
docker compose -f $composeFile up --build
