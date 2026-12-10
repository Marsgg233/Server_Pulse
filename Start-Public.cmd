@echo off
setlocal
cd /d "%~dp0"

call "%~dp0Start-Server.cmd"
if errorlevel 1 exit /b 1

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start-public.ps1"
if errorlevel 1 (
    echo.
    echo Public tunnel failed. For a same-network demo use the host IP instead:
    powershell -NoProfile -Command "Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } | Select-Object InterfaceAlias, IPAddress | Format-Table -AutoSize"
)
echo.
pause
