param(
    [string]$Configuration = "Release",
    [switch]$NoZip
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

$versionMatch = Select-String -Path (Join-Path $root "src\Launcher\ServerPulse.Launcher\ServerPulse.Launcher.csproj") -Pattern '<Version>([^<]+)</Version>'
$version = if ($versionMatch) { $versionMatch.Matches[0].Groups[1].Value } else { "1.0.0" }
$clientZip = Join-Path $publish "ServerPulse-Client-win-x64.zip"
$releaseZip = Join-Path $releaseDir "ServerPulse-$version-win-x64.zip"
$checksums = Join-Path $releaseDir "SHA256SUMS.txt"

function Invoke-Dotnet {
    param([string[]]$Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet command failed: dotnet $($Arguments -join ' ')"
    }
}

Write-Host "=== ServerPulse release build ($version) ===" -ForegroundColor Cyan

Write-Host "[0/7] Stopping running ServerPulse processes..."
Get-Process -Name "GameServerManager.WebAPI", "GameServerManager.UI", "ServerPulse" -ErrorAction SilentlyContinue |
    Stop-Process -Force -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name = 'ssh.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -like "*localhost.run*" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Start-Sleep -Seconds 2

Write-Host "[1/7] Publishing server..."
Invoke-Dotnet @(
    "publish", (Join-Path $root "src\WebAPI\GameServerManager.WebAPI.csproj"),
    "-c", $Configuration,
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-o", $serverDir
)

Write-Host "[2/7] Publishing client..."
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

Write-Host "[3/7] Packing embedded payload..."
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

Write-Host "[4/7] Building single-file launcher..."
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

Write-Host "[5/7] Packing client for another PC..."
Remove-Item $clientZip -Force -ErrorAction SilentlyContinue
$clientFiles = Get-ChildItem $clientDir -File | Where-Object { $_.Extension -ne ".pdb" }
Compress-Archive -Path $clientFiles.FullName -DestinationPath $clientZip -Force

Write-Host "[6/7] Preparing release folder..."
Remove-Item $releaseDir -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null
Copy-Item (Join-Path $publish "ServerPulse.exe") $releaseDir -Force
Copy-Item $clientZip $releaseDir -Force
Copy-Item (Join-Path $root "README.md") $releaseDir -Force

if (-not $NoZip) {
    Write-Host "[7/7] Packing full release archive..."
    Compress-Archive -Path @(
        (Join-Path $releaseDir "ServerPulse.exe"),
        (Join-Path $releaseDir "ServerPulse-Client-win-x64.zip"),
        (Join-Path $releaseDir "README.md")
    ) -DestinationPath $releaseZip -CompressionLevel Optimal -Force
} else {
    Write-Host "[7/7] Skipping full release archive (-NoZip)."
}

$hashLines = Get-ChildItem $releaseDir -File |
    Where-Object { $_.Name -ne "SHA256SUMS.txt" } |
    Sort-Object Name |
    ForEach-Object {
        $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $($_.Name)"
    }
Set-Content -Path $checksums -Value $hashLines -Encoding ASCII

$launcher = Get-Item (Join-Path $releaseDir "ServerPulse.exe")
$clientArchive = Get-Item (Join-Path $releaseDir "ServerPulse-Client-win-x64.zip")

Write-Host ""
Write-Host "Done." -ForegroundColor Green
Write-Host ("  Launcher: {0} ({1:N1} MB)" -f $launcher.FullName, ($launcher.Length / 1MB))
Write-Host ("  Client:   {0} ({1:N1} MB)" -f $clientArchive.FullName, ($clientArchive.Length / 1MB))
if (Test-Path $releaseZip) {
    $archive = Get-Item $releaseZip
    Write-Host ("  Bundle:   {0} ({1:N1} MB)" -f $archive.FullName, ($archive.Length / 1MB))
}
Write-Host ("  Release:  {0}" -f $releaseDir)
