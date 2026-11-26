<#
Placeholder dialogue with Windows built-in TTS (System.Speech).
Renders every line in script/cues.csv (plus the two reference lines) to
audio/dialogue/_tts_raw/<clip_id>.wav at 48 kHz / 16-bit / mono.
tools/tts_post.py then pitch-shifts per character and writes audio/dialogue/<clip_id>.wav.

    powershell -ExecutionPolicy Bypass -File tools/tts_placeholder.ps1
    python tools/tts_post.py
    python tools/build_stems.py

Only Microsoft David (male) and Zira (female) ship with Windows, so characters
are separated by voice + rate here and by pitch in tts_post.py.
Replace with real recordings when they exist (real clips simply overwrite these).
#>
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "audio\dialogue\_tts_raw"
New-Item -ItemType Directory -Force $out | Out-Null

Add-Type -AssemblyName System.Speech
$voice = @{ WIT="Microsoft David Desktop"; DEC="Microsoft David Desktop"; REG="Microsoft David Desktop"; BNC="Microsoft David Desktop";
            MIA="Microsoft Zira Desktop";  JUN="Microsoft Zira Desktop";  BAR="Microsoft Zira Desktop";  COA="Microsoft Zira Desktop" }
# SAPI rate -10..10 (applied before the pitch resample in tts_post.py, which also changes tempo)
$rate  = @{ WIT=2; DEC=3; REG=3; BNC=3; MIA=1; JUN=2; BAR=2; COA=1 }

$lines = Import-Csv (Join-Path $root "script\cues.csv") | ForEach-Object { [pscustomobject]@{ id=$_.clip_id; spk=$_.speaker; text=$_.text } }
$lines += [pscustomobject]@{ id="ref_wit_001"; spk="WIT"; text="Honestly, I come here for the quiet corner, not the music. Ginger ale for me, thanks." }
$lines += [pscustomobject]@{ id="ref_wit_002"; spk="WIT"; text="I'm not much of a dancer. I'd rather sit somewhere I can hear myself think." }

$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(48000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$n = 0
foreach ($l in $lines) {
    $synth.SelectVoice($voice[$l.spk])
    $synth.Rate = $rate[$l.spk]
    $synth.SetOutputToWaveFile((Join-Path $out "$($l.id).wav"), $fmt)
    $synth.Speak($l.text)
    $synth.SetOutputToNull()
    $n++
}
$synth.Dispose()
Write-Host "Rendered $n clips to $out"
