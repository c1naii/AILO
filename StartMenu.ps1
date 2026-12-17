$ErrorActionPreference = 'Stop'
$app = (Resolve-Path "$PSScriptRoot\dist\AILO.exe").Path
$folder = [Environment]::GetFolderPath('Programs')
$link = Join-Path $folder 'AILO.lnk'
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
if ((Test-Path -LiteralPath $link) -and $shortcut.TargetPath -ne $app) {
    throw 'Another AILO shortcut already exists in the Start menu.'
}
$shortcut.TargetPath = $app
$shortcut.WorkingDirectory = Split-Path $app
$shortcut.IconLocation = "$PSScriptRoot\dist\AILO.ico,0"
$shortcut.Description = 'AILO | Cinailo Corp'
$shortcut.Save()
Write-Output 'AILO is available in Start.'
