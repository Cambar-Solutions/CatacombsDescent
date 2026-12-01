# Downloads the CC0 texture sets listed in tools/assets.json (idempotent).
# Files are renamed to <name>_Color.jpg, _NormalGL, _AmbientOcclusion, _Roughness
# so CatacombsSceneGenerator.BuildMaterial loads them without changes.
#   .\tools\fetch-assets.ps1
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content (Join-Path $PSScriptRoot 'assets.json') -Raw | ConvertFrom-Json
$credits = @('# Créditos de assets', '', 'Todas las texturas son CC0 (dominio público).', '')

foreach ($tex in $manifest.textures) {
    $dir = Join-Path $project "Assets\_Game\Textures\$($tex.name)"
    New-Item -ItemType Directory -Force $dir | Out-Null
    if ($tex.source -ne 'polyhaven') { Write-Warning "Fuente no soportada: $($tex.source)"; continue }

    $files = Invoke-RestMethod "https://api.polyhaven.com/files/$($tex.name)"
    $maps = @{ 'Diffuse' = '_Color'; 'nor_gl' = '_NormalGL'; 'AO' = '_AmbientOcclusion'; 'Rough' = '_Roughness' }
    foreach ($key in $maps.Keys) {
        $entry = $files.$key
        if ($null -eq $entry) { continue }
        $url = $entry.'1k'.jpg.url
        if (-not $url) { continue }
        $out = Join-Path $dir "$($tex.name)$($maps[$key]).jpg"
        if (Test-Path $out) { continue }
        Invoke-WebRequest $url -OutFile $out -UseBasicParsing
        Write-Host "descargado $($tex.name)$($maps[$key])"
    }
    $credits += "- ``$($tex.name)``: Poly Haven, https://polyhaven.com/a/$($tex.name) ($($tex.use))"
}

$credits += '- Texturas previas (`Bricks075A`, `PavingStones131`, `Rock030`): ambientCG, https://ambientcg.com (CC0)'
Set-Content (Join-Path $project 'CREDITS.md') $credits -Encoding UTF8
Write-Host 'OK'
