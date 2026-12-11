@echo off
setlocal
cd /d "%~dp0"

echo ============================================================
echo  ServerPulse: building release (server + client + launcher)
echo ============================================================
echo.
echo This stops any running ServerPulse server/client first.
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Build-Release.ps1"
if errorlevel 1 (
    echo.
    echo [ERROR] Release build failed.
    pause
    exit /b 1
)

echo.
echo Release files are ready:
echo   publish\ServerPulse.exe
echo   publish\ServerPulse-Client-win-x64.zip
echo   release\ServerPulse.exe
echo   release\ServerPulse-Client-win-x64.zip
echo   release\ServerPulse-1.0.0-win-x64.zip
echo   release\SHA256SUMS.txt
echo.
pause
