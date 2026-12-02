# Preparación para la defensa individual

Cada sección explica un sistema en palabras sencillas, dónde está en el código y qué preguntas pueden hacer. Lee también el mapa del código: `.kiro/steering/project-map.md`.

---

## 1. Cómo arranca el juego

1. La escena `Catacombs.unity` tiene el jugador, la cámara con la lámpara, el `GameManager` y el `CatacombsBuilder`.
2. `DescentDirector.Start()` llama a `CatacombsBuilder.Build()`, que **genera los 6 niveles** (laberinto, mallas y decoración) apilados hacia abajo en el eje Y.
3. `LevelDirector.Start()` hornea el **NavMesh**, crea las **misiones** de cada nivel (rejas, trampilla, objetos), coloca notas y Colgados, aplica la **dificultad** y coloca los **zombis**.

**Pregunta probable:** ¿por qué la escena casi no tiene objetos? Porque todo se genera por código al iniciar: cada partida nueva genera una semilla aleatoria (o la fija 1337 si se elige MAPA: FIJO) y se guarda con la partida. Así el nivel no se diseña a mano.

---

## 2. Generación procedural del laberinto (`Generation/MazeCarver.cs`)

- El mapa es una cuadrícula (`GridMap`) donde cada celda es roca, suelo, agua, gateo, sala, entrada o salida. Cada celda mide 2 m.
- **Backtracker recursivo:** se empieza en una celda, se elige un vecino no visitado al azar (con probabilidad de seguir recto), se "rompe" la pared entre los dos y se avanza; si no hay vecinos libres se regresa (pila). El resultado es un **laberinto perfecto**: hay un solo camino entre dos puntos.
- La **salida** se pone en la celda más lejana a la entrada (búsqueda en anchura, BFS), así el camino es largo.
- **Rejas y zonas:** en un laberinto perfecto, cada celda del camino principal es un **punto de corte**: si la bloqueas, separas el mapa en dos. Por eso una reja ahí no se puede rodear. Después se etiquetan las **zonas** con un relleno por inundación (flood fill) que no cruza las rejas.
- **Bucles, salas y nichos** se abren solo donde todas las celdas vecinas son de la misma zona, para que nunca conecten dos zonas por detrás de una reja.
- `tools/gencheck.ps1` lo comprueba con cientos de semillas sin abrir Unity: con todas las rejas cerradas no se llega a la salida, y cada reja abierta desbloquea exactamente una zona más.

**Preguntas probables**
- *¿Qué algoritmo usaron?* Backtracker recursivo (búsqueda en profundidad con pila) más BFS para distancias.
- *¿Cómo garantizan que se puede terminar?* El laberinto es conexo por construcción y el validador revisa que todas las celdas sean alcanzables.

---

## 3. Movimiento, colisiones y `deltaTime` (`CreativePlayer.cs`, `CrouchHide.cs`)

- El jugador usa un **CharacterController**: se mueve con `Move(velocidad * Time.deltaTime)` y aplica gravedad acumulando velocidad vertical cada frame (`_vSpeed += gravity * Time.deltaTime`).
- **`Time.deltaTime`** es el tiempo desde el frame anterior. Multiplicar por él hace que el movimiento sea igual a 30 o a 144 FPS.
- El ratón **no** se multiplica por `deltaTime` porque `Input.GetAxis("Mouse X")` ya devuelve cuánto se movió en ese frame.
- Agacharse y gatear cambian la altura del CharacterController y bajan la cámara. Bajo un techo bajo (raycast hacia arriba) el jugador gatea solo.
- Las paredes, el suelo y el techo tienen **MeshCollider**. Las rejas tienen un **BoxCollider**.

---

## 4. Máquina de estados de los zombis (`AI/Zombie.cs`)

Estados: **Patrulla → Investiga → Persigue → Busca → Patrulla** (GDD §21), más *Dormido* (ahogados) y *Aturdido* (El Ardiente con luz).

- **Vista:** cono de visión (ángulo respecto a su frente) con **línea de vista** (`Physics.Linecast`) para que las paredes bloqueen. El alcance depende de la lámpara (14 m encendida, 5 m apagada) y de la postura (1.5 m agachado). En un nicho eres invisible.
- **Oído:** `AI/Noise.cs` es un evento estático. Los pasos, las rejas, las válvulas y los teléfonos llaman a `Noise.Emit(posición, radio)`; los zombis cercanos pasan a *Investiga*.
- **Movimiento:** `NavMeshAgent` sobre un **NavMesh horneado en tiempo de ejecución** (`AI/NavMeshBaker.cs`), porque los niveles no existen en el editor. El agente mide 1.6 m, así que no cabe en los túneles de gateo ni en los nichos. Las rejas cerradas usan `NavMeshObstacle` con *carving* para cortar el camino.
- **Muerte:** al tocarte, `AI/DeathSequence.cs` bloquea el control, gira la cámara hacia el zombi con zoom, sacude, pone la pantalla roja y luego activa el game over.

**Preguntas probables**
- *¿Por qué no usaron NavMeshSurface?* Se usa `NavMeshBuilder` directamente para configurar la altura y el radio del agente sin depender de un componente en la escena.
- *¿Qué pasa si te escondes?* Si pierden la vista más de 2.5 s pasan a *Busca*: van al último lugar donde te vieron, giran la cabeza unos segundos y vuelven a patrullar.

---

## 5. Misiones y progreso (`Missions/`)

- `Missions.cs`: cada nivel tiene una lista ordenada de `Objective` (texto, cuántos necesita, cuántos lleva).
- `MissionDirector.cs` define qué pide cada nivel, coloca los objetos en **callejones sin salida de la zona correcta** y se suscribe al evento `Completed` para **abrir la reja** correspondiente. La trampilla se abre cuando solo queda "baja por la trampilla".
- Los objetos (`MissionItem`, `Valve`, `Telephone`, `AthanorVessel`) heredan de `Interactable`; `PlayerInteractor` lanza un raycast desde la cámara y, al pulsar E, llama a `Interact()`.
- **Puzzle del atanor (nivel 2, `Interaction/Athanor.cs`):** 4 ingredientes escondidos en callejones sin salida llenan 4 vasijas junto al horno. Hay que echarlos en el orden de la Gran Obra de Flamel: negro (Nigredo), blanco (Albedo), amarillo (Citrinitas) y rojo (Rubedo). La inscripción del horno y la nota de Flamel dan el orden. Si aciertas, la llama toma ese color. Si fallas, el horno revienta: apaga la lámpara, baja la cordura, emite un ruido de 30 m (`Noise.Emit`) que atrae a los zombis y la secuencia vuelve a empezar. Las vasijas están en orden aleatorio para que su posición no sea pista.
- El diario (`Journal.cs`, Tab) y el HUD de objetivo (`ObjectiveHud.cs`) leen esas listas.

---

## 6. Sistemas de recursos con límites

- **Aceite** (`OilLamp.cs`): baja con el tiempo; `Mathf.Clamp01` lo mantiene entre 0 y 1; a 0 se apaga.
- **Cordura** (`SanitySystem.cs`): baja en la oscuridad y con los sustos, sube con luz; a 0 es game over. Los efectos de pantalla (`SanityEffects.cs`) usan un **Volume de URP**: viñeta, aberración cromática, grano, distorsión y desaturación.
- **Aliento** (`Stamina.cs`): correr lo gasta; agotado no puedes correr hasta recuperar 35 %.

---

## 7. Sustos y tensión (`Scares/`)

- `ScareDirector.cs` espera un tiempo aleatorio (más corto en niveles profundos), no repite el último susto y no interrumpe una persecución. Cada susto revisa que el lugar sirva (por ejemplo, la cara necesita 5 m libres delante).
- `TensionFx.cs` mide la distancia al zombi más cercano: sube el volumen y la velocidad del latido y cierra la vista.
- Las corrutinas (`IEnumerator` + `yield return`) reparten un susto en varios frames.

---

## 8. Guardado (`Systems/SaveSystem.cs`)

- JSON con `JsonUtility` en `Application.persistentDataPath`, 3 ranuras.
- Se guarda al llegar a cada nivel (nivel, aceite, cordura, notas, dificultad). Se escribe primero a un `.tmp` y luego se renombra para no dejar un archivo a medias.

---

## 9. UI y flujo (`Systems/GameManager.cs`, `Systems/GameUI.cs`)

- `GameManager` es un **singleton** con una máquina de estados: MainMenu, Playing, Paused, GameOver, Victory. Al cambiar de estado ajusta `Time.timeScale` (0 en pausa) y el cursor, y lanza el evento `OnStateChanged`.
- Los menús usan **IMGUI** (`OnGUI`): pantalla de inicio, menú, ranuras, opciones, pausa (reanudar, reiniciar nivel), game over y victoria.

---

## 10. Arte, iluminación y audio

- **URP** con oscuridad total (luz ambiente negra), linterna como luz *spot* con sombras, velas con luz puntual que parpadea, niebla exponencial.
- Texturas PBR de Poly Haven y ambientCG; la pared de osario es la textura CC0 **Catacomb Wall 001** (cráneos y huesos con relieve parallax), y el agua usa **Slimy Water** con dos capas de ondas que se mueven (`WaterSurface.cs`); antes el osario se pintaba por código con mapa de color, normales y oclusión.
- Zombis de la Unity Asset Store (rig humanoide); la pose del ahorcado se escribe directo en los músculos del avatar con `HumanPoseHandler` (`HangedPose.cs`).
- Audio 3D con `AudioSource` (`spatialBlend = 1`): pasos, gemidos, goteo, lamentos lejanos, teléfonos. Créditos en `CREDITS.md`.

---

## Preguntas generales rápidas

| Pregunta | Respuesta corta |
|---|---|
| ¿Qué es un prefab? | Un objeto guardado como plantilla para instanciarlo varias veces (los zombis). |
| ¿Diferencia entre `Update` y `FixedUpdate`? | `Update` corre cada frame; `FixedUpdate` a intervalos fijos para física con Rigidbody. Aquí casi todo usa `Update` porque el CharacterController no es un Rigidbody. |
| ¿Qué es una corrutina? | Una función que se pausa con `yield return` y sigue en otro frame (sustos, fundidos, rejas). |
| ¿Cómo se comunican los sistemas? | Eventos (`OnStateChanged`, `Noise.Emitted`, `Objective` completado) y singletons (`GameManager.Instance`). |
| ¿Cómo se gana y cómo se pierde? | Se gana aceptando la Piedra tras vencer a El Reflejo; se pierde con cordura 0, al ser atrapado por un zombi, El Ardiente o El Reflejo, o sepultado en el pasaje. |
| ¿Qué demuestra que funciona? | `tools\unity.ps1 smoke`: entra en Play mode sin ventana y recorre misiones, zombis, sustos, guardado y el jefe hasta la victoria. |
