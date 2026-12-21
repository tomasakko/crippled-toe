# Starts the whole app: updates the code, starts the backend in its own window, waits until it answers,
# then runs the desktop app. Closing the app stops the backend again. Started by start.bat in the repo root.
# Works in Windows PowerShell 5.1 and PowerShell 7.
param(
    [switch]$Demo,     # demo wallet with sample coins at real prices
    [switch]$NoPull,   # skip updating the code from GitHub
    [switch]$Phone     # also listen on the home network, so the Android app can reach the backend
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$apiProject = Join-Path $repo 'backend\src\CrippledToe.Api'
$port = 5080
$healthUrl = "http://localhost:$port/health"
$startupTimeout = [TimeSpan]::FromMinutes(3)   # the first run also restores and builds
$pollSeconds = 2

function Write-Step([string]$text) { Write-Host "`n> $text" -ForegroundColor Cyan }

function Stop-WithError([string]$text) {
    Write-Host "`n$text" -ForegroundColor Red
    Read-Host 'Press Enter to close'
    exit 1
}

# This PC's addresses on networks with a router, the one Windows prefers first.
function Get-LanAddress {
    Get-NetIPConfiguration |
        Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } |
        Sort-Object { $_.NetIPv4Interface.InterfaceMetric } |
        ForEach-Object { $_.IPv4Address.IPAddress }
}

function Test-ListensOnNetwork {
    $listeners = Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue
    return [bool]($listeners | Where-Object { $_.LocalAddress -in '0.0.0.0', '::' })
}

function Test-PasswordSet {
    try {
        return (Invoke-RestMethod "http://localhost:$port/api/auth/status" -TimeoutSec $pollSeconds).passwordSet
    } catch {
        return $false
    }
}

function Test-Backend {
    try {
        $response = Invoke-WebRequest $healthUrl -UseBasicParsing -TimeoutSec $pollSeconds
        return $response.StatusCode -eq 200
    } catch {
        return $false
    }
}

foreach ($tool in 'git', 'dotnet', 'flutter') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
        Stop-WithError "'$tool' was not found. Install it (see app/README.md and backend/README.md), then try again."
    }
}

if (-not $NoPull) {
    Write-Step 'Updating the code'
    $branch = git -C $repo rev-parse --abbrev-ref HEAD
    $changes = git -C $repo status --porcelain
    if ($branch -ne 'main') {
        Write-Host "On branch '$branch', not main: skipping the update." -ForegroundColor Yellow
    } elseif ($changes) {
        Write-Host 'You have local changes: skipping the update.' -ForegroundColor Yellow
    } else {
        git -C $repo pull --ff-only
        if ($LASTEXITCODE -ne 0) { Write-Host 'Update failed; starting the version you have.' -ForegroundColor Yellow }
    }
}

$lanAddresses = @()
if ($Phone) {
    $lanAddresses = @(Get-LanAddress)
    if (-not $lanAddresses) { Stop-WithError 'This PC is not on a network, so a phone cannot reach it.' }
}

$backend = $null
if (Test-Backend) {
    if ($Phone -and -not (Test-ListensOnNetwork)) {
        Stop-WithError 'The backend already runs for this PC only. Close the app (and the backend window), then try again.'
    }
    Write-Step 'Backend is already running'
} else {
    Write-Step 'Starting the backend in its own window'
    $runArgs = 'dotnet run'
    if ($Demo) { $runArgs += ' --Exchanges:Demo:Enabled=true' }
    if ($Phone) {
        # Quoted: the backend window would read a bare ; as the end of the command.
        $hosts = (@('localhost', '127.0.0.1') + $lanAddresses) -join ';'
        $runArgs += " --urls http://*:$port --AllowedHosts '$hosts'"
    }
    $backend = Start-Process powershell -WorkingDirectory $apiProject -PassThru -ArgumentList @(
        '-NoExit', '-Command', "`$Host.UI.RawUI.WindowTitle = 'Crippled Toe backend'; $runArgs"
    )

    Write-Host 'Waiting for it to answer (the first start takes a minute)' -NoNewline
    $deadline = (Get-Date) + $startupTimeout
    while (-not (Test-Backend)) {
        if ($backend.HasExited) { Stop-WithError 'The backend window closed before the backend started.' }
        if ((Get-Date) -gt $deadline) {
            Stop-WithError 'The backend did not start in time. Check its window for the error.'
        }
        Write-Host '.' -NoNewline
        Start-Sleep -Seconds $pollSeconds
    }
    Write-Host ' ready.' -ForegroundColor Green
}

if ($Phone) {
    Write-Step "On your phone: Settings > Backend > Server address http://$($lanAddresses[0]):$port"
    Write-Host 'If Windows asks about network access, allow it on private networks.'
    if (-not (Test-PasswordSet)) {
        Write-Host 'No backend password is set, so the phone will be refused. See "Login" in backend/README.md.' -ForegroundColor Yellow
    }
}

Write-Step 'Starting the app (close its window to stop everything)'
Push-Location (Join-Path $repo 'app')
try {
    flutter run -d windows
} finally {
    Pop-Location
    if ($backend -and -not $backend.HasExited) {
        Write-Step 'Stopping the backend'
        taskkill /PID $backend.Id /T /F | Out-Null
    }
}
