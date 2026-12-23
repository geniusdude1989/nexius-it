<#
.SYNOPSIS
    Installs NEXUS Central Management Server services on Windows Server 2019/2022.
#>
param(
    [string]$InstallDir = "C:\Program Files\NexusIT",
    [string]$ServiceAccount = "NT AUTHORITY\NetworkService"
)

$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
New-Item -ItemType Directory -Force -Path "C:\ProgramData\Nexus\Logs" | Out-Null

$apiExe = Join-Path $InstallDir "api\Nexus.Api.exe"
$workerExe = Join-Path $InstallDir "workers\Nexus.Workers.exe"

if (Test-Path $apiExe) {
    sc.exe create NexusApiService binPath= "`"$apiExe`"" start= auto obj= $ServiceAccount DisplayName= "NEXUS IT Management API"
    sc.exe failure NexusApiService reset= 86400 actions= restart/5000/restart/15000/restart/30000
}

if (Test-Path $workerExe) {
    sc.exe create NexusWorkerService binPath= "`"$workerExe`"" start= auto obj= $ServiceAccount DisplayName= "NEXUS IT Background Workers"
    sc.exe failure NexusWorkerService reset= 86400 actions= restart/5000/restart/15000/restart/30000
}

Write-Host "NEXUS Server services configured. Configure IIS/YARP reverse proxy on :443 with TLS 1.3 and :8443 for agent mTLS."
