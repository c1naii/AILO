$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
& .\build.ps1 -Smoke
$env:AILO_TEST_PROFILE = Join-Path $env:TEMP ('AILO-privacy-' + [guid]::NewGuid())
New-Item -ItemType Directory -Force -Path $env:AILO_TEST_PROFILE | Out-Null
Add-Type -AssemblyName System.Speech
function Write-VoiceFixture([string]$Culture,[string]$FileName,[string]$PhraseText) {
    $speech = New-Object System.Speech.Synthesis.SpeechSynthesizer
    try {
        $voice = $speech.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -eq $Culture } | Select-Object -First 1
        if (!$voice) { throw "Windows text-to-speech voice $Culture is required for this synthetic microphone test." }
        $speech.SelectVoice($voice.VoiceInfo.Name)
        $format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,'Sixteen','Mono')
        $speech.SetOutputToWaveFile((Join-Path $env:AILO_TEST_PROFILE $FileName),$format)
        $phrase = New-Object System.Speech.Synthesis.PromptBuilder($voice.VoiceInfo.Culture)
        $phrase.AppendBreak([TimeSpan]::FromMilliseconds(350))
        $phrase.AppendText($PhraseText)
        $phrase.AppendBreak([TimeSpan]::FromMilliseconds(600))
        $speech.Speak($phrase)
    } finally { $speech.Dispose() }
}
Write-VoiceFixture 'ru-RU' 'synthetic-russian.wav' (-join (1050,1072,1082,1072,1103,32,1089,1077,1075,1086,1076,1085,1103,32,1087,1086,1075,1086,1076,1072 | ForEach-Object {[char]$_}))
Write-VoiceFixture 'en-US' 'synthetic-english.wav' 'What is the weather today'
foreach ($phase in 'privacy','privacy-restart','privacy-legacy','privacy-english') {
    $env:AILO_TEST_PHASE = $phase
    & .\.build\test\AILO.exe
    if ($LASTEXITCODE) { throw "AILO failed during $phase" }
}
'AILO privacy passed'
