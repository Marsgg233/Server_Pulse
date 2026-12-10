@echo off
setlocal
cd /d "%~dp0"

echo ============================================================
echo  ServerPulse: publishing server and client (win-x64)
echo ============================================================

echo.
echo [1/3] Server...
dotnet publish src\WebAPI\GameServerManager.WebAPI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish\Server
if errorlevel 1 (
    echo [ERROR] Server publish failed.
    pause
    exit /b 1
)

echo.
echo [2/3] Client...
dotnet publish src\GameServerManager.UI\GameServerManager.UI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish\Client
if errorlevel 1 (
    echo [ERROR] Client publish failed.
    pause
    exit /b 1
)

echo.
echo [3/3] Client ZIP for another PC...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$items = Get-ChildItem 'publish\Client' -File | Where-Object { $_.Extension -ne '.pdb' }; Compress-Archive -Path $items.FullName -DestinationPath 'publish\ServerPulse-Client-win-x64.zip' -Force"
if errorlevel 1 (
    echo [WARN] Could not create ZIP. The client folder is still ready in publish\Client.
)

echo.
echo Done.
echo   Server:      publish\Server\GameServerManager.WebAPI.exe
echo   Client:      publish\Client\GameServerManager.UI.exe
echo   Client ZIP:  publish\ServerPulse-Client-win-x64.zip
echo.
pause
