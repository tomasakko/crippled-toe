# Starts the whole app: updates the code, starts the backend in its own window, waits until it answers,
# then runs the desktop app. Closing the app stops the backend again, except with -Phone. Once deploy.bat has put the backend on your own
# server, only the app starts, so alerts and news takes aren't done twice. Started by start.bat in the repo root.
# Works in Windows PowerShell 5.1 and PowerShell 7.
param(
    [switch]$Demo,     # demo wallet with sample coins at real prices
    [switch]$NoPull,   # skip updating the code from GitHub
    [switch]$Phone,    # also listen on the home network, so the Android app can reach the backend
    [switch]$Updated   # set by the rerun after an update, so a running backend restarts with the new code
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../common.ps1')
$port = 5080
$healthUrl = "http://localhost:$port/health"
$startupTimeout = [TimeSpan]::FromMinutes(3)   # the first run also restores and builds
$pollSeconds = 2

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

function Stop-RunningBackend {
    Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty OwningProcess -Unique |
        ForEach-Object { taskkill /PID $_ /T /F | Out-Null }
    $deadline = (Get-Date) + [TimeSpan]::FromSeconds(30)
    while ((Test-Backend) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds $pollSeconds }
}

function Test-Backend {
    try {
        $response = Invoke-WebRequest $healthUrl -UseBasicParsing -TimeoutSec $pollSeconds
        return $response.StatusCode -eq 200
    } catch {
        return $false
    }
}

# A desktop shortcut that starts everything for this PC and the phone, made once.
function Add-DesktopShortcut {
    $shortcutPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Crippled Toe.lnk'
    if (Test-Path $shortcutPath) { return }
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)
    $shortcut.TargetPath = Join-Path $repo 'start-phone.bat'
    $shortcut.WorkingDirectory = $repo
    $shortcut.IconLocation = Join-Path $repo 'app\windows\runner\resources\app_icon.ico'
    $shortcut.Description = 'Update and start Crippled Toe for this PC and your phone'
    $shortcut.Save()
    Write-Step 'Added a "Crippled Toe" shortcut to your desktop'
}

Assert-ToolsInstalled 'git', 'dotnet', 'flutter'
Add-DesktopShortcut

if (-not $NoPull) {
    Write-Step 'Updating the code'
    # Untracked files (built apps, keys) don't block an update; edits to the code do.
    $changes = git -C $repo status --porcelain --untracked-files=no
    if ($changes) {
        Write-Host 'You have local changes: skipping the update.' -ForegroundColor Yellow
    } else {
        $branch = git -C $repo rev-parse --abbrev-ref HEAD
        if ($branch -ne 'main') {
            Write-Host "Switching from branch '$branch' to main."
            git -C $repo switch main
        }
        $scriptBefore = (Get-FileHash $PSCommandPath).Hash
        $commitBefore = git -C $repo rev-parse HEAD
        git -C $repo pull --ff-only
        if ($LASTEXITCODE -ne 0) { Write-Host 'Update failed; starting the version you have.' -ForegroundColor Yellow }
        $Updated = $Updated -or ((git -C $repo rev-parse HEAD) -ne $commitBefore)
        # This run still holds the old script in memory, so start the new one.
        if ((Get-FileHash $PSCommandPath).Hash -ne $scriptBefore) {
            & $PSCommandPath @PSBoundParameters -NoPull -Updated:$Updated
            exit $LASTEXITCODE
        }
    }
}

$lanAddresses = @()
if ($Phone) {
    $lanAddresses = @(Get-LanAddress)
    if (-not $lanAddresses) { Stop-WithError 'This PC is not on a network, so a phone cannot reach it.' }
}

# The demo wallet and the home network need a backend on this PC.
$server = if ($Demo -or $Phone) { $null } else { Get-ServerAddress }
$flutterArgs = @('run', '-d', 'windows')
$backend = $null
if (-not $server -and $Updated -and (Test-Backend)) {
    Write-Step 'Restarting the backend with the new code'
    Stop-RunningBackend
}
if ($server) {
    Write-Step "Using the backend on https://$server"
    $flutterArgs += "--dart-define=API_BASE_URL=https://$server"
} elseif (Test-Backend) {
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

if ($Phone) {
    Write-Step 'Starting the app (the backend keeps running for your phone; close its window to stop it)'
} else {
    Write-Step 'Starting the app (close its window to stop everything)'
}
Push-Location (Join-Path $repo 'app')
try {
    flutter @flutterArgs
} finally {
    Pop-Location
    if ($backend -and -not $backend.HasExited -and -not $Phone) {
        Write-Step 'Stopping the backend'
        taskkill /PID $backend.Id /T /F | Out-Null
    }
}
