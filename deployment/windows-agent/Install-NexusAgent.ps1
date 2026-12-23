<#
.SYNOPSIS
    Unattended installation script for NEXUS Windows Monitoring Agent.
#>
param(
    [Parameter(Mandatory = $true)][string]$ServerUrl,
    [Parameter(Mandatory = $true)][string]$EnrollmentToken,
    [string]$InstallDir = "C:\Program Files\NexusAgent",
    [string]$SourceBinDir = ".\publish"
)

$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item -Path "$SourceBinDir\*" -Destination $InstallDir -Recurse -Force

$agentExe = Join-Path $InstallDir "Nexus.Agent.Service.exe"
if (-not (Test-Path $agentExe)) {
    throw "Nexus.Agent.Service.exe not found in $InstallDir"
}

& $agentExe --enroll --server $ServerUrl --token $EnrollmentToken
if ($LASTEXITCODE -ne 0) { throw "Agent enrollment failed." }

sc.exe stop NexusMonitoringAgent 2>$null | Out-Null
sc.exe delete NexusMonitoringAgent 2>$null | Out-Null

sc.exe create NexusMonitoringAgent binPath= "`"$agentExe`"" start= auto DisplayName= "NEXUS Endpoint Monitoring Agent"
sc.exe failure NexusMonitoringAgent reset= 86400 actions= restart/5000/restart/15000/restart/30000
sc.exe start NexusMonitoringAgent

Write-Host "NEXUS Monitoring Agent installed and started. Target server: $ServerUrl"
