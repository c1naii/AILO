@echo off
setlocal
cd /d "%~dp0"
if not exist "dist\AILO.exe" call Build.cmd
if not exist "dist\AILO.exe" exit /b 1
start "" "dist\AILO.exe"
