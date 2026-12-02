# Mapa del proyecto (leer antes de explorar código)

Todo en `Assets/_Game/`. Namespace `CatacombsDescent`. Sin assets externos salvo texturas/modelos en `Textures/` y `Resources/`.

## Flujo en runtime
1. Escena `Scenes/Catacombs.unity` (generada por `Editor/CatacombsSceneGenerator.cs`: materiales, Player, cámara+linterna, GameManager, niebla).
2. `DescentDirector.Start` (orden 0) llama `CatacombsBuilder.Build()` → 6 `LevelRef` (laberinto, malla, `PropScatterer`).
3. `LevelDirector` (orden 50, se autoinstala en escena): hornea NavMesh → `MissionDirector.Setup` por nivel (rejas, trampilla, misión) → notas/Colgados → aplica dificultad → `ZombieDirector.Populate`.
4. `GameManager` controla estados; `GameUI` dibuja menús (IMGUI).

## Dónde va cada cosa
| Quiero... | Archivo |
|---|---|
| Geometría de niveles, agua, pozos, derrumbes, `Protected`, `WouldCutOffExit` | `Scripts/CatacombsBuilder.cs` |
| Planos por zona (`ZoneKind`, `Cell`) | `Scripts/Generation/LevelGenerator.cs`, `GridMap.cs` |
| Decoración (candelabros con llama, rocas, cajas, barriles de aceite, columnas) | `Scripts/PropScatterer.cs` (prefabs CC0 en `Resources/Props`, armados por `Editor/PropLibraryBuilder.cs`); `CandleFlicker` en `Systems/` |
| Minimapa circular (gira con el jugador, solo lo explorado, tecla M) | `Systems/Minimap.cs` |
| ATAJOS (empezar en cualquier nivel, SALTAR NIVEL en pausa; ranura oculta `SaveSystem.DemoSlot`) | `Systems/GameUI.cs` (`DrawShortcuts`, `SkipLevel`), `DescentHatch.GoDown` |
| Materiales / texturas / niebla / luz de linterna | `Editor/CatacombsSceneGenerator.cs` (regenerar escena: `tools\unity.ps1 scene`) |
| Pared de osario (cráneos y huesos, parallax) / agua estancada | `Textures/CatacombWall001`, `Textures/SlimyWater` (materiales en `Editor/CatacombsSceneGenerator.cs`); `Systems/WaterSurface.cs` |
| Semilla del mapa (aleatoria por partida, guardada en la partida) | `GameSettings.RandomMap/NewRunSeed`, `CatacombsBuilder.NextRunSeed`, `SaveData.seed` |
| Derrumbe del nivel 3 (velocidad, aceleración, piedras) | `Missions/CollapseChase.cs` |
| Texturas CC0 descargadas | `tools/assets.json` + `tools/fetch-assets.ps1` (genera `CREDITS.md`) |
| Objetos de gameplay por nivel (trampillas, puzzle, notas, Colgados, reliquias, jefe) | `Scripts/Interaction/LevelDirector.cs` (`Populate`, `PlaceHanged`) |
| Textos narrativos (notas, reliquias) | `LevelDirector.cs` → `NoteLibrary` |
| Interactuables (E) | heredar `Interaction/Interactable.cs`; prompt en `PlayerInteractor` |
| Mensajes en pantalla / fundido / corrutinas persistentes | `Interaction/HudMessage.cs` |
| Inventario/notas (Tab) | `Interaction/Journal.cs` |
| Bajar de nivel + checkpoint | `Interaction/DescentHatch.cs` |
| Puzzle Flamel (atanor, ingredientes de la Gran Obra) | `Interaction/Athanor.cs`, `Interaction/AthanorVessel.cs`; ingredientes = `MissionItem.Look.Ingredient` |
| Personajes de la Asset Store (zombis), pose de ahorcado, animador | `Scripts/Characters/CharacterLibrary.cs` (`CharacterLibrary.Spawn`), `HangedPose.cs`, `ZombieAnimDriver.cs`; se arma con `Editor/CharacterLibraryBuilder.cs`. Paquetes fuera de git: `tools/import-store-assets.ps1` |
| Zombis (Errante, Ahogado, El Ardiente), NavMesh, ruido, cámara de muerte | `AI/Zombie.cs`, `AI/ZombieDirector.cs` (cuántos y dónde), `AI/NavMeshBaker.cs`, `AI/Noise.cs` (`Noise.Emit`), `AI/DeathSequence.cs` |
| Colgados / Reflejo (jefe) | `Systems/HangedOne.cs`, `Systems/ReflectionBoss.cs` |
| Laberinto, zonas, rejas, nichos | `Generation/MazeCarver.cs`, `Generation/LevelGenerator.cs` (opciones por zona); `Interaction/IronGate.cs` |
| Misiones por nivel, diario, HUD de objetivo | `Missions/MissionDirector.cs` (qué pide cada nivel), `Missions/Missions.cs`, `Interaction/Journal.cs`, `Missions/ObjectiveHud.cs` |
| Cordura (lógica / efectos URP) | `Systems/SanitySystem.cs` / `Systems/SanityEffects.cs` + `Resources/SanityVolumeProfile.asset` |
| Linterna, aceite (barril con E, usos limitados), `Snuff` | `Scripts/OilLamp.cs`, `OilBarrel.cs`, `LampHud.cs` |
| Movimiento, `frozen`, `pitchLimit`, `canSprint` | `Scripts/CreativePlayer.cs`; postura `Systems/CrouchHide.cs`; `Systems/Stamina.cs` |
| Head-bob / `CameraFeel.Shake` | `Systems/CameraFeel.cs` |
| Audio (`GameAudio.Sting/Scream/Rumble/At`, pasos, respiración, ambiente, lamentos, música) | `Systems/GameAudio.cs`; grabaciones en `Resources/Audio/<grupo>` vía `Systems/SoundBank.cs` (`tools/fetch-sounds.ps1`, créditos en `CREDITS.md`) |
| Sustos y tensión (latido) | `Scares/ScareDirector.cs` (`Play(ScareKind)`), `Scares/TensionFx.cs` |
| Guardado / opciones / dificultad | `Systems/SaveSystem.cs`, `Systems/GameSettings.cs` |
| Zonas seguras a mitad de nivel (cantidad por dificultad, guardar/restaurar) | `Systems/CheckpointSystem.cs`, `CheckpointMarker.cs`, `CheckpointRecord.cs`; `LevelMissions.Restore` |
| Voz de Scarlett (respiración, grito de muerte) | `Resources/Audio/breath`, `Resources/Audio/deathcry`; `DeathSequence.Run` |
| Menús, splash, opciones | `Systems/GameUI.cs` |

## Herramientas (`tools/unity.ps1`)
- `check` compila con Roslyn en segundos (sin Unity). Usar siempre primero.
- `smoke` prueba de juego headless (`Editor/MvpSmokeTest.cs`): añadir ahí cada mecánica nueva.
- `shots` capturas del juego en `Logs/shots/*.png` (`Editor/ScreenshotTour.cs`) para revisar lo visual con read_file.
- `import -Method <.unitypackage>` importa un paquete; `import-store-assets.ps1` importa los de la tienda y arma la biblioteca.
- `scene` regenera la escena; `method -Method X.Y.Z` ejecuta cualquier método del editor.
- Build Windows: `method -Method CatacombsDescent.EditorTools.GameBuilder.BuildWindows`.
- Manual web (docs/manual: index.html código, contexto.html contexto): `python tools\make-manual.py`. Fragmentos en `tools/make-manual.py` (MODULES), explicaciones en `tools/manual_how.py` (HOW, por título), contexto en `tools/manual_context.py`.
