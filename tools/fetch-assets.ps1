# Downloads the CC0 texture sets listed in tools/assets.json (idempotent). Credits: CREDITS.md.
# Files are renamed to <name>_Color.jpg, _NormalGL, _AmbientOcclusion, _Roughness
# so CatacombsSceneGenerator.BuildMaterial loads them without changes.
#   .\tools\fetch-assets.ps1
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content (Join-Path $PSScriptRoot 'assets.json') -Raw | ConvertFrom-Json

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
}

Write-Host 'OK'
