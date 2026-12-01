# Imports the Asset Store packages the game uses and wires them in.
# They are NOT in git (Unity Asset Store licence), so each teammate does this once:
#   1. On the Asset Store, "Add to My Assets" (free):
#        FREE Zombie Male AAB, Free Female Zombie, Zombie Monster Animations FREE
#   2. Unity > Window > Package Manager > My Assets > Download (all three), close Unity.
#   3. .\tools\import-store-assets.ps1
# Without them the game still runs, with simpler fallback figures.
$ErrorActionPreference = 'Stop'
$cache = Join-Path $env:APPDATA 'Unity\Asset Store-5.x'
$wanted = 'FREE Zombie Male AAB', 'Free Female Zombie', 'Zombie Monster Animations FREE'
$tool = Join-Path $PSScriptRoot 'unity.ps1'

foreach ($name in $wanted) {
    $pkg = Get-ChildItem $cache -Recurse -Filter "$name.unitypackage" -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $pkg) { Write-Warning "Falta '$name': agrégalo en la Asset Store y descárgalo desde Package Manager."; continue }
    Write-Host "Importando $name..."
    & $tool import -Method $pkg.FullName | Out-Null
}
& $tool method -Method CatacombsDescent.EditorTools.CharacterLibraryBuilder.Build
