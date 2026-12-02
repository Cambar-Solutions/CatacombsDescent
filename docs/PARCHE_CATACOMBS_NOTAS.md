> **Integrado al código fuente.** Este parche se hizo sobre el DLL compilado; ahora vive en el repositorio como `Scripts/Systems/CheckpointSystem.cs`, `CheckpointMarker.cs`, `CheckpointRecord.cs`, los WAV de `Resources/Audio/breath` y `Resources/Audio/deathcry` y los ganchos en LevelDirector, CatacombsBuilder, GameUI, SaveSystem y DeathSequence. El autotest (`CD_AUTOTEST`) se reemplazó por comprobaciones en `Editor/MvpSmokeTest.cs`. Las rutas de la sección 4 son de la máquina donde se hizo el parche.

# Parche `CatacombsDescent` — notas de cambios

> Parche de runtime para el juego compilado **Catacombs Descent** (Unity / Mono, backend Mono).
> Objetivo: respiración/gemidos femeninos del personaje y checkpoints automáticos por nivel con cantidad que varía según dificultad.

---

## 1. Resumen de los cambios

1. **Audio (voz femenina)**
   - Se generaron 19 clips de respiración femenina (`Breath_Scared_00..18`) a partir de los clips originales con pitch shift (+6/+7 semitonos) y se empaquetaron en el recurso embebido `CatacombsDescent.FemaleVoice.bin` (20 clips en total, incluido el death cry).
   - `SoundBank.Get("breath")` ahora devuelve los clips de respiración femenina (`FemaleVoice.GetBreaths()`).
   - `DeathSequence.Run` ahora invoca `FemaleVoice.DeathCry(float volume)` en lugar de `GameAudio.Scream()`.

2. **Checkpoints automáticos**
   - Nuevo sistema `CheckpointSystem` (con `CheckpointMarker` y `CheckpointRecord`).
   - Se crean marcadores en celdas caminables (`Floor`/`Chamber`, con fallback `Crawl`/`Water`) con al menos 3 vecinos caminables, no protegidas, fuera de entrada/salida.
   - Cada marcador queda protegido (pocket 3×3) antes de poblar zombies (`ZombieDirector.Populate`).
   - Al pasar cerca del marcador (`SaveAt`) se escribe sidecar JSON: `save_{slot+1}.checkpoint.json` (posición exacta, nivel, semilla, dificultad, marcador, objetivos e ítems de diario).
   - Al cargar (`ApplySave` → `Restore`) se restaura posición exacta, objetivos, rejas/trampillas y devuelve a la última zona segura.

3. **Cantidad de checkpoints por dificultad**
   - `Explorador` → **3** por nivel (TheBottom: 1).
   - `Normal` → **2** por nivel (TheBottom: 1).
   - `Descenso` → **1** por nivel (TheBottom: 1).

---

## 2. Inyecciones IL realizadas en `Assembly-CSharp.dll`

| Método | Inyección |
|---|---|
| `LevelDirector.Start` | Tras `GameSettings.Apply()`, antes de `ZombieDirector.Populate`: `CheckpointSystem.Populate(builder)`. |
| `LevelDirector.ApplySave` | Antes del `ret` final: `CheckpointSystem.Restore(save, player)`. |
| `CatacombsBuilder.Build` | Antes de la primera instrucción: `CheckpointSystem.ApplyPendingSeed(builder)` (aplica semilla del checkpoint). |
| `SoundBank.Get` | En ruta `"breath"`: devuelve `FemaleVoice.GetBreaths()`. |
| `DeathSequence/<Run>d__N::MoveNext` | Reemplaza toda llamada a `GameAudio.Scream` por `FemaleVoice.DeathCry(float)`. |
| `GameUI.StartNewGame` | Antes de la primera instrucción: `CheckpointSystem.Clear(slot)`. |

> Nota: `DeathSequence.Run` es iterador; la llamada real está en el `MoveNext` del state machine generado.

---

## 3. Validaciones realizadas

- **Verificador IL propio** (Mono.Cecil): stack, branches, handlers y resolución de operandos → sin errores en el ensamblado final.
- **Test en runtime** (`CD_AUTOTEST=1`): driver auto-inyectado que:
  1. Registra dificultad, semilla y cantidades de checkpoints.
  2. Carga clips de voz y death cry.
  3. Guarda en un marker (slot demo 3).
  4. Recarga escena → rebuild → `ApplyPendingSeed` → `ApplySave` → `Restore`.
  5. Verifica posición exacta (distancia = 0), nivel, semilla y objetivos.
- Resultados: todos los `RESULT ... True`, con salida limpia (`Application.Quit`, código 0).

---

## 4. Archivos / herramientas de trabajo

- Ensamblado final: `C:\Users\santi\AppData\Local\Temp\opencode\patch_stage\Assembly-CSharp.final.dll`
- Ensamblado instalado: `C:\Users\santi\Downloads\UTEZ\10mo\Ulises\CatacombsDescent-Windows\CatacombsDescent_Data\Managed\Assembly-CSharp.dll`
- Fuente del parche: `C:\Users\santi\AppData\Local\Temp\opencode\CatacombsPatch`
- Inyector: `C:\Users\santi/AppData/Local/Temp/opencode/PatchTool`
- Banco de audio: `C:/Users/santi/AppData/Local/Temp/opencode/female_voice/female_voice.bin`
- Verificador IL: `C:/Users/santi/AppData/Local/Temp/opencode/VerifyTool`

---

## 5. Uso / desactivación del autotest

- El autotest queda **inactivo** salvo que se lance el juego con:

```text
CD_AUTOTEST=1
```

- Para probar otra dificultad:

```text
CD_AUTOTEST=1 + CD_AUTOTEST_DIFF=<0 Explorador | 1 Normal | 2 Descenso>
```

- Para desactivar el autotest: eliminar la variable de entorno `CD_AUTOTEST`.

---

## 6. Rollback

- Copia de seguridad del original: `C:\Users\santi\AppData\Local\Temp\opencode\patch_stage\Assembly-CSharp.dll`
- Copia de seguridad del runtime: `C:\Users\santi/AppData/Local/Temp/opencode/game_backup_20261202/Managed/Assembly-CSharp.dll`
- Para revertir: copiar el backup sobre `CatacombsDescent_Data\Managed\Assembly-CSharp.dll`.
