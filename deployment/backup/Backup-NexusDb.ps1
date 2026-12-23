<#
.SYNOPSIS
    Automated PostgreSQL backup script for NEXUS IT Infrastructure Manager.
#>
param(
    [string]$Database = "nexus_it",
    [string]$Username = "postgres",
    [string]$BackupDir = "C:\ProgramData\Nexus\Backups",
    [int]$RetainDays = 30
)

$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $BackupDir | Out-Null

$pgDump = (Get-ChildItem "C:\Program Files\PostgreSQL\*\bin\pg_dump.exe" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
if (-not $pgDump) { throw "pg_dump.exe not found." }

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$outFile = Join-Path $BackupDir "$Database-$stamp.dump"

& $pgDump -U $Username -h localhost -Fc -f $outFile $Database
if ($LASTEXITCODE -ne 0) { throw "pg_dump failed with exit code $LASTEXITCODE" }

Get-ChildItem $BackupDir -Filter "*.dump" | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$RetainDays) } | Remove-Item -Force
Write-Host "Backup completed: $outFile"
