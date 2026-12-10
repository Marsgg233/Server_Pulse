@echo off
net session >nul 2>&1
if not "%errorlevel%"=="0" (
    echo This script must be run as Administrator.
    pause
    exit /b 1
)

netsh advfirewall firewall add rule name="ServerPulse API 5056" dir=in action=allow protocol=TCP localport=5056
echo Firewall rule added for TCP 5056.
pause
