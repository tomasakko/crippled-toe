@echo off
rem Double-click once so GitHub can build phone updates: it helps you save the signing key and push config there.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\release\phone-updates.ps1" %*
