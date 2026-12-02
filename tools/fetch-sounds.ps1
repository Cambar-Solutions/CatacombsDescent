# Downloads the free sound libraries and copies the clips the game uses into
# Assets/_Game/Resources/Audio/<group>/ (loaded at runtime by SoundBank).
#   .\tools\fetch-sounds.ps1
# Sources (credited in CREDITS.md):
#   Horror Sound Effects Library - Little Robot Sound Factory, CC-BY 3.0
#   Fantozzi's Footsteps - Fantozzi, CC0
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$tmp = Join-Path $env:TEMP 'catacombs-sounds'
New-Item -ItemType Directory -Force $tmp | Out-Null

function Fetch($url, $file) {
    $out = Join-Path $tmp $file
    if (-not (Test-Path $out)) { Invoke-WebRequest $url -OutFile $out -UseBasicParsing -TimeoutSec 300 }
    return $out
}

$lib = Fetch 'https://opengameart.org/sites/default/files/Horror%20Sound%20Library.zip' 'horror.zip'
$steps = Fetch 'https://opengameart.org/sites/default/files/Fantozzi-footsteps.7z' 'steps.7z'
Expand-Archive $lib -DestinationPath (Join-Path $tmp 'horror') -Force
New-Item -ItemType Directory -Force (Join-Path $tmp 'steps') | Out-Null
tar -xf $steps -C (Join-Path $tmp 'steps')

$mp3 = Join-Path $tmp 'horror\Horror Sound Library\Mp3'
$ogg = Join-Path $tmp 'steps\Fantozzi-footsteps\ogg'
# group -> source files (compressed versions keep the repo small)
$map = [ordered]@{
    'steps_stone'   = @(Get-ChildItem $ogg -Filter 'Fantozzi-Stone*.ogg')
    'steps_dust'    = @(Get-ChildItem $ogg -Filter 'Fantozzi-Sand*.ogg')
    'zombie'        = @(Get-ChildItem $mp3 -Filter 'Zombie_*.mp3')
    'monster'       = @(Get-ChildItem $mp3 -Filter 'Monster_*.mp3')
    # 'breath' and 'deathcry' are not downloaded: they are the team's female-voice
    # versions (Scarlett), pitch-shifted from 'Breath Scared', committed as WAV.
    'drip'          = @(Get-ChildItem (Join-Path $mp3 'Bloop Drip') -Filter '*.mp3')
    'bonecrack'     = @(Get-ChildItem $mp3 -Filter 'Bonecrack_*.mp3')
    'gate'          = @(Get-ChildItem $mp3 -Filter 'Gate_Open_*.mp3')
    'laugh'         = @(Get-ChildItem $mp3 -Filter 'Laugh_Evil_*.mp3')
    'ambience_cave' = @(Get-ChildItem $mp3 -Filter 'Blood_Dripping_Loop_*.mp3') + @(Get-ChildItem $mp3 -Filter 'Ambience_MonstersBelly_*.mp3')
    'ambience_hell' = @(Get-ChildItem $mp3 -Filter 'Ambience_Hell_*.mp3')
}
$root = Join-Path $project 'Assets\_Game\Resources\Audio'
foreach ($group in $map.Keys) {
    $dir = Join-Path $root $group
    New-Item -ItemType Directory -Force $dir | Out-Null
    foreach ($f in $map[$group]) { Copy-Item $f.FullName (Join-Path $dir $f.Name) -Force }
    Write-Host ("{0,-14} {1} clips" -f $group, $map[$group].Count)
}
Write-Host 'OK'
