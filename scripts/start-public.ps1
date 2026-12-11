$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$logDir = Join-Path $root "logs"
$publish = Join-Path $root "publish"
$outLog = Join-Path $logDir "tunnel.out.log"
$errLog = Join-Path $logDir "tunnel.err.log"
$urlFile = Join-Path $publish "public-url.txt"

New-Item -ItemType Directory -Force -Path $logDir | Out-Null
New-Item -ItemType Directory -Force -Path $publish | Out-Null

$ssh = Get-Command ssh.exe -ErrorAction SilentlyContinue
if (-not $ssh) {
    Write-Host "OpenSSH client not found. Install 'OpenSSH Client' in Windows optional features." -ForegroundColor Red
    exit 1
}

# Check that the local server is running.
try {
    $health = Invoke-WebRequest "http://127.0.0.1:5056/health" -UseBasicParsing -TimeoutSec 3
    if ($health.StatusCode -ne 200) { throw "bad status" }
}
catch {
    Write-Host "ServerPulse server is not running on port 5056." -ForegroundColor Red
    Write-Host "Run Start-Server.cmd first." -ForegroundColor Yellow
    exit 1
}

# Stop previous localhost.run tunnels only (do not touch other SSH sessions).
Get-CimInstance Win32_Process -Filter "Name = 'ssh.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -like "*localhost.run*" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

Remove-Item $outLog, $errLog -ErrorAction SilentlyContinue

Write-Host "Starting HTTPS tunnel via localhost.run..." -ForegroundColor Cyan

$arguments = @(
    "-T",
    "-o", "StrictHostKeyChecking=no",
    "-o", "UserKnownHostsFile=NUL",
    "-o", "ConnectTimeout=20",
    "-o", "ServerAliveInterval=30",
    "-o", "ServerAliveCountMax=3",
    "-o", "ExitOnForwardFailure=yes",
    "-R", "80:127.0.0.1:5056",
    "localhost.run",
    "--", "--output", "json"
)

$process = Start-Process -FilePath $ssh.Source `
    -ArgumentList $arguments `
    -WindowStyle Hidden `
    -RedirectStandardOutput $outLog `
    -RedirectStandardError $errLog `
    -PassThru

$publicUrl = $null
$address = $null

for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep -Milliseconds 500

    if (Test-Path $outLog) {
        $text = Get-Content $outLog -Raw -ErrorAction SilentlyContinue
        if ([string]::IsNullOrWhiteSpace($text)) {
            $text = ""
        }

        $match = [regex]::Match($text, '"address":"([^"]+)"')
        if ($match.Success) {
            $address = $match.Groups[1].Value
            $publicUrl = "https://$address"
            break
        }
    }

    if ($process.HasExited) {
        break
    }
}

if (-not $publicUrl) {
    Write-Host ""
    Write-Host "Could not get a public URL." -ForegroundColor Red
    Write-Host "Check the logs:" -ForegroundColor Yellow
    Write-Host "  $outLog"
    Write-Host "  $errLog"
    if (Test-Path $errLog) { Get-Content $errLog -Tail 20 }
    exit 1
}

$publicUrl | Set-Content $urlFile -Encoding ASCII
Set-Clipboard -Value $publicUrl

Write-Host ""
Write-Host "============================================================" -ForegroundColor Green
Write-Host " PUBLIC HTTPS URL" -ForegroundColor Green
Write-Host " $publicUrl" -ForegroundColor Yellow
Write-Host "============================================================" -ForegroundColor Green
Write-Host ""
Write-Host "1. The URL is copied to the clipboard." -ForegroundColor White
Write-Host "2. On the college PC run GameServerManager.UI.exe." -ForegroundColor White
Write-Host "3. Paste this URL into the 'Server address' field." -ForegroundColor White
Write-Host "4. Login: admin / admin123" -ForegroundColor White
Write-Host ""
Write-Host "Keep this PC and the tunnel process running while the public link is needed." -ForegroundColor Yellow
Write-Host "If the URL stops working, run Start-Public.cmd again." -ForegroundColor Yellow
Write-Host "To stop the tunnel later, run Stop-Public.cmd." -ForegroundColor DarkGray
Write-Host "Saved to: $urlFile" -ForegroundColor DarkGray
