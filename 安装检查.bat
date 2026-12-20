@echo off
chcp 65001 >nul
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0TF2BOT_Offline\tools\Check-ShareInstall.ps1"
echo.
pause
