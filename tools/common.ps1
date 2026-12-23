# Shared by the scripts in tools/ (dot-source it). Works in Windows PowerShell 5.1 and PowerShell 7.
$repo = Split-Path $PSScriptRoot
$apiProject = Join-Path $repo 'backend/src/CrippledToe.Api'
# Remembers the web address of your own server once deploy.ps1 has set it up.
$serverFile = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'CrippledToe/server-address.txt'

function Write-Step([string]$text) { Write-Host "`n> $text" -ForegroundColor Cyan }

function Stop-WithError([string]$text) {
    Write-Host "`n$text" -ForegroundColor Red
    Read-Host 'Press Enter to close'
    exit 1
}

function Assert-ToolsInstalled([string[]]$tools) {
    foreach ($tool in $tools) {
        if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
            Stop-WithError "'$tool' was not found. Install it (see app/README.md and backend/README.md), then try again."
        }
    }
}

function Get-ServerAddress {
    if (Test-Path $serverFile) { return (Get-Content $serverFile -TotalCount 1).Trim() }
}
