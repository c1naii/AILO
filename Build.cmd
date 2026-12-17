@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (
  echo Build failed. Close AILO and check the error above.
  if not defined CI pause
  exit /b 1
)
echo AILO build complete - open dist\AILO.exe
