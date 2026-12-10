@echo off
setlocal
cd /d "%~dp0"

call "%~dp0Start-Server.cmd"
if errorlevel 1 exit /b 1

call "%~dp0Start-Client.cmd"
exit /b 0
