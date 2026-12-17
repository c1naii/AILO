$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$files = @(git -c core.quotepath=false ls-files)
if ($LASTEXITCODE -or !$files.Count) { throw 'No Git index to check.' }
$blocked = '(?i)(^|/)(\.build|\.agents|\.unlazy|\.unslop-anything|\.obsidian|\.vs|Obsidian AILO|TestResults|dist|release|profiles?|Cinailo|.+\.WebView2|User Data|EBWebView|Local Storage|IndexedDB)(/|$)|(?i)(^|/)(\.env(?:\..*)?|GATES\.md|History(?:-.*)?|Preferences|downloads\.json|site-permissions\.json)$|(?i)\.(exe|dll|nupkg|zip|pfx|pem|key|log)$'
$violations = @($files | Where-Object { $_ -match $blocked })
if ($violations.Count) { throw ('Local or generated material staged: ' + ($violations -join ', ')) }
$wrongImages = @($files | Where-Object {
    $_ -match '(?i)\.(png|jpg|webp|gif|bmp)$' -and $_ -notmatch '^(ui/(moon|pearl)\.png|docs/media/(home|appearance|gaming)\.png)$'
})
if ($wrongImages.Count) { throw ('Review the image allowlist: ' + ($wrongImages -join ', ')) }
git grep --cached -I -l -E '(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|-----BEGIN ([A-Z]+ )?PRIVATE KEY-----)' -- ':!tests/public-tree.ps1'
if ($LASTEXITCODE -eq 0) { throw 'Potential credential in tracked content.' }
if ($LASTEXITCODE -ne 1) { throw 'Credential scan failed.' }
'AILO public tree verified'
