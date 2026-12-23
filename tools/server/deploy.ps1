# Puts the backend on your own Linux server or Raspberry Pi, or updates it there: builds it, sends it over SSH together
# with this PC's user secrets, and runs install.sh. Started by deploy.bat. Steps: "Your own server" and "On a Raspberry
# Pi" in backend/README.md.
param([string]$Address)   # the server's web address, or a Pi's name at home; asked once and remembered

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../common.ps1')

$minPasswordLength = 12
$uploadFolder = 'crippled-toe-upload'
$sshKey = Join-Path $HOME '.ssh/crippled_toe'
$sshOptions = @('-i', $sshKey, '-o', 'IdentitiesOnly=yes', '-o', 'StrictHostKeyChecking=accept-new')
# Names and addresses that only work at home or inside Tailscale, so the server gets its https from Tailscale.
$homeAddress = '\.(local|ts\.net)$|^(10|192\.168|172\.(1[6-9]|2\d|3[01]))\.[\d.]+$'
$runtimes = @{ amd64 = 'linux-x64'; arm64 = 'linux-arm64' }   # by what dpkg calls the processor
$httpsTimeout = [TimeSpan]::FromMinutes(2)   # the first certificate takes a moment
# Passwords can hold any character: read dotnet's output and write to ssh as UTF-8 (Windows PowerShell 5.1 doesn't).
$OutputEncoding = [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false

function Assert-Succeeded([string]$problem) {
    if ($LASTEXITCODE -ne 0) { Stop-WithError $problem }
}

function Read-UserSecrets {
    $lines = dotnet user-secrets list --json --project $apiProject
    Assert-Succeeded 'Could not read the user secrets.'
    return ($lines | Where-Object { $_ -notmatch '^//' }) -join "`n" | ConvertFrom-Json
}

function Install-SshKey {
    if (-not (Test-Path $sshKey)) {
        New-Item -ItemType Directory -Force (Split-Path $sshKey) | Out-Null
        Write-Host 'Making a key for the server. Press Enter twice for no passphrase.'
        ssh-keygen -q -t ed25519 -C crippled-toe -f $sshKey
        Assert-Succeeded 'Could not make an SSH key.'
    }
    ssh -n -q @sshOptions -o BatchMode=yes $login true
    if ($LASTEXITCODE -eq 0) { return }

    $publicKey = (Get-Content "$sshKey.pub" -TotalCount 1).Trim()
    $addKey = "sh -c 'umask 077; mkdir -p /root/.ssh; cat >> /root/.ssh/authorized_keys'"
    if ($atHome) {
        # A Pi has no root password: its own user adds the key.
        $user = (Read-Host 'User name you chose for the Pi').Trim()
        Write-Host "Type that user's password when asked, up to twice (nothing shows while you type). After this, only this PC's key gets in."
        ssh -t @sshOptions "$user@$Address" "echo '$publicKey' | sudo $addKey"
    } else {
        Write-Host "Type the server's root password once (nothing shows while you type). After this, only this PC's key gets in."
        ssh -n @sshOptions $login "echo '$publicKey' | $addKey"
    }
    Assert-Succeeded "Could not sign in to $Address."
}

function Get-Runtime {
    $processor = ssh -n @sshOptions $login 'dpkg --print-architecture'
    Assert-Succeeded "Could not sign in to $Address."
    $runtime = $runtimes["$processor".Trim()]
    if (-not $runtime) {
        Stop-WithError "The backend needs a 64-bit system, and this one is '$processor'. On a Raspberry Pi 3 or newer, install Raspberry Pi OS Lite (64-bit)."
    }
    return $runtime
}

function Test-Https {
    try {
        return (Invoke-WebRequest "https://$webAddress/health" -UseBasicParsing -TimeoutSec 10).StatusCode -eq 200
    } catch {
        return $false
    }
}

Assert-ToolsInstalled 'dotnet', 'flutter', 'ssh', 'scp', 'ssh-keygen', 'tar'

if (-not $Address) { $Address = Get-ServerAddress }
if (-not $Address) { $Address = Read-Host 'Web address of the server (e.g. crippled-toe.duckdns.org), or crippled-toe.local for a Raspberry Pi' }
$Address = $Address.Trim() -replace '^https?://', '' -replace '/+$', ''
try {
    $serverIp = [System.Net.Dns]::GetHostAddresses($Address)[0].IPAddressToString
} catch {
    Stop-WithError "'$Address' does not lead to a server yet. Check the name and its IP address, and that a Raspberry Pi is on and on the same network."
}
$atHome = $Address -match $homeAddress
$login = "root@$Address"

$secrets = Read-UserSecrets
if ("$($secrets.'Auth:Password')".Length -lt $minPasswordLength) {
    Stop-WithError "Anyone on the internet can try the login, so first set a password of at least $minPasswordLength characters (see `"Login`" in backend/README.md)."
}

$work = Join-Path ([IO.Path]::GetTempPath()) "crippled-toe-deploy-$PID"
try {
    Write-Step "Signing in to $Address ($serverIp)"
    Install-SshKey
    $runtime = Get-Runtime

    Write-Step "Building the backend for $runtime"
    dotnet publish $apiProject -c Release -r $runtime --self-contained true -o (Join-Path $work 'app') --nologo -v quiet
    Assert-Succeeded 'The build failed.'

    Write-Step 'Building the web version of the app'
    # "/" is the address it is opened on, and its engine comes along instead of from Google's servers.
    Push-Location (Join-Path $repo 'app')
    flutter build web --release --no-web-resources-cdn --no-wasm-dry-run --dart-define=API_BASE_URL=/ -o (Join-Path $work 'app/wwwroot')
    Pop-Location
    Assert-Succeeded 'The web build failed.'

    Push-Location $work   # some tar versions read "C:" in a path as a server name
    tar -czf backend.tar.gz -C app .
    Pop-Location
    Assert-Succeeded 'Could not pack the build.'

    Write-Step 'Sending the backend and its settings'
    ssh -n @sshOptions $login "rm -rf $uploadFolder && mkdir -m 700 $uploadFolder"
    Assert-Succeeded 'Could not prepare the upload.'
    scp -q @sshOptions (Join-Path $work 'backend.tar.gz') (Join-Path $PSScriptRoot 'install.sh') `
        (Join-Path $PSScriptRoot 'crippled-toe.service') "${login}:$uploadFolder/"
    Assert-Succeeded 'The upload failed.'

    $firebaseFile = $secrets.'Push:Fcm:CredentialsFile'
    if ($firebaseFile) {
        if (-not (Test-Path $firebaseFile)) { Stop-WithError "The Firebase file '$firebaseFile' (Push:Fcm:CredentialsFile) does not exist." }
        scp -q @sshOptions $firebaseFile "${login}:$uploadFolder/firebase.json"
        Assert-Succeeded 'Sending the Firebase file failed.'
        $secrets.'Push:Fcm:CredentialsFile' = '/etc/crippled-toe/firebase.json'
    }
    # Piped, so the secrets never touch this PC's disk again or a command line.
    $secrets | ConvertTo-Json | ssh @sshOptions $login "umask 077; cat > $uploadFolder/appsettings.Production.json"
    Assert-Succeeded 'Sending the settings failed.'

    $installFor = if ($atHome) { '--tailscale' } else { $Address }
    ssh -n @sshOptions $login "bash $uploadFolder/install.sh $installFor; result=`$?; rm -rf $uploadFolder; exit `$result"
    Assert-Succeeded 'The installation failed; see the messages above.'

    $webAddress = $Address
    if ($atHome) {
        $webAddress = "$(ssh -n @sshOptions $login 'cat /etc/crippled-toe/web-address')".Trim()
        Assert-Succeeded 'Could not read the web address Tailscale gave the server.'
        # Bitvavo sees the address of the home's internet connection, not the Pi's own.
        $serverIp = ssh -n @sshOptions $login 'curl -4fsS --max-time 10 https://checkip.amazonaws.com'
        if (-not $serverIp) { $serverIp = "your home's public IPv4 address" }
    }
} finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}

Write-Step 'Checking https'
$deadline = (Get-Date) + $httpsTimeout
while (-not (Test-Https)) {
    if ((Get-Date) -gt $deadline) {
        $check = if ($atHome) { 'Check that Tailscale is on on this PC, with the same account' } else { "Check that the name leads to the server's IP address" }
        Stop-WithError "The backend runs, but https://$webAddress does not answer. $check, then run this again."
    }
    Start-Sleep -Seconds 3
}
New-Item -ItemType Directory -Force (Split-Path $serverFile) | Out-Null
Set-Content $serverFile $webAddress

Write-Host "`nThe backend is live on https://$webAddress" -ForegroundColor Green
Write-Host "In the app: Settings > Backend > Server address https://$webAddress, then sign in."
Write-Host "On an iPad or iPhone: open https://$webAddress in Safari and add it to the Home Screen."
Write-Host "For Bitvavo: make a View access only key with $serverIp in its IP whitelist."
Read-Host 'Press Enter to close'
