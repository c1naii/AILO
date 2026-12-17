$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
& .\build.ps1 -Smoke
$env:AILO_TEST_PROFILE = Join-Path $env:TEMP ('AILO-test-' + [guid]::NewGuid())
foreach ($phase in 'options','options-restart') {
    $env:AILO_TEST_PHASE = $phase
    & .\.build\test\AILO.exe
    if ($LASTEXITCODE) { throw "AILO failed during $phase" }
}
'AILO options passed'
