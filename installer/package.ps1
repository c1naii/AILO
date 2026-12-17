$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$compiler = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (!$compiler) { throw 'Inno Setup 6 is required.' }
& .\build.ps1
$loader = '.build\MicrosoftEdgeWebview2Setup.exe'
if (!(Test-Path $loader)) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $loader
}
Import-Module "$PSHOME\Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1"
$sig = Get-AuthenticodeSignature $loader
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,') { throw 'WebView2 bootstrapper signature verification failed.' }
$staging = Join-Path $env:TEMP ('AILO-package-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $staging, 'release' | Out-Null
& $compiler /Qp "/O$staging" 'installer\AILO.iss'
if ($LASTEXITCODE) { throw 'Inno compilation failed.' }
Get-ChildItem -LiteralPath $staging -Filter 'AILO-Setup-*-x64.exe' -File | Move-Item -Destination 'release' -Force
'AILO installer ready in release'
