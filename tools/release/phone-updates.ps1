# Puts this PC's signing key and push config on the clipboard, one at a time, to paste into GitHub as secrets. The release
# workflow then builds APKs that install over the app built on this PC. Started by phone-updates.bat in the repo root.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../common.ps1')
$newSecretUrl = 'https://github.com/tomasakko/crippled-toe/settings/secrets/actions/new'
$keystoreFile = Join-Path $HOME '.android/debug.keystore'
$pushConfigFile = Join-Path $repo 'app/android/app/google-services.json'

function Save-Secret([string]$name, [string]$value) {
    Write-Step "Secret $name"
    Set-Clipboard $value
    Start-Process $newSecretUrl
    Write-Host "In the browser: type the name $name, paste (Ctrl+V) into Secret, click Add secret."
    Read-Host 'Press Enter here when it is saved' | Out-Null
}

foreach ($file in $keystoreFile, $pushConfigFile) {
    if (-not (Test-Path $file)) { Stop-WithError "Not found: $file. Run this on the PC that built the app on your phone." }
}

try {
    Save-Secret 'ANDROID_KEYSTORE_BASE64' ([Convert]::ToBase64String([IO.File]::ReadAllBytes($keystoreFile)))
    Save-Secret 'GOOGLE_SERVICES_JSON' (Get-Content $pushConfigFile -Raw)
} finally {
    Set-Clipboard ' '   # don't leave the key on the clipboard
}

Write-Host "`nDone. New app versions now install over the one on your phone." -ForegroundColor Green
Read-Host 'Press Enter to close' | Out-Null
