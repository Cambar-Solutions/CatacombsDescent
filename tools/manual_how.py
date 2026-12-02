"""'Cómo funciona' for each code piece, keyed by its title in make-manual.py:
(steps, params). steps: what happens, in order. params: (name, what it is / its value).
Plain Spanish, no code needed to follow it."""

HOW = {
    # ---------------------------------------------------------------- arquitectura
    "El director se instala solo": (
        ["Antes de cargar cualquier escena, Unity llama a Hook() por el atributo [RuntimeInitializeOnLoadMethod].",
         "Hook() se suscribe al evento SceneManager.sceneLoaded.",
         "Cuando la escena termina de cargar, EnsureInstalled() busca un CatacombsBuilder.",
         "Si lo encuentra y todavía no hay LevelDirector, crea un GameObject con ese componente."],
        [("[RuntimeInitializeOnLoadMethod]", "atributo de Unity que ejecuta un método estático sin necesitar un objeto en la escena"),
         ("SceneManager.sceneLoaded", "evento que Unity lanza cada vez que carga una escena"),
         ("[DefaultExecutionOrder(50)]", "hace que LevelDirector corra después de DescentDirector (orden 0), que construye los niveles")]),
    "Orden de arranque": (
        ["Si los niveles aún no existen, llama a builder.Build().",
         "Borra las misiones viejas y hornea el NavMesh sobre la geometría.",
         "Agrega al jugador los componentes que falten (interactuar, aliento, cámara, audio, sustos) y el HUD, el minimapa y los efectos de cordura.",
         "Populate() crea misiones, notas, Colgados y reliquias de cada nivel.",
         "Lee la partida pendiente, aplica la dificultad, coloca los zombis y, si había partida, la aplica."],
        [("builder", "el CatacombsBuilder con los 6 niveles"),
         ("SaveSystem.Pending", "la partida a cargar; null si es partida nueva"),
         ("GameSettings.Current", "dificultad: decide cuántos zombis salen")]),
    "Máquina de estados del juego": (
        ["Todo cambio de estado pasa por SetState().",
         "ApplySideEffects() decide: si el estado es Playing, el tiempo corre y el cursor se bloquea; en cualquier otro, el tiempo se detiene y el cursor queda libre.",
         "Al final lanza el evento OnStateChanged para que otros sistemas reaccionen (audio, guardado, menús)."],
        [("GameState", "MainMenu, Playing, Paused, GameOver o Victory"),
         ("Time.timeScale", "1 = el juego corre; 0 = todo lo que usa deltaTime se congela"),
         ("GameManager.Instance", "singleton: la única instancia, accesible desde cualquier script"),
         ("OnStateChanged", "evento C# al que se suscriben LevelDirector, GameAudio y otros")]),

    # ---------------------------------------------------------------- mapa
    "La celda": (
        ["GridMap guarda un arreglo de Cell de ancho × alto; la celda (x, y) está en la posición y·ancho + x.",
         "Cada valor dice qué es esa celda; todo lo demás (mallas, props, zombis) se decide leyendo este arreglo.",
         "Una celda es caminable si no es Rock."],
        [("Cell", "Rock 0, Floor 1, Water 2, Crawl 3, Chamber 4, Entrance 5, Exit 6 (cabe en un byte)"),
         ("cellSize", "2 m: convierte una celda a metros en CatacombsBuilder")]),
    "Tallar: backtracker recursivo": (
        ["Los nodos son las celdas con coordenadas impares; las pares son paredes entre nodos.",
         "Empieza en el lado oeste, a media altura, y mete ese nodo en una pila.",
         "Mira los vecinos no visitados del nodo de arriba de la pila y elige uno al azar; con probabilidad Straightness repite la dirección anterior para hacer pasillos largos.",
         "Rompe la pared entre ambos, marca el vecino y lo mete en la pila.",
         "Si no hay vecinos libres, saca el nodo de la pila (retrocede). Termina cuando la pila queda vacía: todo está conectado por un único camino."],
        [("Straightness", "0.3 a 0.7 según el nivel: qué tanto siguen recto los pasillos"),
         ("rng", "RngXorShift con la semilla: mismo resultado en cada partida"),
         ("o.Corridor", "qué se talla: Floor normalmente, Crawl en el pasaje estrecho")]),
    "La salida más lejana": (
        ["Bfs() recorre el laberinto por capas desde la entrada y anota la distancia de cada celda.",
         "La salida es la celda con la distancia más grande.",
         "PathTo() reconstruye el camino principal yendo desde la salida hacia celdas con distancia cada vez menor."],
        [("dist[x, y]", "pasos desde la entrada; −1 si no se puede llegar"),
         ("MainPath", "lista de celdas del camino entrada → salida; ahí se ponen las rejas")]),
    "Rejas que no se rodean": (
        ["Para cada reja calcula su lugar ideal: repartidas a partes iguales a lo largo del camino principal.",
         "Busca alrededor de ese punto una celda que sea pasillo recto (sin cruces).",
         "Descarta las que estén pegadas al inicio o al final, o a menos de 4 celdas de otra reja.",
         "Como el laberinto es perfecto, cerrar esa celda parte el mapa en dos: no hay otro camino."],
        [("Gates", "rejas del nivel: 2 en el nivel 1, 1 en los niveles 4 y 5, 0 en el resto"),
         ("IsStraight", "la celda tiene exactamente dos vecinos opuestos abiertos"),
         ("NearAny(..., 4)", "separación mínima de 4 celdas entre rejas")]),
    "Zonas con flood fill": (
        ["Las rejas se marcan antes con un id especial (1000 + número de reja), así el relleno no las cruza.",
         "Desde una celda inicial, mete vecinos caminables sin zona en una pila y les pone el número de zona.",
         "La zona 0 empieza en la entrada; la zona k + 1 empieza justo después de la reja k."],
        [("zoneOf[]", "zona de cada celda; −1 si es roca"),
         ("GateIdBase", "1000: valor que identifica una celda de reja")]),
    "Nichos para esconderse": (
        ["Primero se juntan los callejones sin salida: celdas con un solo vecino abierto.",
         "Mientras queden más de 8 callejones libres, toma uno al azar.",
         "Si es agua lo salta; si no, lo convierte en Crawl (techo de 1.1 m).",
         "Los zombis miden 1.6 m: no caben y, además, no ven a quien está escondido ahí."],
        [("Niches", "nichos pedidos: 14 en los niveles 1 y 5, 12 en el 2, 10 en el 4"),
         ("ReservedDeadEnds", "8: callejones que siempre quedan libres para objetos de misión")]),
    "Semilla del mapa": (
        ["Al empezar una partida nueva, NewRunSeed() da un número al azar (o 1337 si el mapa es fijo).",
         "Se guarda en CatacombsBuilder.NextRunSeed y en la partida (SaveData.seed).",
         "Build() usa la semilla de la partida que se va a cargar; si no hay, la de la partida nueva.",
         "Con la misma semilla el laberinto, los props, las misiones y los zombis salen idénticos."],
        [("RandomMap", "opción guardada en PlayerPrefs; por defecto aleatorio"), ("FixedSeed", "1337, el mapa probado"),
         ("SaveData.seed", "0 en partidas viejas: usa la de la escena")]),
    "Opciones por nivel": (
        ["LevelGenerator elige un MazeOptions según la zona del GDD (ZoneKind).",
         "El primer número es el tamaño del mapa en celdas; luego se llama a MazeCarver.Generate con esas opciones."],
        [("Tamaño", "35 celdas por lado; 19 en el pasaje estrecho; 39 en los infernales"),
         ("LoopChance", "0 % a 15 %: muros extra que se rompen para tener rutas alternativas"),
         ("Rooms / RoomRadius", "salas de 3×3 o 5×5 alrededor de cruces"),
         ("WaterChance", "45 % de los pasillos con agua en la galería inundada")]),

    # ---------------------------------------------------------------- mundo
    "Suelo y techo por celda": (
        ["Recorre todas las celdas y salta las de roca.",
         "Por cada celda agrega un cuadrado de suelo; cada esquina sube o baja unos centímetros con ruido.",
         "Si es agua, el suelo baja y encima se pone otro cuadrado plano: la superficie del agua.",
         "Agrega el techo mirando hacia abajo: a 1.1 m si es gateo, o a la altura del nivel con ruido."],
        [("cellSize", "2 m por celda"), ("floodDepth", "0.45 m: cuánto baja el suelo con agua"),
         ("floorJitter / ceilJitter", "0.08 m y 0.18 m de irregularidad"),
         ("levelCeil", "2.6 m en el nivel 1, baja hasta 1.9 m al descender")]),
    "Muros donde hay roca": (
        ["Face() revisa los 4 lados de la celda.",
         "Si el vecino es roca, agrega un muro vertical que empieza debajo del suelo y termina arriba del techo más alto posible.",
         "Si el vecino es gateo y esta celda no, pone un dintel que cierra el hueco entre los dos techos.",
         "Si esta celda es agua y la vecina está seca, cierra el escalón para que no se vea el vacío."],
        [("wallTop", "techo máximo + 0.1 m: el muro se solapa con el techo y no se filtra luz"),
         ("wallBase", "por debajo del suelo, por la misma razón")]),
    "Material por zona": (
        ["Niveles 5 y 6 (infernales y el fondo): muros de roca.",
         "Niveles 1 y 3: pared de osario con huesos y cráneos.",
         "El resto: ladrillo húmedo.",
         "CreatePiece() convierte cada lista de cuadrados en una Mesh con MeshFilter, MeshRenderer y MeshCollider (el agua no lleva collider)."],
        [("ossuaryMaterial", "Catacomb Wall 001 (CC0): color, normales, oclusión y altura para parallax; un mosaico mide 2 m"),
         ("wallMaterial", "castle_brick_01 de Poly Haven"), ("rockMaterial", "Rock030 de ambientCG"),
         ("MeshCollider", "permite caminar, chocar y hornear el NavMesh")]),
    "Agua estancada": (
        ["Las celdas de agua bajan 45 cm y encima se pone un cuadrado plano: la superficie.",
         "Su material lleva la textura Slimy Water (color y normales) y un mapa de detalle con ondas de lago.",
         "Cada frame WaterSurface mueve la capa de color en una dirección y la de ondas en otra, muy despacio.",
         "Con suavidad 0.93 la lámpara se refleja y el reflejo tiembla con las ondas."],
        [("scumDrift", "0.006, 0.003 UV/s: la capa de restos"), ("rippleDrift", "−0.025, 0.018 UV/s: las ondas"),
         ("tiling", "un mosaico por celda (0.5) y 3 de ondas (1.5)")]),
    "Irregular sin grietas": (
        ["Mezcla x, y y un canal con números primos y operaciones de bits (hash).",
         "Convierte el resultado a un valor entre −1 y 1.",
         "Como depende solo de la esquina, dos celdas vecinas reciben exactamente el mismo valor en la esquina que comparten."],
        [("channel", "0 = suelo, 1 = techo (dan relieves distintos)")]),
    "Oscuridad total": (
        ["Quita el cielo y pone la luz ambiente en negro con intensidad 0.",
         "Activa niebla exponencial casi negra: lo lejano desaparece.",
         "Crea la linterna como luz spot hija de la cámara: apunta a donde miras."],
        [("fogDensity", "0.045"), ("spotAngle", "68°"), ("range", "22 m"),
         ("intensity", "6 (OilLamp la baja cuando queda poco aceite)"), ("shadows", "Soft: sombras suaves")]),

    # ---------------------------------------------------------------- props
    "Densidad por zona": (
        ["Cada zona devuelve su paleta de densidades.",
         "Cantidad de cada prop = celdas del nivel ÷ 100 × densidad."],
        [("crateDensity", "cajas por cada 100 celdas"), ("candleDensity", "velas (4 en el fondo, 0.4 en el pasaje)"),
         ("rubbleDensity", "montones de roca"), ("columnChance", "probabilidad de columnas en cada sala")]),
    "Pegado al muro": (
        ["Hasta 12 intentos: toma una celda al azar que no esté ocupada.",
         "Prueba sus 4 lados empezando por uno al azar; si un vecino es roca, sirve.",
         "Calcula la posición pegada a ese muro con un pequeño corrimiento lateral y un giro que mira hacia el pasillo.",
         "Marca la celda como ocupada para que no se amontonen dos props."],
        [("taken", "celdas ya usadas por cajas o barriles"),
         ("0.38 m", "distancia del centro del prop al muro")]),
    "Prefab desde Resources": (
        ["Resources.Load busca Props/<nombre> dentro de cualquier carpeta Resources.",
         "Si no existe devuelve null y quien lo llamó usa una figura primitiva.",
         "Si existe, lo instancia como hijo del nivel con su posición, giro y escala."],
        [("name", "nombre del prefab (wine_barrel_01, rock_07…)"), ("yaw", "giro en grados sobre el eje vertical"),
         ("scale", "tamaño relativo (las rocas varían entre 0.2 y 0.9)")]),
    "FBX a prefab": (
        ["Carga el FBX descargado de Poly Haven.",
         "Crea un objeto raíz vacío e instancia el modelo dentro.",
         "Cambia sus materiales por URP Lit con la textura de color (_diff) y la de normales (_nor_gl).",
         "Mide el modelo, lo escala a su altura real, lo centra y lo apoya en el suelo (y = 0).",
         "Lo guarda como prefab en Resources/Props."],
        [("Models", "lista (modelo, altura): barril 0.95 m, roca 0.45 m, caja 0.6 m, vasija 0.22 m"),
         ("_made", "caché para no recrear el mismo material dos veces")]),
    "Barril de aceite": (
        ["El texto del prompt cambia según los usos y el aceite: «Rellenar», «Lámpara llena» o «Barril vacío».",
         "Solo se puede usar si le quedan usos y la lámpara está por debajo del 97 %.",
         "Al usarlo suma aceite, gasta un uso, suena goteo, hace ruido y baja el brillo del barril."],
        [("refillAmount", "0.5: la mitad del tanque"), ("uses", "2 usos por barril"),
         ("Noise.Emit(..., 6)", "ruido de 6 m: un zombi cerca lo oye")]),
    "Vela que parpadea": (
        ["Cada frame calcula ruido Perlin con el tiempo para un valor suave entre 0.7 y 1.15.",
         "De vez en cuando un Perlin lento baja de 0.15 y simula una corriente de aire (×0.5).",
         "Multiplica la intensidad de la luz y la altura de la llama por ese valor."],
        [("Perlin(t · 7)", "frecuencia del parpadeo"), ("seed", "aleatorio por vela para que no parpadeen igual")]),

    # ---------------------------------------------------------------- jugador
    "Movimiento": (
        ["Lee las teclas (WASD) como un vector y lo convierte a la dirección hacia donde mira el jugador.",
         "Elige la velocidad: caminar, o correr si se mantiene Shift y el aliento lo permite.",
         "En el suelo la velocidad vertical es −1 (pegado al piso); con Espacio salta con v = √(altura · −2 · gravedad).",
         "En el aire suma gravedad × deltaTime cada frame.",
         "Mueve el CharacterController con velocidad × deltaTime."],
        [("walkSpeed / sprintSpeed", "velocidad al caminar y al correr"), ("jumpHeight / gravity", "altura del salto y gravedad"),
         ("canSprint", "Stamina lo apaga cuando te agotas"), ("Time.deltaTime", "segundos desde el frame anterior")]),
    "Aceite": (
        ["Mientras la lámpara está encendida, el aceite baja drainPerSecond × deltaTime.",
         "Al llegar a 0 se apaga sola.",
         "La intensidad de la luz baja poco a poco con el aceite y parpadea cuando queda poco."],
        [("oil", "de 0 a 1"), ("drainPerSecond", "1/300: unos 5 minutos por tanque"),
         ("lowOilThreshold", "0.25: desde aquí parpadea"), ("Snuff(s)", "apagón temporal (El Ardiente, el atanor)")]),
    "Cordura": (
        ["Solo cuenta mientras se está jugando.",
         "Está a oscuras si no hay lámpara, está apagada o le queda menos de 8 % de aceite.",
         "A oscuras resta; con luz suma, más despacio.",
         "Mathf.Clamp01 la mantiene entre 0 y 1; al llegar a 0 llama a Break() y es game over."],
        [("drainPerSecond", "1/45: 45 s de oscuridad total la agotan"), ("recoverPerSecond", "1/120: tarda 2 min en recuperarse"),
         ("lowOilThreshold", "0.08: con menos aceite cuenta como oscuridad")]),
    "La cordura se ve en pantalla": (
        ["Suaviza el valor de cordura para que la imagen no salte.",
         "Calcula k entre 0 (cuerdo) y 1 (a punto de romperse); la tensión por zombis cercanos también lo sube.",
         "La viñeta sube de forma lineal; la aberración cromática y la distorsión con k², suaves al principio y brutales al final.",
         "Un pulso senoidal, más rápido cuanto menor es la cordura, hace latir la viñeta."],
        [("baseVignette", "0.22: un poco de oscuridad en los bordes siempre"), ("maxVignette", "0.6"),
         ("Volume", "SanityVolumeProfile en Resources: viñeta, aberración, grano, distorsión y color")]),
    "Aliento": (
        ["Mientras corres, el aliento baja; si llega a 0 quedas agotado.",
         "Cuando dejas de correr, espera un momento y luego se recupera.",
         "Ya agotado, no puedes volver a correr hasta recuperar el 35 %."],
        [("sprintSeconds", "cuánto dura una carrera completa"), ("refillSeconds / regenDelay", "velocidad y espera para recuperarse"),
         ("recoverThreshold", "0.35")]),

    # ---------------------------------------------------------------- misiones
    "Interactable": (
        ["Es una clase abstracta: no se usa sola, se hereda.",
         "Cada hija define el texto (Prompt), si se puede usar ahora (CanInteract) y qué hace (Interact)."],
        [("Prompt", "texto después de «[E]»"), ("CanInteract", "false oculta el texto e ignora la tecla"),
         ("Interact(who)", "lo que pasa al pulsar E")]),
    "Qué estás mirando": (
        ["Cada frame lanza un rayo desde la cámara hacia adelante.",
         "Primero un SphereCast (un rayo grueso, más fácil de apuntar) y si no toca nada, un Raycast normal.",
         "Si lo que toca tiene un Interactable que se puede usar, se vuelve el foco.",
         "Al pulsar E llama a Interact() del foco; OnGUI dibuja «[E] texto» en pantalla."],
        [("reach", "distancia máxima para usar algo"), ("aimRadius", "grosor del SphereCast"),
         ("interactKey", "E")]),
    "Objetivos": (
        ["Add() crea un objetivo con su texto y cuántas veces hay que cumplirlo.",
         "Progress() suma avance sin pasarse del total.",
         "Cuando se completa lanza el evento Completed; el objetivo actual es el primero sin completar."],
        [("need", "cuántos hacen falta (3 fragmentos, 4 ingredientes…)"), ("Completed", "evento que abre rejas y trampillas")]),
    "Misión del nivel 1": (
        ["Crea los objetivos: 3 fragmentos del mapa y la llave.",
         "Conecta los fragmentos con la reja 0 y la llave con la reja 1.",
         "Pide 3 callejones de la zona 0 para los fragmentos y 1 de la zona 1 para la llave.",
         "En la entrada del callejón de la llave cuelga un Colgado."],
        [("Pick(c, zone, count)", "busca callejones lejanos y separados dentro de una zona"),
         ("Protected", "celdas donde no puede caer un derrumbe")]),
    "Rejas que se abren": (
        ["OpenGateWhenDone() se suscribe al evento Completed.",
         "Cuando se completa el objetivo correcto, abre su reja y muestra un mensaje.",
         "Open() sube la reja con una corrutina, suena y quita el NavMeshObstacle: los zombis también pueden pasar."],
        [("gate", "número de la reja"), ("instant", "abrir sin animación (al cargar partida)")]),
    "El atanor (nivel 2)": (
        ["Next guarda qué etapa toca: 0 negro, 1 blanco, 2 amarillo, 3 rojo.",
         "Si la vasija que echas es la de Next, avanza: la llama cambia de color y, a la cuarta, se resuelve y se abre la trampilla.",
         "Si no, revienta: Next vuelve a 0, las vasijas se llenan otra vez y tienes que esperar 2.5 s para volver a intentarlo.",
         "Al reventar apaga la lámpara 6 s, baja la cordura 15 % y hace un ruido de 30 m."],
        [("Stages", "Nigredo, Albedo, Citrinitas, Rubedo (orden de la Gran Obra)"),
         ("Next", "etapa esperada"), ("_cooldownUntil", "2.5 s de espera tras un error")]),
    "Derrumbe del nivel 3": (
        ["Al tomar la cámara de Benji, tras 2 s, el techo se cae celda por celda por el camino hasta la salida.",
         "La espera entre celdas baja con cada celda caída: empieza a 0.45 celdas/s y llega a 0.72.",
         "Gatear normal es 0.56 celdas/s: hay que gatear corriendo (Shift) y administrar el aliento.",
         "Dos celdas por delante caen piedras como aviso; si te alcanza o te deja sin salida, mueres."],
        [("startCellsPerSecond", "0.45"), ("accelPerCell", "+0.012 por celda"), ("maxCellsPerSecond", "0.72"),
         ("DifficultyFactor", "×0.85 Explorador, ×1 Normal, ×1.1 Descenso")]),
    "Bajar de nivel": (
        ["Funde la pantalla a negro en 0.7 s.",
         "Teletransporta al jugador a la entrada del nivel de abajo (apaga el CharacterController un instante para que no lo devuelva).",
         "Sacude la cámara y suena un golpe: la caída.",
         "Guarda el checkpoint y vuelve a mostrar la imagen en 1.2 s."],
        [("toLevel", "nivel destino"), ("HudMessage.Fade", "0 = imagen visible, 1 = negro")]),

    # ---------------------------------------------------------------- zombis
    "Máquina de estados": (
        ["Cada 0.15 s revisa si te ve y ejecuta la regla de su estado.",
         "Patrulla: camina a celdas al azar; si te ve, persigue.",
         "Investiga: va adonde oyó el ruido; al llegar, busca.",
         "Persigue: va a tu posición (o a la última vista); te atrapa a 1.25 m; si no te ve 2.5 s, busca.",
         "Busca: gira la cabeza 7 s donde te perdió y vuelve a patrullar. Dormido (Ahogado) despierta si te ve a menos de 3.5 m; Aturdido vuelve a perseguir tras 1.2 s."],
        [("patrolSpeed / investigateSpeed / chaseSpeed", "0.8 / 1.4 / 2.7 m/s"),
         ("loseSightSeconds", "2.5 s"), ("searchSeconds", "7 s"), ("catchDistance", "1.25 m")]),
    "Vista": (
        ["Traza un vector desde su cabeza (1.55 m) hasta tu pecho.",
         "El alcance depende de tu lámpara (14 m encendida, 5 m apagada) y se reduce a 1.5 m si estás agachado.",
         "Si estás escondido en un nicho, no te ve.",
         "Si estás a más de 2 m y fuera de su cono (70° a cada lado de su frente), no te ve.",
         "Physics.Linecast: si algo que no eres tú corta la línea (un muro), no te ve."],
        [("sightLit / sightDark / sightHidden", "14 / 5 / 1.5 m"), ("halfFov", "70°: cono total de 140°")]),
    "Oído": (
        ["Cualquier script llama a Noise.Emit(posición, radio).",
         "Todos los zombis están suscritos al evento desde que nacen.",
         "Si el ruido está dentro del radio y el zombi no está persiguiendo ni aturdido, va a investigar ese punto.",
         "Si estaba dormido (Ahogado), despierta."],
        [("radio", "barril 6 m, Ahogado al despertar 6 m, atanor 30 m"), ("Emitted", "evento estático: no hace falta conocer a los zombis")]),
    "NavMesh en tiempo de ejecución": (
        ["Borra el NavMesh anterior (al reiniciar o regenerar).",
         "Configura el agente: altura, radio, escalón y pendiente máximos.",
         "Calcula una caja que cubre los 6 niveles.",
         "Junta los colliders de la geometría y construye el NavMesh con NavMeshBuilder; lo registra con NavMesh.AddNavMeshData."],
        [("AgentHeight", "1.6 m: no cabe en techos de 1.1 m (gateo y nichos)"), ("AgentRadius", "0.32 m"),
         ("agentClimb", "0.5 m: puede entrar y salir del agua"), ("agentSlope", "45°")]),
    "Cuántos y dónde": (
        ["extra vale −1 en Explorador, 0 en Normal y +1 en Descenso, y se suma a cada grupo.",
         "Según la zona del nivel pide zombis de un tipo en una zona del laberinto.",
         "Spawn() usa celdas de suelo (o de agua para Ahogados), no protegidas y a 12 celdas o más de la entrada.",
         "Los separa al menos 6 celdas entre sí; hasta 200 intentos."],
        [("extra", "ajuste por dificultad"), ("zone", "−1 = cualquier zona; 0 = antes de la primera reja"),
         ("12 celdas", "distancia mínima a la entrada"), ("6 celdas", "separación entre zombis")]),
    "Siempre visibles": (
        ["Mide el tamaño del modelo con los límites (Bounds) de todos sus renderers.",
         "Lo escala para que tenga la altura deseada.",
         "Activa updateWhenOffscreen: Unity recalcula los límites con la animación y deja de ocultarlo por error."],
        [("height", "1.65 a 1.82 m; 1.9 m El Ardiente"),
         ("updateWhenOffscreen", "propiedad de SkinnedMeshRenderer; sin ella Unity usaba la caja de la pose inicial")]),

    # ---------------------------------------------------------------- sustos
    "Ritmo de los sustos": (
        ["No hace nada si no se está jugando, si hay otro susto o si aún no toca.",
         "Si estás muriendo, leyendo el diario o con un zombi cerca (tensión > 0.3), lo pospone 5 s.",
         "Recorre los tipos de susto desde uno al azar, salta el último y prueba hasta que uno sirva.",
         "El siguiente llega en un tiempo aleatorio, más corto cuanto más profundo estás."],
        [("cooldownShallow / cooldownDeep", "rango de espera arriba y abajo"), ("Tension > 0.3", "no asusta durante una persecución")]),
    "Cada susto revisa el lugar": (
        ["Play() elige la corrutina del tipo pedido.",
         "Cada tipo revisa su condición: espacio libre delante, no estar gateando, un techo para colgar al Colgado…",
         "Si no se cumple devuelve false y el director prueba otro."],
        [("kind", "FaceLunge, HangedDrop, LampDies, StepsBehind, Whisper"), ("force", "obliga el susto (pruebas y capturas)")]),
    "Latido": (
        ["Cada 2 s actualiza la lista de zombis; cada 0.2 s mide la distancia al más cercano del nivel.",
         "La cercanía se vuelve un valor de 0 a 1; si te está persiguiendo, cuenta el doble.",
         "La tensión sube rápido (1.5/s) y baja despacio (0.4/s).",
         "El volumen del latido es la tensión × 0.9 y también aumenta la viñeta."],
        [("range", "distancia a la que empieza el latido"), ("Tension", "0 a 1; la lee SanityEffects")]),

    # ---------------------------------------------------------------- sonido
    "Grupos de sonido": (
        ["Get() carga una sola vez todos los clips de Resources/Audio/<grupo> y los guarda.",
         "Pick() elige uno al azar.",
         "PlayAt() crea una fuente 3D temporal en el punto y lo reproduce; devuelve false si el grupo está vacío para usar el sonido sintetizado."],
        [("group", "steps_stone, zombie, breath, drip…"), ("volume", "0 a 1")]),
    "Voz de los zombis": (
        ["Sin grabaciones reproduce en bucle un gruñido sintetizado.",
         "Con grabaciones lleva una cuenta atrás hasta el siguiente gemido.",
         "Persiguiendo: cada 1.2 a 2.5 s, con 40 % de probabilidad de grito de monstruo; patrullando: cada 4 a 9 s."],
        [("AudioSource", "3D, se oye a 20 m como máximo, tono 0.8 a 1.05 por zombi"), ("volumen", "1 persiguiendo, 0.6 patrullando")]),
    "Sonido detrás del muro": (
        ["Traza una línea desde la cabeza del zombi hasta la cámara.",
         "Si algo que no eres tú la corta, está detrás de un muro.",
         "Mueve el filtro paso bajo hacia 900 Hz (detrás del muro) o 22 000 Hz (sin filtro) y el volumen hacia 45 % o 100 %.",
         "Se repite cada 0.15 s, con transición suave."],
        [("cutoffFrequency", "900 Hz apagado / 22 000 Hz normal"), ("_baseVolume", "0.5 patrullando, 0.9 persiguiendo")]),

    # ---------------------------------------------------------------- interfaz
    "Menú principal": (
        ["OnGUI se ejecuta cada frame y redibuja el menú.",
         "GUI.Button dibuja el botón y devuelve true solo en el frame del clic.",
         "Cada botón cambia la página del menú o llama a una acción; CONTINUAR solo aparece si hay partida guardada."],
        [("MenuPage", "Main, NewGameSlots, ContinueSlots, Options, Shortcuts")]),
    "ATAJOS": (
        ["StartAtLevel() guarda una partida del nivel elegido en una ranura oculta y recarga la escena; LevelDirector la aplica y te pone en ese nivel.",
         "SkipLevel() reanuda el juego y, si no es el último nivel, usa la misma bajada que la trampilla.",
         "En el último nivel termina el juego con la victoria."],
        [("DemoSlot", "3: ranura oculta, tus 3 partidas no se tocan"), ("IsDemo", "true en esas partidas; muestra SALTAR NIVEL")]),
    "Lo explorado": (
        ["Convierte tu posición a celda.",
         "Marca como vistas las celdas en un cuadrado de 3×3 alrededor.",
         "El arreglo se reinicia al cambiar de nivel."],
        [("revealRadius", "1 celda a cada lado"), ("_seen[]", "un bool por celda del nivel")]),
    "Minimapa que gira": (
        ["Toma hacia dónde mira la cámara en el plano (f) y su perpendicular (right).",
         "Por cada pixel del círculo calcula u, v entre −1 y 1; fuera del círculo es transparente y cerca del borde dibuja el aro.",
         "El punto del mundo es tu posición + (right · u + f · v) × radio; busca su celda.",
         "Si la celda ya la viste la pinta según su tipo; si no, oscura. Se redibuja cada 0.08 s."],
        [("viewRadius", "9 m del centro al borde"), ("Res", "128 × 128 pixeles"), ("refresco", "0.08 s")]),
    "Mapa completo (M)": (
        ["Una textura de 1 pixel por celda, sin suavizado, ocupa hasta el 90 % del ancho de la pantalla.",
         "Convierte tu posición a pixel del mapa.",
         "Gira la matriz de IMGUI alrededor de ese punto según hacia dónde miras, dibuja la flecha y restaura la matriz."],
        [("yaw", "atan2 de la dirección de la cámara"), ("refresco", "0.25 s")]),

    # ---------------------------------------------------------------- guardado
    "Qué se guarda": (
        ["Una clase con [Serializable] y campos públicos: JsonUtility la convierte a JSON y de vuelta.",
         "Las notas van en dos listas paralelas (título y texto) porque JsonUtility no guarda diccionarios."],
        [("level", "nivel del checkpoint"), ("oil / sanity", "0 a 1"), ("difficulty", "0 Explorador, 1 Normal, 2 Descenso")]),
    "Guardado seguro": (
        ["Pone la fecha y hora.",
         "Escribe el JSON en save_N.json.tmp.",
         "Borra el archivo viejo y renombra el .tmp al nombre final.",
         "Si algo falla, avisa en la consola sin cerrar el juego."],
        [("slot", "0 a 2 (3 = ATAJOS)"), ("persistentDataPath", "carpeta de datos del usuario que Unity da en cada sistema")]),
    "Checkpoint": (
        ["Arma una partida con el nivel y la dificultad.",
         "Copia el aceite y la cordura actuales y las notas del diario.",
         "La guarda en la ranura activa. Al cargarla, el juego garantiza al menos 35 % de aceite y 60 % de cordura."],
        [("ActiveSlot", "ranura de la partida actual")]),
    "Zonas seguras a mitad de nivel": (
        ["Después de las misiones y antes de los zombis, Populate() decide cuántas zonas seguras lleva cada nivel según la dificultad.",
         "Las reparte a lo largo del camino principal, entre el 25 % y el 82 % del recorrido (la cámara final la pone en la entrada).",
         "Prefiere celdas de suelo con al menos 3 lados abiertos, fuera de la entrada, la salida y las celdas de misión; si no hay, relaja las reglas.",
         "Protege un cuadro de 3×3 alrededor para que ningún zombi aparezca encima y construye el pedestal con su luz."],
        [("CountFor", "Explorador 3 · Normal 2 · Descenso 1 (cámara final: 1)"),
         ("separación", "al menos 4 celdas entre zonas seguras"), ("radius", "1.55 m: al entrar en ese radio se guarda")]),
    "Qué guarda una zona segura": (
        ["Primero guarda la partida normal del nivel (SaveSystem.Checkpoint).",
         "Luego escribe un archivo aparte con la posición exacta, la semilla, el avance de cada objetivo y los objetos del diario.",
         "Lo enlaza con la partida por la fecha (savedAt): si después bajas de nivel, la partida cambia y ese checkpoint ya no aplica.",
         "La luz se vuelve más clara y aparece «Zona segura, progreso guardado»; no vuelve a guardar hasta 6 s después."],
        [("save_N.checkpoint.json", "archivo junto a la partida en persistentDataPath"),
         ("savedAt", "fecha que une el checkpoint con su partida")]),
    "Volver a la zona segura": (
        ["Al continuar, la escena se reconstruye con la misma semilla del checkpoint (ApplyPendingSeed).",
         "LevelDirector aplica la partida normal (te deja en la entrada) y luego llama a Restore().",
         "Restore() te teletransporta al pedestal, devuelve el avance con LevelMissions.Restore() y quita del nivel los objetos que ya habías recogido.",
         "Durante 2.5 s el pedestal ignora al jugador para no guardar otra vez al aparecer."],
        [("SuppressUntil", "2.5 s sin guardar tras aparecer"),
         ("Completed", "Restore lo vuelve a lanzar: rejas y trampilla se abren solas")]),
    "Sonido del agua": (
        ["Cada paso revisa si estás en una celda de agua.",
         "Si es así, toca un paso de vadeo grabado; corriendo, con 50 % de probabilidad, suma un chapoteo.",
         "El ruido que oyen los zombis es 1.6 veces mayor en el agua.",
         "En la galería inundada el ambiente es un goteo de sótano; los Ahogados salen con un chapoteo."],
        [("steps_water", "2 pasos (Yo Frankie!, CC-BY)"), ("splash", "6 chapoteos (qubodup, CC0)"),
         ("ambience_water", "goteo de 20 s (qubodup, CC0)")]),
    "La voz de Scarlett": (
        ["El grupo «breath» de Resources/Audio ahora trae 19 respiraciones con voz femenina.",
         "GameAudio las usa igual que antes: más fuertes con cansancio y poca cordura.",
         "Al morir, DeathSequence toca el grito de Scarlett (grupo «deathcry»); si no existiera, usa el grito sintetizado."],
        [("breath", "19 WAV, tono +6/+7 semitonos sobre Breath Scared"), ("deathcry", "1 WAV")]),

    # ---------------------------------------------------------------- pruebas
    "Una comprobación": (
        ["Busca el atanor y cuenta los 4 ingredientes.",
         "Llena las vasijas y echa primero el azufre: debe reventar y apagar la lámpara.",
         "Espera a que pase el castigo y echa los 4 en orden: debe resolverse.",
         "Check(condición, texto) escribe PASS o FAIL en el log; al final la prueba sale con código 0 o 1."],
        [("Check", "una comprobación"), ("RESULT", "PASS solo si todas pasan")]),
    "Compilar sin abrir Unity": (
        ["Busca el compilador de C# (csc) que trae Unity.",
         "Junta como referencias las DLL de UnityEngine y de los paquetes.",
         "Compila todos los .cs del juego a una DLL temporal y muestra solo los errores."],
        [("-define", "UNITY_EDITOR para compilar también las herramientas"), ("exit", "0 si compila, 1 si hay errores")]),
    "Build": (
        ["Arma las opciones de build con la escena del juego y Windows 64 bits como destino.",
         "Llama a BuildPipeline.BuildPlayer.",
         "Termina con código de salida según el resultado, para usarlo desde la consola."],
        [("destino", "Build/Windows/CatacombsDescent.exe")]),
}
