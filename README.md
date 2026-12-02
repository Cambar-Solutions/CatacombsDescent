# As Above, So Below: Descenso (CatacombsDescent)

Survival horror en primera persona en las catacumbas de París, inspirado en la película *Así en la Tierra como en el Infierno* (*As Above, So Below*, 2014). Scarlett Marlowe busca la Piedra Filosofal de Flamel y descubre que la única salida es hacia el fondo. Basado en el GDD del equipo.

## Descargar y jugar

Ejecutable de Windows listo para jugar (sin Unity): [Releases](https://github.com/Cambar-Solutions/CatacombsDescent/releases/latest). Descarga `CatacombsDescent-Windows.zip`, descomprímelo completo y abre `CatacombsDescent.exe`.

## Controles

| Acción | Tecla |
|---|---|
| Moverse / mirar | WASD / ratón |
| Correr (gasta aliento) | Shift |
| Agacharse / esconderse | C |
| Gatear (automático bajo techo bajo) | Ctrl |
| Lámpara de aceite | F |
| Examinar / recoger / usar | E |
| Diario: objetivos, objetos, notas (← → cambia de página) | Tab |
| Pausa | ESC |

## Cómo se juega

Seis niveles en descenso. Cada uno es un **laberinto** dividido en zonas por **rejas de hierro**: cumples la misión de la zona, la reja se levanta, y al cruzarla se cierra de golpe detrás de ti. Al final, la **trampilla V.I.T.R.I.O.L.** solo se abre cuando terminaste el nivel. Cada llegada a un nivel guarda la partida.

| Nivel | Misión |
|---|---|
| 1. Catacumbas superiores | El túnel de entrada se derrumba. Reúne los 3 fragmentos del mapa de Papillon y la llave del guardián del osario (cuidada por un Colgado). Tutorial. |
| 2. La Cámara de Flamel | Reúne 4 ingredientes alquímicos y échalos al atanor en el orden de la Gran Obra (negro, blanco, amarillo, rojo). Si te equivocas, el horno revienta, te apaga la lámpara y atrae a los zombis. |
| 3. El pasaje estrecho | Recupera la cámara de Benji. Al tomarla, el túnel se derrumba detrás de ti: gatea hasta la salida antes de que te sepulte. |
| 4. La galería inundada | Gira las 3 válvulas para bajar el agua negra y abrir la compuerta. Los ahogados duermen bajo el agua. |
| 5. Los niveles infernales | Un teléfono suena. Sigue el sonido y contesta los 3: las llamadas que Scarlett nunca atendió. El Ardiente caza aquí. |
| 6. El Fondo | El Reflejo: ordena los recuerdos, confiésate ante los espejos y toma la Piedra Filosofal. |

**Amenazas**
- **Zombis (errantes):** patrullan, investigan ruidos (correr, chapotear, rejas, teléfonos) y te persiguen si te ven. La lámpara encendida te delata desde lejos; agachado y a oscuras casi no te ven. Te rodean por el laberinto (NavMesh). Su contacto es mortal.
- **Ahogados:** bajo el agua de la galería; emergen si chapoteas cerca.
- **El Ardiente:** zombi de fuego frío que ve en la oscuridad. La luz lo frena un instante, pero si lo mantienes en el haz devora tu llama.
- **Los Colgados:** cuerpos colgados; alternan dormidos e inquietos. Si pasas debajo cuando están inquietos te sujetan.
- **Nichos:** huecos de techo bajo al fondo de algunos callejones. Los muertos no caben ahí: escondido dentro eres invisible.
- **Sustos:** caras que se lanzan, cuerpos que caen del techo, la lámpara que muere y alguien de pie al volver, pasos detrás, susurros. El latido se acelera y la vista se cierra cuando un muerto está cerca.
- **Cordura:** baja en la oscuridad y con cada susto; a 0 pierdes. **Aceite:** la lámpara se apaga si no recoges bidones.

**Dificultad** (al elegir Nueva partida): Explorador, Normal o Descenso (más zombis, menos luz, muerte permanente opcional). **Opciones:** volumen, sensibilidad, muerte permanente. **Pausa:** reanudar, reiniciar nivel, opciones, salir.

## Trabajar en el proyecto

- **Unity 6000.6.8f1** con **Unity Hub abierto** (la licencia se valida a través de Hub). Escena: `Assets/_Game/Scenes/Catacombs.unity`.
- **Personajes de la Asset Store** (no están en git: su licencia no permite publicarlos; el ejecutable sí los incluye): en la Asset Store, *Add to My Assets* de FREE Zombie Male AAB, Free Female Zombie y Zombie Monster Animations FREE; en Unity, *Package Manager > My Assets > Download*; cierra Unity y ejecuta `.\tools\import-store-assets.ps1`. Sin ellos el juego usa figuras simples.
- **Texturas y sonidos** ya están en el repo; para volver a descargarlos: `tools\fetch-assets.ps1`, `tools\fetch-sounds.ps1`. Créditos en [CREDITS.md](CREDITS.md).

| Comando | Qué hace |
|---|---|
| `.\tools\unity.ps1 check` | Compila los scripts en segundos, sin abrir Unity |
| `.\tools\gencheck.ps1` | Valida el generador de laberintos con cientos de semillas |
| `.\tools\unity.ps1 scene` | Regenera la escena |
| `.\tools\unity.ps1 smoke` | Prueba automática del juego completo (misiones, zombis, sustos, jefe, guardado) |
| `.\tools\unity.ps1 shots` | Capturas de cada nivel, enemigos y sustos en `Logs/shots` |
| `.\tools\unity.ps1 method -Method CatacombsDescent.EditorTools.GameBuilder.BuildWindows` | Ejecutable en `Build/Windows` |

Mapa del código: [.kiro/steering/project-map.md](.kiro/steering/project-map.md). Plan del rediseño: [docs/PLAN_v0.3.md](docs/PLAN_v0.3.md). Preparación para la defensa: [docs/DEFENSA.md](docs/DEFENSA.md).

## Equipo

Erick Garcia Salgado · Isaac Jimenez Barcelata · Ximena Pulido Gutierrez · Angel Santiago Murga Arcos · Alicia Fernanda Ramirez Lopez · Jonathan Ocampo Flores

## Manual técnico
Abre `docs/manual/index.html` en el navegador: cada módulo muestra sus archivos y, por cada pieza, la pregunta, la respuesta corta y el código real con sus líneas. Tiene buscador y funciona en celular. Se regenera desde el código con `python tools\make-manual.py`.
