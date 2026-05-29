# Shared helpers for UAT hostname (vernex-retreat.test) and hosts-file setup.

$script:DefaultUatHostname = 'vernex-retreat.test'
$script:HostsMarkerStart = '# Vernex Retreat UAT - start'
$script:HostsMarkerEnd = '# Vernex Retreat UAT - end'

function Get-LanIpAddress {
    $candidate = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object {
            $_.IPAddress -notlike '127.*' -and
            $_.IPAddress -notlike '169.254.*' -and
            $_.PrefixOrigin -ne 'WellKnown'
        } |
        Sort-Object InterfaceMetric |
        Select-Object -First 1 -ExpandProperty IPAddress

    if ($candidate) { return $candidate }
    return '127.0.0.1'
}

function Get-UatHostname {
    if ($env:UAT_HOSTNAME) { return $env:UAT_HOSTNAME.Trim() }
    return $script:DefaultUatHostname
}

function Get-HostsFilePath {
    return Join-Path $env:SystemRoot 'System32\drivers\etc\hosts'
}

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]$identity
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Update-UatHostsEntry {
    param(
        [Parameter(Mandatory)]
        [string]$Hostname,
        [Parameter(Mandatory)]
        [string]$IpAddress
    )

    $hostsPath = Get-HostsFilePath
    $entryLine = "$IpAddress`t$Hostname"

    # Read file safely — Get-Content can return null for empty files
    $raw   = Get-Content -Path $hostsPath -ErrorAction SilentlyContinue
    $lines = [System.Collections.Generic.List[string]]::new()
    if ($null -ne $raw) {
        foreach ($l in @($raw)) { $lines.Add([string]$l) }
    }

    # Find our marker block without [array]::IndexOf
    $start = -1
    $end   = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -eq $script:HostsMarkerStart) { $start = $i }
        if ($lines[$i] -eq $script:HostsMarkerEnd)   { $end   = $i }
    }

    if ($start -ge 0 -and $end -gt $start) {
        # Replace existing block in-place
        $before = if ($start -gt 0) { $lines[0..($start - 1)] } else { @() }
        $after  = if ($end -lt $lines.Count - 1) { $lines[($end + 1)..($lines.Count - 1)] } else { @() }
        $result = @($before) + @($script:HostsMarkerStart, $entryLine, $script:HostsMarkerEnd) + @($after)
    }
    else {
        # Append new block
        $result = @($lines) + @('', $script:HostsMarkerStart, $entryLine, $script:HostsMarkerEnd)
    }

    Set-Content -Path $hostsPath -Value $result -Encoding Utf8
}

function Show-ManualHostsInstructions {
    param(
        [string]$Hostname,
        [string]$IpAddress,
        [switch]$ForTester
    )

    $hostsPath = Get-HostsFilePath
    Write-Host ""
    Write-Host "  Manual hosts file (run Notepad as Administrator):" -ForegroundColor Yellow
    Write-Host "    $hostsPath" -ForegroundColor DarkGray
    Write-Host ""
    Write-Host "  Add or update this line:" -ForegroundColor Yellow
    Write-Host "    $IpAddress    $Hostname" -ForegroundColor White
    Write-Host ""
    if ($ForTester) {
        Write-Host "  ($IpAddress = IP of the PC running Docker, from ipconfig on that PC)" -ForegroundColor DarkGray
    }
    else {
        Write-Host "  On the Docker host you may use 127.0.0.1 instead of LAN IP for local testing." -ForegroundColor DarkGray
    }
    Write-Host ""
}
