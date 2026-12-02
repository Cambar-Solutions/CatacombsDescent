# Validates the level generator outside Unity (seconds): gates really block,
# every cell is reachable, and prints an ASCII map of each zone.
#   .\tools\gencheck.ps1 [-Seeds 300] [-Quiet]
param([int]$Seeds = 300, [switch]$Quiet)
$dotnet = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor\*\Editor\Data\DotNetSdk\dotnet.exe' | Select-Object -Last 1 -ExpandProperty FullName
$proj = Join-Path $PSScriptRoot 'GenCheck\GenCheck.csproj'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
$out = & $dotnet run --project $proj -c Release -- $Seeds 2>&1 | Where-Object { $_ -notmatch 'workload|dotnet workload|^\s*$' }
if ($Quiet) { $out | Where-Object { $_ -match '^\S+\s+ok |FAIL|^OK$|^FALLO|error' } } else { $out }
exit $LASTEXITCODE
