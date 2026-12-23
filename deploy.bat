@echo off
rem Double-click to put the backend of this folder on your own server or Raspberry Pi, or to update it there.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\server\deploy.ps1" %*
