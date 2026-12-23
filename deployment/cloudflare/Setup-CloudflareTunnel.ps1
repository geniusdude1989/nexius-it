<#
.SYNOPSIS
    Installs and configures a fixed Cloudflare Named Tunnel for NEXUS IT Manager.
#>
param(
    [Parameter(Mandatory = $true)][string]$Hostname,
    [string]$TunnelName = "nexus-it-tunnel"
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command cloudflared -ErrorAction SilentlyContinue)) {
    winget install --id Cloudflare.cloudflared --exact --accept-package-agreements --accept-source-agreements
}

Write-Host "1. Authenticating with Cloudflare (browser window will open)..."
cloudflared tunnel login

Write-Host "2. Creating fixed tunnel '$TunnelName'..."
cloudflared tunnel create $TunnelName

Write-Host "3. Routing DNS '$Hostname' to tunnel '$TunnelName'..."
cloudflared tunnel route dns $TunnelName $Hostname

$cfgDir = "C:\ProgramData\Nexus\cloudflared"
New-Item -ItemType Directory -Force -Path $cfgDir | Out-Null
$credFile = (Get-ChildItem "$env:USERPROFILE\.cloudflared\*.json" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
Copy-Item $credFile (Join-Path $cfgDir "nexus-tunnel.json") -Force

$configContent = @"
tunnel: $TunnelName
credentials-file: $cfgDir\nexus-tunnel.json

ingress:
  - hostname: $Hostname
    path: ^/api/.*
    service: http://localhost:5256
  - hostname: $Hostname
    path: ^/hubs/.*
    service: http://localhost:5256
  - hostname: $Hostname
    service: http://localhost:5173
  - service: http_status:404
"@
Set-Content -Path (Join-Path $cfgDir "config.yml") -Value $configContent

Write-Host "4. Installing cloudflared as an auto-start Windows Service..."
cloudflared service install
Write-Host "Done! NEXUS is now reachable at https://$Hostname from any IP (including El Gouna & mobile)."
