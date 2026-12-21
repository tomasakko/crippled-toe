@echo off
rem Double-click to start Crippled Toe so your phone can reach it too (same home network). Prints the address to use.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\start\start.ps1" -Phone %*
