# As Above, So Below: Descenso — CatacombsDescent

Survival horror en primera persona en las catacumbas de París. Desciende buscando la
Piedra Filosofal; la única salida es hacia el fondo. Basado en el GDD del equipo
(*Así en la Tierra como en el Infierno* / *As Above, So Below*).

## Descargar y jugar

Ejecutable de Windows listo para jugar (sin Unity): [Releases](https://github.com/Cambar-Solutions/CatacombsDescent/releases/latest). Descarga `CatacombsDescent-Windows.zip`, descomprímelo completo y abre `CatacombsDescent.exe`.

## Requisitos

- **Unity 6000.6.0f1** (exacta — el proyecto usa URP y el Input System).
- Abrir el proyecto con Unity Hub y cargar la escena **`Assets/_Game/Scenes/Catacombs.unity`**.
- Darle **Play** ▶. El juego arranca en el menú principal.

## Personajes de la Asset Store (solo para quien abre el proyecto en Unity)

Los zombis realistas vienen de 3 paquetes gratuitos de la Unity Asset Store y **no están en git** (su licencia no permite publicarlos). El ejecutable ya los incluye. Para trabajar en Unity:

1. En la Asset Store, *Add to My Assets*: FREE Zombie Male AAB, Free Female Zombie, Zombie Monster Animations FREE.
2. Unity > Window > Package Manager > My Assets > *Download* los 3, y cierra Unity.
3. `.\tools\import-store-assets.ps1`

Sin ellos el juego funciona con figuras simples.

## Controles

| Acción | Tecla |
|---|---|
| Moverse | WASD |
| Cámara | Mouse |
| Correr | Shift |
| Agacharse / esconderse | C |
| Gatear | Ctrl |
| Linterna on/off | F |
| Interactuar (trampillas, discos, notas) | E |
| Inventario / notas | Tab |
| Pausa | ESC |

## Loop de juego (MVP)

- **Objetivo:** descender por los 6 niveles hasta *El Fondo* y vencer a **El Reflejo** completando el ritual de la Piedra Filosofal → **victoria**.
- **Linterna con aceite:** se agota con el tiempo; recoge bidones de aceite para recargarla.
  La luz se atenúa gradualmente conforme baja el aceite.
- **Cordura:** baja en la oscuridad, se recupera con luz. Si llega a 0 → **game over**.
- **El Perseguidor:** una figura que te acecha en la oscuridad y mata al contacto. La luz
  de la linterna lo repele; esconderse (C) rompe la persecución.
- **Descenso irreversible:** el túnel colapsa detrás de ti y los pozos se sellan.
- **Bajar de nivel:** encuentra la trampilla (V.I.T.R.I.O.L.) en la salida de cada nivel y pulsa E.
- **Puzzle de la Cámara de Flamel:** la trampilla está sellada. Gira los 4 discos (E) para que muestren los símbolos del techo en orden invertido (como un reflejo). La nota de Flamel da la pista.
- **Resistencia:** correr (Shift) gasta resistencia (~6 s); agotado no puedes correr hasta recuperar un 35 %. Barra tenue abajo solo cuando no está llena.
- **Cordura visual:** sin barra; al bajar la cordura la pantalla se oscurece, pierde color, tiembla y se distorsiona (URP Volume).
- **Cámara:** balanceo al caminar/correr, sacudida en derrumbes, aterrizajes y cuando el Perseguidor te ve; al gatear se limita mirar arriba/abajo.
- **Vuelo (V):** solo en el editor y builds de desarrollo.
- **Los Colgados:** cuerpos colgando del techo (niveles 1, 4 y 5). Quietos hasta que te acercas; luego alternan dormidos / inquietos (balanceo + brillo rojo). Si pasas debajo mientras están inquietos te sujetan 2.5 s y pierdes cordura. Cronometra el paso. Uno custodia un callejón secreto con una **reliquia** (recuerdo + lámpara llena).
- **El Reflejo (jefe final, en El Fondo):** fase 1, toca los 3 recuerdos en orden cronológico (un error apaga la luz y reinicia); fase 2, te persigue (contacto letal) y apaga tu luz cada ~11 s; confíesate ante los 3 espejos (E); fase 3, toma la Piedra en el altar (E) para aceptar la culpa y ganar.
- **Dificultad (al elegir Nueva partida):** Explorador (menos gasto de aceite/cordura, amenazas más lentas y menos dañinas), Normal, Descenso/hardcore (luz escasa, amenazas más rápidas; muerte permanente opcional en Opciones). Se guarda con la partida.
- **Opciones:** volumen, sensibilidad del ratón y muerte permanente (menú principal y pausa).
- **Audio (procedural, sin assets):** pasos sobre hueso/agua, respiración por cansancio o miedo, goteo 3D, golpes de terror, derrumbes, drone en el menú y coro en el final.
- **Checkpoints:** cada entrada de nivel autoguarda (3 ranuras). Menú: Nueva partida / Continuar. Al morir: Volver al checkpoint.
- **Notas:** fragmentos de Scarlett, George y Flamel en cada nivel; se leen en el inventario (Tab).

## Sistemas (código)

Todo en `Assets/_Game/Scripts/`:

- `Systems/GameManager.cs` — máquina de estados (menú / jugando / pausa / game over / victoria).
- `Systems/GameUI.cs` — pantallas (IMGUI).
- `Systems/VictoryTrigger.cs` — detecta la llegada al fondo.
- `Systems/SanitySystem.cs` — cordura.
- `Systems/CrouchHide.cs` — agacharse / gatear / esconderse.
- `Systems/Pursuer.cs` — enemigo que persigue.
- `OilLamp.cs`, `OilPickup.cs`, `LampHud.cs` — linterna, aceite y HUD.
- `Systems/DescentDirector.cs` — descenso irreversible.
- `Generation/` — generación procedural de las catacumbas.

La escena se arma proceduralmente. Para regenerarla: menú de Unity
`Catacombs → Generate Scene`, o por CLI:

```
Unity.exe -batchmode -quit -projectPath . -executeMethod CatacombsDescent.EditorTools.CatacombsSceneGenerator.GenerateFromCLI
```

## Pruebas (headless)

```
# Smoke test del loop de juego (entra a playmode, valida sistemas y estados)
Unity.exe -batchmode -projectPath . -executeMethod CatacombsDescent.EditorTools.MvpSmokeTest.Run

# Build ejecutable de Windows (sale en Build/Windows/)
Unity.exe -batchmode -projectPath . -executeMethod CatacombsDescent.EditorTools.GameBuilder.BuildWindows
```

## Equipo

Erick Garcia Salgado · Isaac Jimenez Barcelata · Ximena Pulido Gutierrez ·
Angel Santiago Murga Arcos · Alicia Fernanda Ramirez Lopez · Jonathan Ocampo Flores

## Ejecutable (Windows)

```
.\tools\unity.ps1 method -Method CatacombsDescent.EditorTools.GameBuilder.BuildWindows
```

Sale en `Build/Windows/CatacombsDescent.exe` (carpeta ignorada por git; comparte la carpeta completa).
