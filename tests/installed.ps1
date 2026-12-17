$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'AILO.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'AILO.lnk'
$wsh = New-Object -ComObject WScript.Shell
$app = $wsh.CreateShortcut($menu).TargetPath
if (!(Test-Path -LiteralPath $app) -or $wsh.CreateShortcut($desktop).TargetPath -ne $app) { throw 'Invalid menu or desktop link' }
$dir = Split-Path $app
if (!(Test-Path -LiteralPath "$dir\unins000.exe")) { throw 'Missing uninstaller' }
if (!(Get-StartApps -Name AILO | Where-Object Name -eq AILO)) { throw 'Not registered in Start' }
function Read-AiloValue([string]$key,[string]$name) {
    (Get-Item -LiteralPath "HKCU:\$key").GetValue($name)
}
$caps = Read-AiloValue 'Software\RegisteredApplications' 'AILO'
if ((Read-AiloValue $caps 'ApplicationName') -ne 'AILO') { throw 'Application name' }
foreach ($name in 'http','https','.htm','.html') {
    $section = if ($name.StartsWith('.')) {'FileAssociations'} else {'URLAssociations'}
    $prog = Read-AiloValue "$caps\$section" $name
    if ($prog -notin 'AILO.URL','AILO.HTML') { throw "Missing $name" }
    $cmd = Read-AiloValue "Software\Classes\$prog\shell\open\command" ''
    if ($cmd -ne ('"' + $app + '" "%1"')) { throw "Invalid link handler $cmd" }
}
$uninstall='Software\Microsoft\Windows\CurrentVersion\Uninstall\{FC4C64A7-BF5B-4883-9734-241959264733}_is1'
if ((Read-AiloValue $uninstall 'Publisher') -ne 'Cinailo Corp') { throw 'Invalid publisher' }
$sha = [Security.Cryptography.SHA256]::Create()
function Get-AiloHash([string]$path) {
    [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path)))
}
$dist = (Resolve-Path .\dist).Path
foreach ($file in (Get-ChildItem -LiteralPath $dist -File -Recurse)) {
    $target = $dir + $file.FullName.Substring($dist.Length)
    if ((Get-AiloHash $file.FullName) -ne (Get-AiloHash $target)) { throw "Mismatched file $target" }
}
$sha.Dispose()
'AILO installation verified'
