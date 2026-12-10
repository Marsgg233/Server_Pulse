@echo off
setlocal
cd /d "%~dp0"

set "SERVER_EXE=%CD%\publish\Server\GameServerManager.WebAPI.exe"

if not exist "%SERVER_EXE%" (
    echo [ERROR] Server is not published.
    echo Run Publish-All.cmd first.
    pause
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "try { $r = Invoke-WebRequest 'http://127.0.0.1:5056/health' -UseBasicParsing -TimeoutSec 1; if ($r.StatusCode -eq 200) { exit 0 } } catch {}; exit 1"
if "%errorlevel%"=="0" (
    echo ServerPulse server is already running on port 5056.
    exit /b 0
)

echo Starting ServerPulse server on 0.0.0.0:5056...
start "ServerPulse Server" /min /d "%CD%\publish\Server" "%SERVER_EXE%"

powershell -NoProfile -ExecutionPolicy Bypass -Command "$ok=$false; for($i=0; $i -lt 40; $i++){ try { $r=Invoke-WebRequest 'http://127.0.0.1:5056/health' -UseBasicParsing -TimeoutSec 1; if($r.StatusCode -eq 200){ $ok=$true; break } } catch {}; Start-Sleep -Milliseconds 500 }; if($ok){ exit 0 } else { exit 1 }"
if not "%errorlevel%"=="0" (
    echo [ERROR] Server did not start. Check the ServerPulse Server window.
    pause
    exit /b 1
)

echo Server is ready: http://localhost:5056
exit /b 0
