@echo off
setlocal
cd /d "%~dp0"

set "CLIENT_EXE=%CD%\publish\Client\GameServerManager.UI.exe"

if not exist "%CLIENT_EXE%" (
    echo [ERROR] Client is not published.
    echo Run Publish-All.cmd first.
    pause
    exit /b 1
)

start "" "%CLIENT_EXE%"
exit /b 0
