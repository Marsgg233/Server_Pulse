param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$publish = Join-Path $root "publish"
$serverDir = Join-Path $publish "Server"
$clientDir = Join-Path $publish "Client"
$stage = Join-Path $publish "payload"
$payload = Join-Path $publish "payload.zip"
$launcherDir = Join-Path $publish "Launcher"
$releaseDir = Join-Path $root "release"

function Invoke-Dotnet {
    param([string[]]$Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet command failed: dotnet $($Arguments -join ' ')"
    }
}

Write-Host "=== ServerPulse release build ===" -ForegroundColor Cyan

Write-Host "[0/6] Stopping running ServerPulse processes..."
Get-Process -Name "GameServerManager.WebAPI", "GameServerManager.UI", "ServerPulse" -ErrorAction SilentlyContinue |
    Stop-Process -Force -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name = 'ssh.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -like "*localhost.run*" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Start-Sleep -Seconds 2

Write-Host "[1/6] Publishing server..."
Invoke-Dotnet @(
    "publish", (Join-Path $root "src\WebAPI\GameServerManager.WebAPI.csproj"),
    "-c", $Configuration,
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-o", $serverDir
)

Write-Host "[2/6] Publishing client..."
Invoke-Dotnet @(
    "publish", (Join-Path $root "src\GameServerManager.UI\GameServerManager.UI.csproj"),
    "-c", $Configuration,
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-o", $clientDir
)

Remove-Item (Join-Path $serverDir "*.pdb") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $serverDir "serverpulse.db*") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $serverDir "web.config") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $clientDir "*.pdb") -Force -ErrorAction SilentlyContinue

Write-Host "[3/6] Packing embedded payload..."
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path (Join-Path $stage "server"), (Join-Path $stage "client") -Force | Out-Null

Copy-Item (Join-Path $serverDir "GameServerManager.WebAPI.exe") (Join-Path $stage "server") -Force
Copy-Item (Join-Path $serverDir "appsettings.json") (Join-Path $stage "server") -Force
if (Test-Path (Join-Path $serverDir "appsettings.Development.json")) {
    Copy-Item (Join-Path $serverDir "appsettings.Development.json") (Join-Path $stage "server") -Force
}

Copy-Item (Join-Path $clientDir "GameServerManager.UI.exe") (Join-Path $stage "client") -Force

Remove-Item $payload -Force -ErrorAction SilentlyContinue
Compress-Archive -Path (Join-Path $stage "server"), (Join-Path $stage "client") -DestinationPath $payload -CompressionLevel Optimal -Force
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "[4/6] Building single-file launcher..."
Remove-Item $launcherDir -Recurse -Force -ErrorAction SilentlyContinue
Invoke-Dotnet @(
    "publish", (Join-Path $root "src\Launcher\ServerPulse.Launcher\ServerPulse.Launcher.csproj"),
    "-c", $Configuration,
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:PayloadFile=$payload",
    "-o", $launcherDir
)

Copy-Item (Join-Path $launcherDir "ServerPulse.exe") (Join-Path $publish "ServerPulse.exe") -Force
Remove-Item (Join-Path $launcherDir "ServerPulse.pdb") -Force -ErrorAction SilentlyContinue

Write-Host "[5/6] Packing client for another PC..."
$clientZip = Join-Path $publish "ServerPulse-Client-win-x64.zip"
Remove-Item $clientZip -Force -ErrorAction SilentlyContinue
$clientFiles = Get-ChildItem $clientDir -File | Where-Object { $_.Extension -ne ".pdb" }
Compress-Archive -Path $clientFiles.FullName -DestinationPath $clientZip -Force

Write-Host "[6/6] Preparing release folder..."
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null
Copy-Item (Join-Path $publish "ServerPulse.exe") $releaseDir -Force
Copy-Item $clientZip $releaseDir -Force
Copy-Item (Join-Path $root "README.md") $releaseDir -Force

$launcher = Get-Item (Join-Path $publish "ServerPulse.exe")
$clientArchive = Get-Item $clientZip

Write-Host ""
Write-Host "Done." -ForegroundColor Green
Write-Host ("  Launcher: {0} ({1:N1} MB)" -f $launcher.FullName, ($launcher.Length / 1MB))
Write-Host ("  Client:   {0} ({1:N1} MB)" -f $clientArchive.FullName, ($clientArchive.Length / 1MB))
Write-Host ("  Release:  {0}" -f $releaseDir)
