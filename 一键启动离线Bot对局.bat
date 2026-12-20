@echo off
setlocal
rem Optional: pass a map code as the first argument, e.g. mp_eden
set "MAP=%~1"
if "%MAP%"=="" set "MAP=mp_forwardbase_kodai"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0TF2BOT_Offline\Start-OfflineBots.ps1" -Map "%MAP%"
if errorlevel 1 echo. & echo Offline bot mode failed. See the error above.
echo.
pause
