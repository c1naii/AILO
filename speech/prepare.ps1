param([Parameter(Mandatory=$true)][string]$OutputPath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$native = '.build/vosk-0.3.38'
$model = '.build/vosk-model-small-ru-0.22'
$englishModel = '.build/vosk-model-small-en-us-0.15'
function Install-SpeechArchive([string]$Url,[string]$Archive,[string]$Expected,[string]$Target) {
    if (!(Test-Path -LiteralPath $Archive)) {
        $temporary = "$Archive.download"
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $temporary
        if ((Get-FileHash -LiteralPath $temporary).Hash -ne $Expected) { throw "Unexpected speech archive checksum: $Url" }
        Move-Item -LiteralPath $temporary -Destination $Archive -Force
    }
    if ((Get-FileHash -LiteralPath $Archive).Hash -ne $Expected) { throw "Unexpected speech archive checksum: $Archive" }
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Archive).Path, (Join-Path $PWD $Target))
}
if (!(Test-Path "$native/build/lib/win-x64/libvosk.dll")) {
    Install-SpeechArchive 'https://api.nuget.org/v3-flatcontainer/vosk/0.3.38/vosk.0.3.38.nupkg' '.build/vosk.0.3.38.nupkg' 'D01F96E306F3B6ABD68BD0EEF6D8AACB15C870B7873A74074C775B13DD50397F' $native
}
if (!(Test-Path "$model/am/final.mdl")) {
    Install-SpeechArchive 'https://alphacephei.com/vosk/models/vosk-model-small-ru-0.22.zip' '.build/vosk-model-small-ru-0.22.zip' '961D5FF98A17F4AA6DE69864D0AA71FA5BAC682301D2B5D17A3F24C5C99A46D4' '.build'
}
if (!(Test-Path "$englishModel/am/final.mdl")) {
    Install-SpeechArchive 'https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip' '.build/vosk-model-small-en-us-0.15.zip' '30F26242C4EB449F948E42CB302DD7A686CB29A3423A8367F99FF41780942498' '.build'
}
New-Item -ItemType Directory -Force -Path "$OutputPath/voice-ru", "$OutputPath/voice-en" | Out-Null
Copy-Item "$native/build/lib/win-x64/*.dll" $OutputPath
Copy-Item "$model/*" "$OutputPath/voice-ru" -Recurse -Force
Copy-Item "$englishModel/*" "$OutputPath/voice-en" -Recurse -Force
Copy-Item 'speech/NOTICE.txt' "$OutputPath/VOICE-NOTICE.txt"
Copy-Item 'speech/APACHE-LICENSE.txt' "$OutputPath/VOICE-LICENSE.txt"
