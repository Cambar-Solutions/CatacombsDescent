# Uso:
#   .\tools\unity.ps1 compile                 -> compila y muestra solo errores CS
#   .\tools\unity.ps1 scene                   -> regenera la escena Catacombs
#   .\tools\unity.ps1 smoke                   -> corre MvpSmokeTest (playmode headless)
#   .\tools\unity.ps1 method Ns.Clase.Metodo  -> ejecuta cualquier metodo estatico del Editor
#   .\tools\unity.ps1 import -Method <ruta.unitypackage> -> importa un paquete de la Asset Store
#   .\tools\unity.ps1 check                   -> compila los scripts con Roslyn SIN abrir Unity
#                                                (no necesita licencia; segundos en vez de minutos)
param(
    [Parameter(Mandatory=$true)][ValidateSet('compile','scene','smoke','method','check','shots','import')][string]$Task,
    [string]$Method
)

$project = Split-Path -Parent $PSScriptRoot
$unity = $env:UNITY_EXE
if (-not $unity) {
    $unity = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe' |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $unity) { Write-Error 'No se encontro Unity.exe (defina UNITY_EXE)'; exit 2 }

if ($Task -eq 'check') {
    $data = Join-Path (Split-Path -Parent $unity) 'Data'
    $dotnet = Join-Path $data 'DotNetSdk\dotnet.exe'
    $csc = Get-ChildItem (Join-Path $data 'DotNetSdk\sdk') -Recurse -Filter csc.dll | Select-Object -First 1 -ExpandProperty FullName
    $refs = @(Join-Path $data 'NetStandard\ref\2.1.0\netstandard.dll')
    $refs += Get-ChildItem (Join-Path $data 'Managed\UnityEngine') -Filter *.dll | ForEach-Object FullName
    $sa = Join-Path $project 'Library\ScriptAssemblies'
    if (Test-Path $sa) {
        $refs += Get-ChildItem $sa -Filter 'Unity.*.dll' | Where-Object { $_.Name -notmatch 'Tests' } | ForEach-Object FullName
    }
    $src = Get-ChildItem (Join-Path $project 'Assets\_Game') -Recurse -Filter *.cs | ForEach-Object FullName
    $rsp = Join-Path $env:TEMP 'catacombs-check.rsp'
    $lines = @('-nologo', '-target:library', '-nostdlib+', '-langversion:9.0', '-nowarn:CS0618,CS0414,CS0649',
               '-define:UNITY_EDITOR;UNITY_STANDALONE_WIN', "-out:$env:TEMP\catacombs-check.dll")
    $lines += $refs | ForEach-Object { "-r:`"$_`"" }
    $lines += $src | ForEach-Object { "`"$_`"" }
    Set-Content -Path $rsp -Value $lines -Encoding UTF8
    $out = & $dotnet $csc "@$rsp" 2>&1
    $errs = $out | Where-Object { $_ -match 'error' } | ForEach-Object { ($_ -replace [regex]::Escape($project + '\'), '') } | Select-Object -Unique -First 40
    if ($errs) { $errs; Write-Host "FALLO: $(@($errs).Count) error(es)"; exit 1 }
    Write-Host 'OK: compila sin errores'
    exit 0
}

if (Get-Process Unity -ErrorAction SilentlyContinue) {
    Write-Error 'Hay un Unity abierto. Cierrelo (el proyecto esta bloqueado).'; exit 3
}

$log = Join-Path $env:TEMP 'catacombs-unity.log'
$args = @('-batchmode', '-nographics', '-projectPath', $project, '-logFile', $log)
switch ($Task) {
    'compile' { $args += @('-quit') }
    'scene'   { $args += @('-quit', '-executeMethod', 'CatacombsDescent.EditorTools.CatacombsSceneGenerator.GenerateFromCLI') }
    'smoke'   { $args = $args | Where-Object { $_ -ne '-nographics' }; $args += @('-executeMethod', 'CatacombsDescent.EditorTools.MvpSmokeTest.Run') }
    'shots'   { $args = $args | Where-Object { $_ -ne '-nographics' }; $args += @('-executeMethod', 'CatacombsDescent.EditorTools.ScreenshotTour.Run') }
    'method'  { if (-not $Method) { Write-Error 'Falta -Method'; exit 2 }; $args += @('-quit', '-executeMethod', $Method) }
    'import'  { if (-not (Test-Path $Method)) { Write-Error "No existe el paquete: $Method"; exit 2 }; $args += @('-quit', '-importPackage', "`"$Method`"") }
}

$p = Start-Process -FilePath $unity -ArgumentList $args -Wait -PassThru -NoNewWindow
Write-Host "Unity exit code: $($p.ExitCode)"

# Solo lo relevante, para gastar pocos tokens.
$pat = 'error CS\d+|\bException\b|\[Smoke|\[MVP|\[Shots|\[CharacterLibrary|FAIL|PASS|Compilation failed|\[GameManager\]'
$hits = Select-String -Path $log -Pattern $pat -CaseSensitive | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique -First 40
if ($hits) { $hits } else { Write-Host '(sin errores ni resultados relevantes en el log)' }
Write-Host "Log completo: $log"
exit $p.ExitCode
