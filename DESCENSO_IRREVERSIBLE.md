# Descenso irreversible + túneles vivos — CatacombsDescent (Unity)

Resumen de la funcionalidad añadida al proyecto Unity `CatacombsDescent`.

## Qué se pidió

Que el juego cumpla el pilar del GDD *"la única salida es hacia el fondo"* en dos frentes:

- **(A) Sellado irreversible**: no poder regresar por donde ya se pasó.
- **(B) Túneles que cambian**: que los tramos ya recorridos se regeneren, para que
  aunque se burle un sello, nunca lleven al mismo sitio.

## Qué se implementó

### 1. Sellado dentro del túnel (lo que faltaba)
El jugador avanza y el camino **colapsa detrás de él**: cae un bloque de piedra con
collider que tapa el túnel. Se rastrea celda a celda del grid; las celdas que quedan a
más de `trailLength` pasos por detrás se derrumban.

- Control: parámetro **`trailLength`** en el componente `DescentDirector` del `Player`.
  - Actualmente **8 celdas** (~16 m de margen antes de que cierre).
  - Menor = te encierra más rápido; mayor = más espacio libre detrás.

### 2. Sellado entre niveles (pozos)
Al descender por un pozo a un nivel más profundo por primera vez, el pozo se **tapa por
arriba** con un tapón sólido — no se puede volver a subir.

### 3. Túneles vivos (regeneración)
Al bajar de nivel, un nivel dejado atrás (`nivel actual − regenerateGap`) se **regenera
con un nuevo sub-seed**: nuevo plano, malla y colisiones. Nunca toca el nivel 0 (spawn)
ni el fondo.

## Archivos tocados

| Archivo | Cambio |
|---|---|
| `Assets/_Game/Scripts/CatacombsBuilder.cs` | Registro de niveles (`LevelRef` + lista `Levels`). Métodos runtime: `CollapseCell` (derrumbe de una celda con collider), `SealShaftInto` (tapón del pozo), `RegenerateLevel` (regenerar con sub-seed), `WorldToCell` / `NearestWalkable` (mapeo posición→celda). `BuildShaft` ahora devuelve el GameObject del pozo. |
| `Assets/_Game/Scripts/Systems/DescentDirector.cs` | **Nuevo.** Se pega al Player. Rastrea el nivel por Y y la celda por posición; colapsa el rastro detrás (A), sella pozos y regenera niveles al descender (B). |
| `Assets/_Game/Editor/CatacombsSceneGenerator.cs` | Añade y cablea el `DescentDirector` al Player al generar la escena. |
| `Assets/_Game/Editor/CollapseProbe.cs` | **Nuevo (diagnóstico).** Verificador headless del sellado por CLI. |

## Parámetros del `DescentDirector` (en el Player)

| Campo | Valor | Qué hace |
|---|---|---|
| `collapseBehind` | on | Colapsar el túnel detrás del jugador |
| `trailLength` | 8 | Celdas abiertas detrás antes de derrumbar |
| `sealBehind` | on | Tapar el pozo al bajar de nivel |
| `mutateBehind` | on | Regenerar un nivel dejado atrás |
| `regenerateGap` | 1 | Cuántos niveles arriba se regenera |
| `checkInterval` | 0.2 s | Cada cuánto muestrea la posición |

## Causa raíz del bug "seguía sin funcionar"

La lista `Levels` del `CatacombsBuilder` **no se serializa** en la escena (solo se guarda
la geometría que produjo el editor). En Play arrancaba vacía (`levels=0`) y el
`DescentDirector` salía sin hacer nada.

**Solución:** el `DescentDirector.Start()` fuerza `builder.Build()` si `Levels` está vacía
(mismo seed ⇒ misma geometría que la guardada, el spawn del Player sigue siendo válido).

## Cómo regenerar / validar por CLI (unity-cli)

Los flags de Unity van **después de `--`** (la CLI ya gestiona `-batchmode`/`-quit`/`-logFile`):

```powershell
# Regenerar la escena (compila + arma la escena)
unity run "<proyecto>" -- -executeMethod CatacombsDescent.EditorTools.CatacombsSceneGenerator.GenerateFromCLI

# Verificar el sellado headless (sin abrir el editor)
unity run "<proyecto>" -- -executeMethod CatacombsDescent.EditorTools.CollapseProbe.Run
```

Log del editor: `Logs/Editor.log` (buscar `[Catacombs] Scene generated OK`, `error CS`).

> Nota de flujo: si Unity está abierto mientras se regenera por CLI, hay que **recargar la
> escena desde disco** (o reabrir el editor) para que el editor no siga con la versión vieja
> en memoria.

## Estado

Verificado en Play: el jugador avanza y el túnel se sella detrás; probado también headless
(`CollapseProbe` → 58 derrumbes en un recorrido de 65 celdas). Compilación limpia
(editor `6000.6.0f1`).
