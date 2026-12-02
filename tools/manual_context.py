"""Content of the "Contexto del juego" tab: story, levels, enemies, tech sheet,
key numbers and things to keep in mind. Plain data; make-manual.py renders it.
Each section is a module (shows in the depth gauge) made of cards (searchable)."""


def C(title, q, a, body="", img=None):
    return {"title": title, "q": q, "a": a, "body": body, "img": img}


def table(head, rows):
    th = "".join(f"<th>{h}</th>" for h in head)
    tr = "".join("<tr>" + "".join(f"<td>{c}</td>" for c in r) + "</tr>" for r in rows)
    return f'<table class="files"><thead><tr>{th}</tr></thead><tbody>{tr}</tbody></table>'


def facts(pairs):
    return '<dl class="facts">' + "".join(f"<div><dt>{k}</dt><dd>{v}</dd></div>" for k, v in pairs) + "</dl>"


CONTEXT = [
    {
        "id": "historia", "depth": "−0 m", "title": "La historia",
        "sum": "Basado en el GDD «Así en la Tierra como en el Infierno» y en la película As Above, So Below (2014).",
        "cards": [
            C("Premisa", "¿De qué trata el juego?",
              "Scarlett baja a las catacumbas de París para terminar la búsqueda de su padre: la Piedra Filosofal que Nicolas Flamel habría escondido bajo la ciudad. Cada nivel es más profundo y más irreal.",
              img="level0_UpperCatacombs.jpg"),
            C("El tema", "¿Qué significa el título?",
              "«Lo que está abajo es como lo que está arriba». Bajar a las catacumbas es bajar a la propia culpa: cada personaje se encuentra con lo que más le pesa.",
              facts([("Scarlett", "no contestó la última llamada de su padre antes de que muriera"),
                     ("George", "vio ahogarse a su hermano a los once años"),
                     ("Benji", "el camarógrafo; su cámara se pierde en el pasaje estrecho"),
                     ("Flamel", "alquimista del siglo XIV; sus notas guían el descenso")])),
            C("El final", "¿Qué es la Piedra Filosofal en el juego?",
              "No es oro: es perdón. Se gana aceptando la culpa frente a El Reflejo. «La Piedra no se encuentra: se acepta.»",
              img="level5_TheBottom.jpg"),
            C("Inscripciones reales", "¿De dónde salen las frases en latín e italiano?",
              "V.I.T.R.I.O.L. es un acrónimo alquímico real («Visita el interior de la tierra y, rectificando, hallarás la piedra oculta»). «Lasciate ogne speranza» es la puerta del Infierno de Dante."),
        ],
    },
    {
        "id": "niveles", "depth": "−12 m", "title": "Los seis niveles",
        "sum": "Un descenso continuo de 6 niveles apilados cada 12 m. Cada uno tiene su zona del GDD, su misión y su amenaza.",
        "cards": [
            C("Resumen", "¿Qué hay en cada nivel?",
              "Cada nivel cambia el tipo de laberinto, la misión y lo que te caza.",
              table(["Nivel", "Misión", "Amenaza", "Lo distinto"], [
                  ["1. Catacumbas superiores", "3 fragmentos del mapa y la llave del guardián", "Errantes tras la 1.ª reja", "tutorial; paredes de osario"],
                  ["2. Cámara de Flamel", "4 ingredientes y el atanor", "4 Errantes", "puzzle alquímico; muchas velas"],
                  ["3. Pasaje estrecho", "recuperar la cámara de Benji", "el derrumbe que te persigue", "todo es gateo; sin zombis"],
                  ["4. Galería inundada", "girar 3 válvulas", "Ahogados bajo el agua", "chapotear hace ruido"],
                  ["5. Niveles infernales", "contestar 3 teléfonos", "Errantes y El Ardiente", "más bucles para huir"],
                  ["6. El fondo", "recuerdos, espejos y la Piedra", "El Reflejo", "jefe en 3 fases"],
              ])),
            C("Cómo se avanza", "¿Qué tiene que hacer el jugador en cada nivel?",
              "Explorar con la lámpara, cumplir la misión para abrir las rejas y bajar por la trampilla, que guarda el progreso."),
            C("Cómo se gana y se pierde", "¿Cuándo termina la partida?",
              "Se gana aceptando la Piedra tras El Reflejo. Se pierde con cordura en 0, al ser atrapado por un zombi, El Ardiente o El Reflejo, o sepultado en el derrumbe."),
        ],
    },
    {
        "id": "enemigos", "depth": "−24 m", "title": "Enemigos",
        "sum": "Cada enemigo obliga a jugar distinto: esconderse, no hacer ruido o controlar la luz.",
        "cards": [
            C("Errante", "¿Qué hace el zombi común?",
              "Patrulla los pasillos. Te ve a 14 m si llevas la lámpara encendida y a 5 m a oscuras; te oye al correr. Persigue a 2.7 m/s.", img="errante.jpg"),
            C("Ahogado", "¿Qué pasa en la galería inundada?",
              "Duerme bajo el agua y emerge si chapoteas cerca o pasas a menos de 3.5 m viéndolo."),
            C("El Ardiente", "¿Por qué es diferente?",
              "Fuego frío que ve en la oscuridad. Si lo alumbras de frente se aturde, pero si lo mantienes en la luz 1.5 s te apaga la lámpara.", img="ardiente.jpg"),
            C("Los Colgados", "¿Qué son las figuras colgadas?",
              "Cuerpos colgados del techo que alternan entre quietos e inquietos. Si pasas cerca mientras se agitan, te atrapan unos segundos y te quitan 30 % de cordura. Truco: cruzar cuando están quietos. Uno cuida la llave del nivel 1.", img="colgado.jpg"),
            C("El Reflejo", "¿Cómo es el jefe final?",
              "No se mata, se resuelve. Fase 1: ordenar tres recuerdos de la noche en que murió el padre. Fase 2: te caza y te apaga la luz; confesarte en tres espejos lo aleja. Fase 3: se detiene y aceptas la Piedra.",
              img="reflejo.jpg"),
        ],
    },
    {
        "id": "ficha", "depth": "−36 m", "title": "Ficha técnica",
        "sum": "Con qué está hecho y qué se entrega.",
        "cards": [
            C("Motor y paquetes", "¿Con qué versión de Unity está hecho?",
              "Unity 6 (6000.6.8f1) con Universal Render Pipeline.",
              facts([("Motor", "Unity 6000.6.8f1"), ("Render", "URP 17.6.0 con post-procesado (Volume)"),
                     ("IA", "AI Navigation 2.0.16 (NavMesh en tiempo de ejecución)"),
                     ("Entrada", "Input System 1.20.1 activo junto al Input Manager clásico; el código usa la clase Input"),
                     ("Lenguaje", "C# (.NET Standard 2.1)"), ("Plataforma", "Windows 64 bits")])),
            C("Tamaño del proyecto", "¿Cuánto código tiene?",
              "76 scripts y unos 9,900 líneas de C#, una sola escena y 6 niveles generados.",
              facts([("Scripts", "76 archivos .cs (juego + editor)"), ("Líneas", "≈ 9,900"),
                     ("Escenas", "1 (Catacombs.unity)"), ("Ejecutable", "≈ 240 MB (Build/Windows)"),
                     ("Pruebas", "más de 95 comprobaciones en la prueba de humo")])),
            C("Entregables", "¿Qué se entrega?",
              "El ejecutable en GitHub Releases, el repositorio con el código, la presentación de apoyo y este manual.",
              facts([("Juego", "github.com/Cambar-Solutions/CatacombsDescent/releases"),
                     ("Código", "github.com/Cambar-Solutions/CatacombsDescent"),
                     ("Presentación", "docs/Presentacion_Defensa.pptx"), ("Manual", "docs/manual/")])),
        ],
    },
    {
        "id": "numeros", "depth": "−48 m", "title": "Números clave",
        "sum": "Los valores que más preguntan, con el archivo donde se cambian.",
        "cards": [
            C("Mundo", "¿Qué medidas tiene el mapa?",
              "Las medidas salen de CatacombsBuilder y LevelGenerator.",
              table(["Valor", "Cantidad", "Archivo"], [
                  ["Celda", "2 × 2 m", "CatacombsBuilder.cs (cellSize)"],
                  ["Techo", "2.6 m, baja a 1.9 m con la profundidad", "CatacombsBuilder.cs"],
                  ["Gateo y nichos", "1.1 m de techo", "CatacombsBuilder.cs (crawlHeight)"],
                  ["Entre niveles", "12 m", "CatacombsBuilder.cs (levelDrop)"],
                  ["Agua", "45 cm bajo el suelo", "CatacombsBuilder.cs (floodDepth)"],
                  ["Laberinto", "35 celdas por lado (19 y 39 en niveles 3 y 5)", "LevelGenerator.cs"],
                  ["Semilla", "aleatoria en cada partida nueva (o fija: 1337)", "GameSettings.cs (RandomMap, NewRunSeed)"],
                  ["Derrumbe del nivel 3", "0.45 → 0.72 celdas/s, acelera por celda; ×0.85 / ×1 / ×1.1 por dificultad", "CollapseChase.cs"],
                  ["Nichos", "≈ 36 en total", "LevelGenerator.cs, MazeCarver.cs"],
              ])),
            C("Jugador", "¿Cuánto duran los recursos?",
              "Valores de la lámpara, la cordura y el aliento.",
              table(["Valor", "Cantidad", "Archivo"], [
                  ["Aceite", "≈ 5 min por tanque", "OilLamp.cs (drainPerSecond)"],
                  ["Barril", "+50 % de aceite, 2 usos", "OilBarrel.cs"],
                  ["Cordura", "≈ 45 s de oscuridad total la agotan", "SanitySystem.cs"],
                  ["Aliento", "se recupera al 35 % para volver a correr", "Stamina.cs"],
                  ["Lámpara", "spot de 68°, 22 m", "CatacombsSceneGenerator.cs"],
                  ["Minimapa", "radio de 9 m", "Minimap.cs (viewRadius)"],
                  ["Zonas seguras", "3 Explorador · 2 Normal · 1 Descenso por nivel", "CheckpointSystem.cs (CountFor)"],
              ])),
            C("Zombis", "¿Qué tan peligrosos son?",
              "Valores de Zombie, NavMeshBaker y ZombieDirector.",
              table(["Valor", "Cantidad", "Archivo"], [
                  ["Velocidad", "0.8 patrulla · 1.4 investiga · 2.7 persigue (m/s)", "Zombie.cs"],
                  ["Vista", "14 m con luz · 5 m a oscuras · 1.5 m agachado; cono de 140°", "Zombie.cs"],
                  ["Te atrapa a", "1.25 m", "Zombie.cs (catchDistance)"],
                  ["Te pierde", "tras 2.5 s sin verte; busca 7 s", "Zombie.cs"],
                  ["Agente", "1.6 m de alto, 0.32 m de radio", "NavMeshBaker.cs"],
                  ["Cantidad", "14 Explorador · 20 Normal · 26 Descenso", "ZombieDirector.cs"],
              ])),
        ],
    },
    {
        "id": "tener-en-cuenta", "depth": "−60 m", "title": "A tomar en cuenta",
        "sum": "Decisiones de diseño, reglas del proyecto y límites conocidos. Mejor saberlos antes de que los pregunten.",
        "cards": [
            C("Los zombis no están en el repositorio", "Si clono el proyecto, ¿por qué no veo zombis?",
              "Son de la Asset Store y su licencia no permite publicarlos en un repositorio público. Están en .gitignore y solo van dentro del ejecutable. Sin ellos el juego usa figuras de respaldo; se reimportan con tools/import-store-assets.ps1."),
            C("La escena se genera", "¿Puedo editar la escena a mano?",
              "No conviene: tools\\unity.ps1 scene la vuelve a crear desde CatacombsSceneGenerator y se pierde lo hecho a mano. Los cambios van en el código."),
            C("Un MonoBehaviour por archivo", "¿Por qué cada clase está en su propio archivo?",
              "Unity solo serializa un componente si el archivo se llama igual que la clase. Romper la regla hizo que el .exe fallara con «level0 is corrupted»."),
            C("Mapa aleatorio", "¿El mapa cambia cada partida?",
              "Sí, por defecto: cada partida nueva genera una semilla aleatoria y con ella un laberinto distinto. Se guarda en la partida, así Continuar y los checkpoints cargan el mismo mapa. En Nueva partida se puede cambiar a MAPA: FIJO (semilla 1337), y la semilla actual se ve en la pausa. Las pruebas usan la fija para que siempre den lo mismo."),
            C("Solo piensa el nivel actual", "¿Cómo rinde con 20 zombis?",
              "Solo los zombis del nivel donde estás se mueven y revisan su vista (cada 0.15 s). Además cada nivel es una malla por pieza, lo que reduce las llamadas de dibujo."),
            C("Unity Hub y licencia", "¿Por qué fallan los comandos de Unity a veces?",
              "Unity en consola pide la licencia al Hub: tiene que estar abierto y con la licencia Personal activa; si no, sale el error 198."),
            C("Límites conocidos", "¿Qué no tiene el juego?",
              "Solo hay build para Windows; no se probó con control (gamepad); el guardado es por nivel, no a mitad de nivel; los menús usan IMGUI, que es simple pero no tiene animaciones de interfaz."),
            C("El parche del equipo", "¿Qué aportó el equipo al final?",
              "La voz femenina de Scarlett (respiración y grito de muerte) y las zonas seguras a mitad de nivel. Lo hicieron inyectando código en el DLL compilado; después se pasó a código fuente (CheckpointSystem, CheckpointMarker, CheckpointRecord y los WAV en Resources/Audio) para que esté en el repositorio y lo cubra la prueba de humo. Sus notas están en docs/PARCHE_CATACOMBS_NOTAS.md."),
            C("ATAJOS para la demo", "¿Cómo mostramos todo sin jugar una hora?",
              "Menú principal → ATAJOS → nivel. En pausa, SALTAR NIVEL. Usa una ranura oculta y no toca las partidas guardadas."),
        ],
    },
    {
        "id": "ejecutar", "depth": "−72 m", "title": "Cómo ejecutarlo",
        "sum": "Para jugar basta el ejecutable; para trabajar en el proyecto, Unity 6 y los comandos de tools.",
        "cards": [
            C("Jugar", "¿Cómo lo abro?",
              "Descarga el zip del último release, descomprímelo y abre CatacombsDescent.exe. No necesita instalación."),
            C("Abrir el proyecto", "¿Cómo lo abro en Unity?",
              "Unity Hub → Add → carpeta CatacombsDescent, con la versión 6000.6.8f1. Para los zombis, importa los paquetes de la Asset Store con tools/import-store-assets.ps1."),
            C("Comandos", "¿Qué comandos hay?",
              "Todos están en tools/ y se corren desde PowerShell en la carpeta del proyecto.",
              table(["Comando", "Para qué"], [
                  ["tools\\unity.ps1 check", "compilar en segundos"],
                  ["tools\\unity.ps1 scene", "regenerar escena, materiales y prefabs"],
                  ["tools\\unity.ps1 smoke", "prueba de humo completa"],
                  ["tools\\unity.ps1 shots", "capturas en Logs/shots"],
                  ["tools\\gencheck.ps1", "validar laberintos"],
                  ["python tools\\make-manual.py", "regenerar este manual"],
                  ["python tools\\make-presentation.py", "regenerar la presentación"],
              ])),
        ],
    },
]
