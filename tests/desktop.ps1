$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
& .\build.ps1 -Smoke
$env:AILO_TEST_PROFILE = Join-Path $env:TEMP ('AILO-test-' + [guid]::NewGuid())
$env:AILO_TEST_PHASE = 'desktop'
& .\.build\test\AILO.exe
if ($LASTEXITCODE) { throw 'Desktop checks failed' }
'AILO desktop passed'
