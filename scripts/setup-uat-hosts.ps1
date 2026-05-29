# Maps vernex-retreat.test to your PC (or Docker host) in the Windows hosts file.
# Run once per machine. Requires Administrator.
#
# Your PC (the one running Docker):
#   .\scripts\setup-uat-hosts.ps1
#
# Wife's laptop (same Wi-Fi, supply your laptop's IP):
#   .\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp 192.168.1.42

param(
    [string]$Hostname,
    [string]$TargetIp,
    [string]$HostMachineIp,
    [switch]$ForTester,
    [switch]$UseLoopback,
    [switch]$Remove
)

$ErrorActionPreference = "Stop"
. "$PSScriptRoot\uat-hosts.lib.ps1"

if (-not $Hostname) { $Hostname = Get-UatHostname }

if ($ForTester) {
    if (-not $HostMachineIp) {
        Write-Host "ForTester: pass the IP shown by uat-start.ps1, e.g.:" -ForegroundColor Red
        Write-Host "  .\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp 192.168.1.42" -ForegroundColor Yellow
        exit 1
    }
    $TargetIp = $HostMachineIp
}
elseif (-not $TargetIp) {
    $TargetIp = if ($UseLoopback) { "127.0.0.1" } else { Get-LanIpAddress }
}

Write-Host ""
Write-Host "Vernex Retreat UAT hostname setup" -ForegroundColor Cyan
Write-Host "  $TargetIp  ->  $Hostname" -ForegroundColor White

if (-not (Test-IsAdministrator)) {
    Write-Host ""
    Write-Host "  Not running as Administrator - cannot edit hosts automatically." -ForegroundColor Yellow
    Show-ManualHostsInstructions -Hostname $Hostname -IpAddress $TargetIp -ForTester:$ForTester
    Write-Host "  Re-run PowerShell as Administrator and run this script again." -ForegroundColor Yellow
    exit 0
}

if ($Remove) {
    $hostsPath = Get-HostsFilePath
    $lines = Get-Content -Path $hostsPath
    $start = [array]::IndexOf($lines, $script:HostsMarkerStart)
    $end   = [array]::IndexOf($lines, $script:HostsMarkerEnd)
    if ($start -ge 0 -and $end -gt $start) {
        $lines = $lines[0..($start - 1)] + $lines[($end + 1)..($lines.Length - 1)]
        Set-Content -Path $hostsPath -Value $lines -Encoding Utf8
        Write-Host "  Removed UAT block from hosts file." -ForegroundColor Green
    } else {
        Write-Host "  No UAT block found in hosts file." -ForegroundColor DarkGray
    }
    exit 0
}

Update-UatHostsEntry -Hostname $Hostname -IpAddress $TargetIp

Write-Host ""
Write-Host "  [OK] Hosts file updated." -ForegroundColor Green
Write-Host ""
Write-Host "  Open any of these in a browser (Docker must be running):" -ForegroundColor Yellow
Write-Host ""
Write-Host "    Frontend         ->  http://${Hostname}:5173" -ForegroundColor Green
Write-Host "    Gateway Swagger  ->  http://${Hostname}:5000/api/docs" -ForegroundColor Green
Write-Host "    Auth Swagger     ->  http://${Hostname}:5001/swagger" -ForegroundColor Green
Write-Host "    User Swagger     ->  http://${Hostname}:5002/swagger" -ForegroundColor Green
Write-Host ""
Write-Host "  SQL Server (SSMS / Azure Data Studio):" -ForegroundColor Magenta
Write-Host "    Server:   ${Hostname},1433" -ForegroundColor Magenta
Write-Host "    Login:    sa" -ForegroundColor Magenta
Write-Host "    Password: VernexRetreat@2024!" -ForegroundColor Magenta
Write-Host "    NOTE: tick 'Trust Server Certificate' in the connection dialog" -ForegroundColor Magenta
Write-Host ""

if (-not $ForTester) {
    $myIp = Get-LanIpAddress
    Write-Host "  On wife's laptop (same Wi-Fi), run as Administrator:" -ForegroundColor Yellow
    $cmd = "  .\scripts\setup-uat-hosts.ps1 -ForTester -HostMachineIp " + $myIp
    Write-Host $cmd -ForegroundColor White
    Write-Host ""
}
