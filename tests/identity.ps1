$ErrorActionPreference = 'Stop'
$app = Get-Item "$PSScriptRoot\..\dist\AILO.exe"
$v = $app.VersionInfo
if ($v.FileDescription -ne 'AILO' -or $v.CompanyName -ne 'Cinailo Corp' -or $v.ProductName -ne 'AILO' -or $v.LegalCopyright -notlike '*Cinailo Corp*' -or $v.ProductVersion -ne '0.6.0') { throw 'Incorrect metadata' }
Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Icon]::ExtractAssociatedIcon($app.FullName)
$bmp = $icon.ToBitmap()
$moon = $bmp.GetPixel([int]($bmp.Width/5),[int]($bmp.Height/2))
if ($bmp.GetPixel(0,0).A -ne 0 -or $moon.A -lt 200 -or $moon.B -lt 100 -or $moon.R -gt $moon.B) { throw 'Unexpected icon' }
$bmp.Dispose()
$icon.Dispose()
'AILO identity passed'
