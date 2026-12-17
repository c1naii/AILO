param([switch]$Smoke)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = '1.0.3719.77'
$package = "microsoft.web.webview2.$version.nupkg"
$cache = "$HOME\.nuget\packages\microsoft.web.webview2\$version\$package"
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $compiler)) { throw 'Windows x64 and .NET Framework 4.8 are required.' }
$out = if ($Smoke) { '.build\test' } else { 'dist' }
$sdk = ".build\webview-$version"
New-Item -ItemType Directory -Force -Path $out, "$out\ui", '.build' | Out-Null
if (!(Test-Path "$sdk\LICENSE.txt")) {
    if (!(Test-Path $cache)) {
        $cache = ".build\$package"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/$package" -UseBasicParsing -OutFile $cache
    }
    $sha = [Security.Cryptography.SHA256]::Create()
    $digest = [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes((Resolve-Path $cache).Path))).Replace('-', '')
    $sha.Dispose()
    if ($digest -ne '2F6BE3A10A1A8D6D1FDE986AF4131DAB344F8181FFFE75590824E0F4B037ED73') {
        throw 'Unexpected WebView2 SDK checksum.'
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $cache).Path, "$PSScriptRoot\$sdk")
}
Copy-Item "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll", "$sdk\lib\net462\Microsoft.Web.WebView2.WinForms.dll", "$sdk\runtimes\win-x64\native\WebView2Loader.dll", "$sdk\LICENSE.txt", "$sdk\NOTICE.txt" $out
Copy-Item 'ui\*' "$out\ui"
Copy-Item 'src\ailo.ico' "$out\AILO.ico"
& '.\speech\prepare.ps1' -OutputPath $out
$flags = @('/nologo','/platform:x64','/optimize+','/warnaserror+','/codepage:65001','/win32manifest:src\app.manifest',
    "/out:$out\AILO.exe", "/r:$out\Microsoft.Web.WebView2.Core.dll", "/r:$out\Microsoft.Web.WebView2.WinForms.dll",
    "/r:$(Split-Path $compiler)\Microsoft.VisualBasic.dll", '/r:System.Web.Extensions.dll', '/r:System.Net.Http.dll', '/win32icon:src\ailo.ico')
if ($Smoke) { $flags += '/target:exe', '/define:SMOKE', 'tests\*.cs' }
else { $flags += '/target:winexe' }
& $compiler @flags 'src\*.cs' 'updater\ReleaseInfo.cs'
if ($LASTEXITCODE) { throw 'Compilation failed.' }
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ /codepage:65001 "/out:$out\AILO.Update.exe" /r:System.Web.Extensions.dll 'updater\ReleaseInfo.cs' 'updater\Worker.cs'
if ($LASTEXITCODE) { throw 'Update worker compilation failed.' }
