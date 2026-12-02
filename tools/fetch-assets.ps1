# Downloads the CC0 textures and models listed in tools/assets.json (idempotent). Credits: CREDITS.md.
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

# Models: the 1k FBX plus every texture it references (relative paths kept).
foreach ($model in $manifest.models) {
    $dir = Join-Path $project "Assets\_Game\Models\$($model.name)"
    New-Item -ItemType Directory -Force $dir | Out-Null
    $fbx = (Invoke-RestMethod "https://api.polyhaven.com/files/$($model.name)").fbx.'1k'.fbx
    $main = Join-Path $dir "$($model.name).fbx"
    if (-not (Test-Path $main)) { Invoke-WebRequest $fbx.url -OutFile $main -UseBasicParsing; Write-Host "descargado $($model.name).fbx" }
    foreach ($inc in $fbx.include.PSObject.Properties) {
        $out = Join-Path $dir $inc.Name
        if (Test-Path $out) { continue }
        New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
        Invoke-WebRequest $inc.Value.url -OutFile $out -UseBasicParsing
    }
}

Write-Host 'OK'
