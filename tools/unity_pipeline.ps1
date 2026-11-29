<#
Runs the Unity PoC pipeline in batch mode (needs an activated Unity licence in Unity Hub).

    powershell -ExecutionPolicy Bypass -File tools/unity_pipeline.ps1                  # all steps
    powershell -ExecutionPolicy Bypass -File tools/unity_pipeline.ps1 -Steps bake,win  # some steps

Steps: import (Steam Audio package), setup (project settings + audio import), scene, bake, light, win, mac, zip
(light = materials, lamps and lightmap bake; it runs with graphics because the lightmapper needs the GPU;
 patch = in-place fixes to the existing scene without re-baking, see game/Assets/Editor/PocPatch.cs)
Logs go to game/Logs/pipeline_<step>.log
#>
param(
    [string[]]$Steps = @("import", "setup", "scene", "bake", "light", "win", "mac", "zip"),
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe",
    # Steam Audio 4.6.1: the newest release whose macOS phonon loads on Catalina (4.7.0+ needs newer libc++;
    # see tools/check_macos_symbols.py). From https://github.com/ValveSoftware/steam-audio/releases/tag/v4.6.1
    [string]$SteamAudioPackage = "$env:LOCALAPPDATA\Temp\steamaudio_dl\old_4.6.1\x\steamaudio_unity\unity\SteamAudio.unitypackage"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$game = Join-Path $root "game"
$logs = Join-Path $game "Logs"
New-Item -ItemType Directory -Force $logs | Out-Null

function Invoke-Unity([string]$name, [string[]]$extra, [switch]$graphics) {
    $log = Join-Path $logs "pipeline_$name.log"
    $uargs = @("-batchmode") + $(if ($graphics) { @() } else { @("-nographics") }) + @("-projectPath", "`"$game`"", "-logFile", "`"$log`"") + $extra
    Write-Host "== $name"
    # not -Wait: that also waits for the Unity licensing client, which stays running
    $p = Start-Process $Unity -ArgumentList $uargs -PassThru -NoNewWindow
    $null = $p.Handle   # makes ExitCode available after exit
    $p.WaitForExit()
    $errs = Select-String -Path $log -Pattern "error CS|Exception|\[Poc|\[Reach\]" | ForEach-Object { $_.Line } | Select-Object -Last 25
    $errs | ForEach-Object { Write-Host "   $_" }
    if ($p.ExitCode -ne 0) { throw "Unity step '$name' failed (exit $($p.ExitCode)); see $log" }
}

foreach ($s in $Steps) {
    switch ($s) {
        "import" { Invoke-Unity "import" @("-importPackage", "`"$SteamAudioPackage`"", "-quit") }
        "setup"  { Invoke-Unity "setup"  @("-executeMethod", "NoisyRoom.EditorTools.PocProjectSetup.Run", "-quit") }
        "scene"  { Invoke-Unity "scene"  @("-executeMethod", "NoisyRoom.EditorTools.PocSceneBuilder.Build", "-quit") }
        "bake"   { Invoke-Unity "bake"   @("-executeMethod", "NoisyRoom.EditorTools.PocBake.BakeAll", "-quit") }
        "patch"  { Invoke-Unity "patch"  @("-executeMethod", "NoisyRoom.EditorTools.PocPatch.Run", "-quit") }   # in-place scene fixes (PocPatch.cs), not in the default list
        "light"  { Invoke-Unity "light"  @("-executeMethod", "NoisyRoom.EditorTools.PocLighting.Run", "-quit") -graphics }
        "win"    { Invoke-Unity "win"    @("-buildTarget", "Win64", "-executeMethod", "NoisyRoom.EditorTools.PocBuild.Windows", "-quit") }
        "mac"    { Invoke-Unity "mac"    @("-buildTarget", "OSXUniversal", "-executeMethod", "NoisyRoom.EditorTools.PocBuild.MacOS", "-quit") }
        "zip"    {
            # zip_builds.py sets Unix execute bits in the macOS zip
            python (Join-Path $root "tools\zip_builds.py")
        }
    }
}
