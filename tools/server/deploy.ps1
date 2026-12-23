# Puts the backend on your own Linux server, or updates it there: builds it, sends it over SSH together with this
# PC's user secrets, and runs install.sh. Started by deploy.bat. Steps: "Your own server" in backend/README.md.
param([string]$Address)   # the server's web address; asked once and remembered

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../common.ps1')

$minPasswordLength = 12
$uploadFolder = 'crippled-toe-upload'
$sshKey = Join-Path $HOME '.ssh/crippled_toe'
$sshOptions = @('-i', $sshKey, '-o', 'IdentitiesOnly=yes', '-o', 'StrictHostKeyChecking=accept-new')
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

    Write-Host "Type the server's root password once (nothing shows while you type). After this, only this PC's key gets in."
    $publicKey = (Get-Content "$sshKey.pub" -TotalCount 1).Trim()
    ssh -n @sshOptions $login "umask 077; mkdir -p .ssh; echo '$publicKey' >> .ssh/authorized_keys"
    Assert-Succeeded "Could not sign in to $Address."
}

function Test-Https {
    try {
        return (Invoke-WebRequest "https://$Address/health" -UseBasicParsing -TimeoutSec 10).StatusCode -eq 200
    } catch {
        return $false
    }
}

Assert-ToolsInstalled 'dotnet', 'flutter', 'ssh', 'scp', 'ssh-keygen', 'tar'

if (-not $Address) { $Address = Get-ServerAddress }
if (-not $Address) { $Address = Read-Host 'Web address of the server (e.g. crippled-toe.duckdns.org)' }
$Address = $Address.Trim() -replace '^https?://', '' -replace '/+$', ''
try {
    $serverIp = [System.Net.Dns]::GetHostAddresses($Address)[0].IPAddressToString
} catch {
    Stop-WithError "'$Address' does not lead to a server yet. Check the name and its IP address."
}
$login = "root@$Address"

$secrets = Read-UserSecrets
if ("$($secrets.'Auth:Password')".Length -lt $minPasswordLength) {
    Stop-WithError "Anyone on the internet can try the login, so first set a password of at least $minPasswordLength characters (see `"Login`" in backend/README.md)."
}

$work = Join-Path ([IO.Path]::GetTempPath()) "crippled-toe-deploy-$PID"
try {
    Write-Step 'Building the backend for Linux'
    dotnet publish $apiProject -c Release -r linux-x64 --self-contained true -o (Join-Path $work 'app') --nologo -v quiet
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

    Write-Step "Signing in to $Address ($serverIp)"
    Install-SshKey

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

    ssh -n @sshOptions $login "bash $uploadFolder/install.sh $Address; result=`$?; rm -rf $uploadFolder; exit `$result"
    Assert-Succeeded 'The installation failed; see the messages above.'
} finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}

Write-Step 'Checking https'
$deadline = (Get-Date) + $httpsTimeout
while (-not (Test-Https)) {
    if ((Get-Date) -gt $deadline) {
        Stop-WithError "The backend runs, but https://$Address does not answer. Check that the name leads to the server's IP address, then run this again."
    }
    Start-Sleep -Seconds 3
}
New-Item -ItemType Directory -Force (Split-Path $serverFile) | Out-Null
Set-Content $serverFile $Address

Write-Host "`nThe backend is live on https://$Address" -ForegroundColor Green
Write-Host "In the app: Settings > Backend > Server address https://$Address, then sign in."
Write-Host "On an iPad or iPhone: open https://$Address in Safari and add it to the Home Screen."
Write-Host "For Bitvavo: make a View access only key with $serverIp in its IP whitelist."
Read-Host 'Press Enter to close'
