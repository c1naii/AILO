@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0installer\package.ps1"
if errorlevel 1 (
  echo Close AILO and check the error above.
  if not defined CI pause
  exit /b 1
)
