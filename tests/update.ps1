$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$work = Join-Path (Resolve-Path .).Path ('.build/update-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $work | Out-Null
$fixtureSource = Join-Path $work 'Fixture.cs'
$fixture = Join-Path $work 'Fixture.exe'
$tests = Join-Path $work 'UpdateTests.exe'
@'
using System.IO;
using System.Reflection;
[assembly: AssemblyCompany("Cinailo Corp   ")]
[assembly: AssemblyProduct("AILO   ")]
[assembly: AssemblyFileVersion("12.34.56.0")]
internal static class Fixture {
    private static void Main() { File.WriteAllText("update-test-marker.txt","installed"); }
}
'@ | Set-Content -LiteralPath $fixtureSource -Encoding Ascii
& $compiler /nologo /target:exe "/out:$fixture" $fixtureSource
if ($LASTEXITCODE) { throw 'Fixture compilation failed.' }
& $compiler /nologo /warnaserror+ /target:exe /main:Ailo.UpdateTests /r:System.Web.Extensions.dll "/out:$tests" 'updater\ReleaseInfo.cs' 'updater\Worker.cs' 'tests\fixtures\update\Update.cs'
if ($LASTEXITCODE) { throw 'Updater test compilation failed.' }
& $tests $work $fixture
if ($LASTEXITCODE) { throw 'Updater test failed.' }
