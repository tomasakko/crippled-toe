@echo off
rem Double-click to start Crippled Toe: backend + desktop app. "start.bat -Demo" uses the demo wallet.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\start\start.ps1" %*
