# CatacombsDescent: reglas del proyecto

- Juego: survival horror Unity basado en `C:\Users\jonyo\Downloads\GDD_Asi_en_la_Tierra_como_en_el_Infierno.pdf`. Hablar con el usuario en español.
- Unity del proyecto: 6000.6.0f1. Instalada: 6000.6.8f1 (`C:\Program Files\Unity\Hub\Editor\6000.6.8f1`).
- NO usar el MCP de Unity. Verificar con `.\tools\unity.ps1 check` (Roslyn, segundos, sin licencia).
  `compile | scene | smoke` usan Unity batchmode y requieren licencia activa: **Unity Hub debe estar abierto** (si sale "exit code 198 / No valid Unity Editor license", abrir Hub: `Start-Process "shell:AppsFolder\UnityTechnologies.UnityHub_2vrhnee42bhxm!UnityHub"`, esperar ~30 s y reintentar).
- Generación: `.\tools\gencheck.ps1` valida los laberintos (rejas que bloquean, celdas alcanzables) en segundos sin Unity. No usar APIs nativas de Unity (p. ej. `Mathf.PerlinNoise`) en `Scripts/Generation/`.
- Código en `Assets/_Game/Scripts/` (namespace `CatacombsDescent`), editor en `Assets/_Game/Editor/`.
  UI con IMGUI (`OnGUI`), input legacy (`Input.GetKey`), sin assets externos: todo se crea por código.
- La escena se arma proceduralmente (`CatacombsBuilder.Build()` en runtime desde `DescentDirector.Start`).
  Objetos de gameplay nuevos los coloca `Interaction/LevelDirector.cs` (se autoinstala al cargar la escena).
- 6 niveles = zonas del GDD (`ZoneKind`). Se baja con `DescentHatch` (E) en la celda de salida.
- Antes de tocar celdas del mapa en runtime: respetar `LevelRef.Protected` y `WouldCutOffExit`.
- Cada MonoBehaviour/ScriptableObject en su propio archivo con el mismo nombre. Si no, el build se cierra al abrir ("level0 is corrupted").
- Editar archivos con str_replace/fs_write. NO usar `Get-Content | Set-Content` (PowerShell 5 rompe los acentos de UTF-8 sin BOM).
- Build Windows: `.\tools\unity.ps1 method -Method CatacombsDescent.EditorTools.GameBuilder.BuildWindows` (~10 min).
