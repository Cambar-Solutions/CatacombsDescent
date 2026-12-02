"""Builds docs/manual/index.html: the technical manual, one module per system.

Every code block is cut from the real source at build time (by a start
pattern and either brace matching or an end pattern), so the manual never
drifts from the code. Run after changing code or screenshots:
    python tools\\make-manual.py
"""
import html
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.path.join(ROOT, "Assets", "_Game")
OUT = os.path.join(ROOT, "docs", "manual", "index.html")
WARN = []

# --------------------------------------------------------------- source cutting

_index = {}
for base in (GAME, os.path.join(ROOT, "tools")):
    for d, _, files in os.walk(base):
        for f in files:
            if f.endswith((".cs", ".ps1")):
                _index.setdefault(f, os.path.join(d, f))


def rel(path):
    p = os.path.relpath(path, GAME if path.startswith(GAME) else ROOT)
    return p.replace("\\", "/")


def find(name):
    path = _index.get(os.path.basename(name))
    if not path:
        WARN.append(f"no existe {name}")
    return path


class P:
    """A piece of code: from the first line matching `start` to the end of its
    brace block, or up to `end` (exclusive unless incl)."""

    def __init__(self, file, start, end=None, incl=False, after=0, max=30, nth=0):
        self.file, self.start, self.end, self.incl, self.after, self.max, self.nth = file, start, end, incl, after, max, nth

    def cut(self):
        path = find(self.file)
        if not path:
            return None
        lines = open(path, encoding="utf-8-sig").read().split("\n")
        hits = [i for i, l in enumerate(lines) if re.search(self.start, l)]
        if len(hits) <= self.nth:
            WARN.append(f"{self.file}: no encuentro /{self.start}/")
            return None
        i = hits[self.nth]
        if self.end:
            j = next((k for k in range(i + 1, len(lines)) if re.search(self.end, lines[k])), None)
            if j is None:
                WARN.append(f"{self.file}: no encuentro el final /{self.end}/")
                return None
            j = j + (1 if self.incl else 0) + self.after
        else:
            depth, opened, j = 0, False, i
            for k in range(i, len(lines)):
                code = re.sub(r'"(?:\\.|[^"\\])*"|//.*', "", lines[k])
                depth += code.count("{") - code.count("}")
                opened |= "{" in code
                if opened and depth <= 0:
                    j = k + 1
                    break
                if not opened and k > i + 3 and code.strip().endswith(";"):
                    j = k + 1
                    break
            else:
                j = len(lines)
        block = [l.rstrip("\r") for l in lines[i:j]]
        while block and not block[-1].strip():
            block.pop()
        pad = min((len(l) - len(l.lstrip()) for l in block if l.strip()), default=0)
        block = [l[pad:] for l in block]
        cut = len(block) > self.max
        if cut:
            block = block[: self.max]
        return {"file": rel(path), "first": i + 1, "lines": block, "cut": cut,
                "lang": "ps" if path.endswith(".ps1") else "cs"}


# --------------------------------------------------------------- highlighting

CS_KW = set("""abstract as base bool break byte case catch char class const continue default delegate do double
else enum event explicit extern false finally float for foreach get if implicit in int interface internal is
lock long namespace new null object operator out override params private protected public readonly ref return
sealed set short static string struct switch this throw true try typeof uint using var virtual void while yield
async await nameof when value""".split())
PS_KW = set("if else foreach param function return exit switch in".split())
TOKEN = re.compile(r'(?P<com>//[^\n]*|/\*.*?\*/|#[^\n]*)|(?P<str>\$?@?"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\')'
                   r'|(?P<num>\b\d+(?:\.\d+)?f?\b)|(?P<id>\$?[A-Za-z_]\w*)')


def highlight(line, lang):
    out, pos = [], 0
    for m in TOKEN.finditer(line):
        out.append(html.escape(line[pos:m.start()]))
        t = m.group(0)
        kind = m.lastgroup
        if kind == "com" and lang == "cs" and t.startswith("#"):
            kind = "plain"  # C# has no # comments (only #if, handled as plain)
        if kind == "com" and lang == "ps" and t.startswith("//"):
            kind = "plain"
        if kind == "id":
            rest = line[m.end():].lstrip()
            kws = CS_KW if lang == "cs" else PS_KW
            if t in kws or t.lower() in kws and lang == "ps":
                kind = "kw"
            elif rest.startswith("("):
                kind = "fn"
            elif t[0].isupper() and lang == "cs":
                kind = "ty"
            elif t.startswith("$"):
                kind = "ty"
            else:
                kind = "plain"
        cls = {"com": "c", "str": "s", "num": "n", "kw": "k", "fn": "f", "ty": "t"}.get(kind)
        out.append(f'<span class="{cls}">{html.escape(t)}</span>' if cls else html.escape(t))
        pos = m.end()
    out.append(html.escape(line[pos:]))
    return "".join(out)


def code_html(piece):
    c = piece.cut()
    if c is None:
        return ""
    last = c["first"] + len(c["lines"]) - 1
    rows = "".join(f'<span class="l" data-n="{c["first"] + k}">{highlight(l, c["lang"]) or " "}</span>'
                   for k, l in enumerate(c["lines"]))
    if c["cut"]:
        rows += '<span class="l more" data-n="">… sigue en el archivo</span>'
    return (f'<figure class="code"><figcaption><span class="path">{html.escape(c["file"])}</span>'
            f'<span class="lines">líneas {c["first"]}–{last}</span></figcaption>'
            f'<pre><code>{rows}</code></pre></figure>')


# --------------------------------------------------------------- content

def S(title, q, a, *pieces, img=None):
    return {"title": title, "q": q, "a": a, "pieces": pieces, "img": img}


def tree_html(entries):
    """entries: list of (path, comment). Rendered as a folder tree."""
    root = {}
    for path, note in entries:
        node = root
        parts = path.replace("../../", "").split("/")
        for part in parts[:-1]:
            node = node.setdefault(part + "/", {})
        node[parts[-1]] = note
    out = []

    def walk(node, prefix):
        items = list(node.items())
        for k, (name, val) in enumerate(items):
            last = k == len(items) - 1
            branch = "└── " if last else "├── "
            if isinstance(val, dict):
                out.append(f'<span class="tr">{prefix}{branch}<b class="dir">{html.escape(name)}</b></span>')
                walk(val, prefix + ("    " if last else "│   "))
            else:
                note = f'<i>{html.escape(val)}</i>' if val else ""
                out.append(f'<span class="tr">{prefix}{branch}<span class="fi">{html.escape(name)}</span>{note}</span>')

    walk(root, "")
    return '<pre class="tree">' + "".join(out) + "</pre>"


def scaffold():
    """The real folder layout of Assets/_Game/Scripts and Editor, file counts per folder."""
    notes = {
        "Scripts": "código del juego (namespace CatacombsDescent)",
        "Scripts/AI": "zombis, NavMesh, ruido, muerte",
        "Scripts/Characters": "modelos de la Asset Store, poses, animación",
        "Scripts/Generation": "laberintos (C# puro, se prueba sin Unity)",
        "Scripts/Interaction": "todo lo que se usa con E, trampillas, rejas, diario",
        "Scripts/Missions": "objetivos por nivel y sus objetos",
        "Scripts/Scares": "sustos y latido",
        "Scripts/Systems": "juego, menús, guardado, audio, cordura, mapa, jefe",
        "Editor": "herramientas: escena, prefabs, pruebas, capturas, build",
    }
    lines = ['<span class="tr"><b class="dir">Assets/_Game/</b></span>']
    groups = ["Scripts"] + [f"Scripts/{d}" for d in sorted(os.listdir(os.path.join(GAME, "Scripts")))
                            if os.path.isdir(os.path.join(GAME, "Scripts", d))] + ["Editor"]
    for g in groups:
        folder = os.path.join(GAME, *g.split("/"))
        files = sorted(f[:-3] for f in os.listdir(folder) if f.endswith(".cs"))
        if not files:
            continue
        depth = g.count("/")
        indent = "│   " * depth
        name = g.split("/")[-1] + "/"
        lines.append(f'<span class="tr">{indent}├── <b class="dir">{name}</b><i>{html.escape(notes.get(g, ""))}</i></span>')
        sub = "│   " * (depth + 1)
        for k in range(0, len(files), 3):
            chunk = "  ".join(files[k:k + 3])
            lines.append(f'<span class="tr">{sub}<span class="fi">{html.escape(chunk)}</span></span>')
    for extra, note in [("Scenes/", "Catacombs.unity: la única escena"), ("Resources/", "materiales, prefabs de props, audio por grupo"),
                        ("Models/", "FBX CC0 de Poly Haven"), ("Textures/", "texturas PBR: osario real, agua estancada, ladrillo, roca")]:
        lines.append(f'<span class="tr">├── <b class="dir">{extra}</b><i>{note}</i></span>')
    return '<pre class="tree">' + "".join(lines) + "</pre>"


MODULES = [
    {
        "id": "arquitectura", "depth": "−0 m", "title": "Arquitectura y arranque",
        "sum": "Una sola escena casi vacía. Al dar Play, el código genera los 6 niveles y los llena de misiones y zombis.",
        "tree": None,  # the full scaffold
        "specs": [
            S("El director se instala solo",
              "¿Cómo arranca el juego si la escena casi no tiene objetos?",
              "LevelDirector se registra con [RuntimeInitializeOnLoadMethod]: cuando carga la escena, se agrega solo si encuentra el CatacombsBuilder.",
              P("LevelDirector.cs", r"static void Hook\(\)", r"^\s+void Start\(\)")),
            S("Orden de arranque",
              "¿Qué pasa al dar Play?",
              "Start() hornea el NavMesh, crea las misiones de cada nivel, agrega los componentes del jugador, aplica la dificultad y coloca los zombis.",
              P("LevelDirector.cs", r"^\s+void Start\(\)", max=40)),
            S("Máquina de estados del juego",
              "¿Cómo funciona la pausa?",
              "GameManager es un singleton con estados (menú, jugando, pausa, game over, victoria). Cada cambio ajusta Time.timeScale y el cursor y avisa con un evento.",
              P("GameManager.cs", r"void SetState\(GameState next\)"),
              P("GameManager.cs", r"static void ApplySideEffects")),
        ],
    },
    {
        "id": "mapa", "depth": "−12 m", "title": "El mapa: laberintos",
        "sum": "Cada nivel es una cuadrícula de celdas de 2 m. Un backtracker recursivo talla el laberinto y luego se divide en zonas con rejas.",
        "tree": [("Scripts/Generation/MazeCarver.cs", "talla, rejas, zonas, nichos"),
                 ("Scripts/Generation/LevelGenerator.cs", "opciones por nivel"),
                 ("Scripts/Generation/GridMap.cs", "la cuadrícula y el tipo de celda"),
                 ("Scripts/Generation/RngXorShift.cs", "aleatorio con semilla"),
                 ("../../tools/gencheck.ps1", "valida 300 laberintos sin Unity")],
        "specs": [
            S("La celda", "¿De qué está hecho el mapa?",
              "Una cuadrícula (GridMap) donde cada celda es un valor del enum Cell. El suelo que pisas sale de aquí.",
              P("GridMap.cs", r"public enum Cell")),
            S("Tallar: backtracker recursivo", "¿Qué algoritmo genera el laberinto?",
              "DFS con pila: avanza a un vecino sin visitar rompiendo la pared; si no hay, regresa. Da un laberinto perfecto (un solo camino entre dos puntos).",
              P("MazeCarver.cs", r"// --- 1\. Perfect maze", r"// --- 2\.", max=40), img="map_UpperCatacombs.png"),
            S("La salida más lejana", "¿Dónde queda la salida?",
              "En la celda con mayor distancia BFS desde la entrada, para que el recorrido sea largo.",
              P("MazeCarver.cs", r"// --- 2\. Entrance", r"// --- 3\."),
              P("MazeCarver.cs", r"static int\[,\] Bfs\(")),
            S("Rejas que no se rodean", "¿Por qué no se puede rodear una reja?",
              "Se ponen sobre el camino principal de un laberinto perfecto: cada celda ahí es un punto de corte que separa el mapa en dos.",
              P("MazeCarver.cs", r"// --- 3\. Gates", r"// Order gates")),
            S("Zonas con flood fill", "¿Cómo sabe el juego qué hay detrás de cada reja?",
              "Un relleno por inundación desde cada lado que se detiene en las rejas y etiqueta cada celda con su zona.",
              P("MazeCarver.cs", r"static void Flood\(")),
            S("Nichos para esconderse", "¿De dónde salen los nichos?",
              "Algunos callejones sin salida se vuelven celdas de gateo (techo de 1.1 m). Siempre se dejan 8 callejones libres para las misiones.",
              P("MazeCarver.cs", r"// --- 6\. Niches", r"r\.Niches\.Add\(c\);", incl=True, after=1), img="niche.jpg"),
            S("Semilla del mapa", "¿El mapa es siempre el mismo?",
              "No: cada partida nueva elige una semilla aleatoria y todo el laberinto sale de ella. Se guarda en la partida, así Continuar rehace el mismo mapa. En Nueva partida se puede fijar en 1337.",
              P("GameSettings.cs", r"public static bool RandomMap", r"public static int NewRunSeed\(\)", incl=True),
              P("CatacombsBuilder.cs", r"if \(SaveSystem\.Pending != null && SaveSystem\.Pending\.seed != 0\)", r"CheckpointSystem\.ApplyPendingSeed\(this\);", incl=True)),
            S("Opciones por nivel", "¿Por qué cada nivel se siente distinto?",
              "Cada zona del GDD tiene su MazeOptions: tamaño, rejas, qué tan rectos son los pasillos, bucles, salas, nichos y agua.",
              P("LevelGenerator.cs", r"case ZoneKind\.UpperCatacombs:", r"default: // InfernalLevels", incl=True, after=1)),
        ],
    },
    {
        "id": "mundo", "depth": "−24 m", "title": "El mundo: suelo, muros y luz",
        "sum": "Lo que pisas no es un modelo 3D: el código arma mallas celda por celda a partir de la cuadrícula y les pone material por zona.",
        "tree": [("Scripts/CatacombsBuilder.cs", "mallas de suelo, muros, techo, agua y pozos"),
                 ("Editor/CatacombsSceneGenerator.cs", "materiales, niebla, lámpara"),
                 ("Scripts/Systems/WaterSurface.cs", "mueve las capas del agua"),
                 ("Scripts/Systems/DarknessEnforcer.cs", "luz ambiente siempre negra"),
                 ("Textures/", "PavingStones131, castle_brick_01, Rock030, CatacombWall001, SlimyWater")],
        "specs": [
            S("Suelo y techo por celda", "¿Cómo está hecho el suelo?",
              "Un cuadrado (quad) por cada celda caminable. Las celdas de agua bajan 45 cm y el techo de gateo queda a 1.1 m.",
              P("CatacombsBuilder.cs", r"void BuildLevelMesh\(", r"// Flooded cell", max=34), img="level0_UpperCatacombs.jpg"),
            S("Muros donde hay roca", "¿Cómo se generan las paredes?",
              "Por cada borde entre una celda caminable y una de roca se agrega un muro vertical. Sobresale arriba y abajo para que no se filtre luz.",
              P("CatacombsBuilder.cs", r"// Walls where a neighbour", r"Face\(x \+ 1, y", incl=True)),
            S("Material por zona", "¿Qué textura llevan las paredes?",
              "Osario real (Catacomb Wall 001: cráneos y huesos con relieve parallax) en los niveles 1 y 3, ladrillo (castle_brick_01) en 2 y 4, roca (Rock030) en 5 y 6. Una malla por pieza con MeshCollider.",
              P("CatacombsBuilder.cs", r"bool infernal = level\.Zone", r'CreatePiece\(parent, "Water"', incl=True),
              P("CatacombsBuilder.cs", r"void CreatePiece\(")),
            S("Agua estancada", "¿Cómo está hecha el agua?",
              "Un cuadrado plano por celda inundada con la textura Slimy Water (agua turbia con restos) y un segundo mapa de normales de ondas. WaterSurface mueve las dos capas en direcciones distintas para que el reflejo de la lámpara tiemble.",
              P("WaterSurface.cs", r"void Update\(\)"), img="water.jpg"),
            S("Irregular sin grietas", "¿Por qué el suelo no es plano?",
              "Cada esquina de la cuadrícula se mueve unos centímetros con value noise. Las celdas vecinas comparten esquina, así no quedan huecos.",
              P("CatacombsBuilder.cs", r"static float CornerNoise\(")),
            S("Oscuridad total", "¿Por qué está tan oscuro?",
              "Sin cielo y con luz ambiente negra: solo ilumina la lámpara (spot de 68°, 22 m, sombras suaves), las velas y algunos brillos.",
              P("CatacombsSceneGenerator.cs", r"RenderSettings\.skybox = null", r"RenderSettings\.fogColor", incl=True),
              P("CatacombsSceneGenerator.cs", r"var torchGo = new GameObject", r"torch\.shadows", incl=True)),
        ],
    },
    {
        "id": "props", "depth": "−36 m", "title": "Decoración y props",
        "sum": "Modelos CC0 convertidos a prefabs y repartidos con una semilla: candelabros, rocas, cajas y barriles de aceite.",
        "tree": [("Scripts/PropScatterer.cs", "reparte los props por zona"),
                 ("Scripts/OilBarrel.cs", "barril que rellena la lámpara"),
                 ("Scripts/Systems/CandleFlicker.cs", "parpadeo de velas"),
                 ("Editor/PropLibraryBuilder.cs", "FBX a prefab con material URP"),
                 ("Models/", "wine_barrel_01, brass_candleholders, rock_07, wooden_crate_01, ceramic_pot"),
                 ("Resources/Props/", "los prefabs generados")],
        "specs": [
            S("Densidad por zona", "¿Por qué hay más velas en un nivel que en otro?",
              "Cada zona tiene su paleta: cajas, velas, columnas y escombro por cada 100 celdas.",
              P("PropScatterer.cs", r"public static Palette PaletteFor", max=16)),
            S("Pegado al muro", "¿Los props no bloquean el paso?",
              "Cajas y barriles buscan una celda con roca al lado, se pegan a ese muro y la marcan como ocupada: siempre queda 1.3 m libre.",
              P("PropScatterer.cs", r"static bool TryWallSpot\(")),
            S("Prefab desde Resources", "¿Cómo se cargan los modelos en tiempo de ejecución?",
              "Resources.Load busca el prefab; si falta, cada spawner usa una figura primitiva de respaldo.",
              P("PropScatterer.cs", r"static GameObject Prop\(")),
            S("FBX a prefab", "¿Cómo se importaron los modelos de Poly Haven?",
              "Una herramienta del editor instancia el FBX, le pone material URP con sus texturas, lo escala a su altura real y lo guarda como prefab.",
              P("PropLibraryBuilder.cs", r"foreach \(var \(name, height\) in Models\)")),
            S("Barril de aceite", "¿Cómo recupero aceite?",
              "OilBarrel hereda de Interactable: con E rellena media lámpara, tiene 2 usos y hace ruido que atrae zombis.",
              P("OilBarrel.cs", r"public override string Prompt", r"public override void Interact"),
              P("OilBarrel.cs", r"public override void Interact"), img="p_barrel.jpg"),
            S("Vela que parpadea", "¿Cómo parpadean las velas?",
              "Ruido Perlin sobre el tiempo cambia juntas la intensidad de la luz y la altura de la llama, con corrientes de aire ocasionales.",
              P("CandleFlicker.cs", r"void Update\(\)")),
        ],
    },
    {
        "id": "jugador", "depth": "−48 m", "title": "El jugador y sus recursos",
        "sum": "Movimiento en primera persona con CharacterController y tres recursos con límite: aceite, cordura y aliento.",
        "tree": [("Scripts/CreativePlayer.cs", "moverse, mirar, saltar, lámpara (F)"),
                 ("Scripts/Systems/CrouchHide.cs", "agacharse, gatear, esconderse"),
                 ("Scripts/OilLamp.cs", "consumo de aceite"),
                 ("Scripts/Systems/SanitySystem.cs", "cordura"),
                 ("Scripts/Systems/SanityEffects.cs", "efectos URP de la cordura"),
                 ("Scripts/Systems/Stamina.cs", "aliento al correr")],
        "specs": [
            S("Movimiento", "¿Para qué sirve Time.deltaTime?",
              "El CharacterController se mueve con Move(velocidad × deltaTime), así va igual a 30 o 144 FPS. La gravedad se acumula en _vSpeed.",
              P("CreativePlayer.cs", r"^\s+void Move\(\)", max=34)),
            S("Aceite", "¿Cuánto dura la lámpara?",
              "Un tanque baja a 1/300 por segundo (unos 5 minutos). A 0 la lámpara se apaga.",
              P("OilLamp.cs", r"void Update\(\)", max=8)),
            S("Cordura", "¿Cómo baja la cordura?",
              "Cada frame baja en la oscuridad y sube con luz; Mathf.Clamp01 la mantiene entre 0 y 1. A 0 es game over.",
              P("SanitySystem.cs", r"void Update\(\)")),
            S("La cordura se ve en pantalla", "¿Cómo se distorsiona la imagen?",
              "Un Volume global de URP: viñeta, aberración cromática, grano, distorsión y saturación suben con k² para que al final sea brutal.",
              P("SanityEffects.cs", r"void Apply\(float k\)", max=16)),
            S("Aliento", "¿Por qué no puedo correr siempre?",
              "Correr gasta aliento; agotado, no puedes volver a correr hasta recuperar el 35 %.",
              P("Stamina.cs", r"void Update\(\)", max=20)),
        ],
    },
    {
        "id": "misiones", "depth": "−60 m", "title": "Misiones y puzzles",
        "sum": "Cada nivel tiene objetivos. Cumplirlos abre rejas y al final la trampilla. Todo lo que se usa con E hereda de Interactable.",
        "tree": [("Scripts/Interaction/Interactable.cs", "clase base de todo lo que se usa con E"),
                 ("Scripts/Interaction/PlayerInteractor.cs", "raycast desde la cámara"),
                 ("Scripts/Missions/Missions.cs", "objetivos por nivel"),
                 ("Scripts/Missions/MissionDirector.cs", "qué pide cada nivel"),
                 ("Scripts/Missions/MissionItem.cs", "objetos que se recogen"),
                 ("Scripts/Missions/Valve.cs", "nivel 4"), ("Scripts/Missions/Telephone.cs", "nivel 5"),
                 ("Scripts/Interaction/Athanor.cs", "puzzle del nivel 2"),
                 ("Scripts/Interaction/IronGate.cs", "rejas"), ("Scripts/Interaction/DescentHatch.cs", "trampillas")],
        "specs": [
            S("Interactable", "¿Cómo se agregan objetos usables?",
              "Herencia: cada objeto hereda de Interactable y define Prompt e Interact(). El jugador no necesita conocer cada tipo.",
              P("Interactable.cs", r"public abstract class Interactable")),
            S("Qué estás mirando", "¿Cómo sabe el juego qué objeto usas?",
              "Un SphereCast/Raycast desde la cámara; el primer Interactable que toque se vuelve el foco y E llama a Interact().",
              P("PlayerInteractor.cs", r"void Update\(\)")),
            S("Objetivos", "¿Cómo se lleva el progreso?",
              "Cada nivel tiene una lista ordenada de Objective. Progress() suma y, al completar, lanza el evento Completed.",
              P("Missions.cs", r"public Objective Add\("),
              P("Missions.cs", r"public void Progress\(")),
            S("Misión del nivel 1", "¿Cómo se arma una misión?",
              "Se agregan objetivos, se conecta cada uno con su reja y se colocan los objetos en callejones de la zona correcta.",
              P("MissionDirector.cs", r"static void Upper\(Ctx c\)")),
            S("Rejas que se abren", "¿Cómo se abre una reja al cumplir algo?",
              "OpenGateWhenDone se suscribe a Completed; IronGate.Open() la sube y quita su NavMeshObstacle para que los zombis también pasen.",
              P("MissionDirector.cs", r"public void OpenGateWhenDone"),
              P("IronGate.cs", r"public void Open\(", max=16), img="gate.jpg"),
            S("El atanor (nivel 2)", "¿Cómo funciona el puzzle?",
              "Hay que echar los ingredientes en el orden de la Gran Obra: negro, blanco, amarillo, rojo. Next guarda la etapa esperada; fallar revienta el horno.",
              P("Athanor.cs", r"public void Pour\("),
              P("Athanor.cs", r"void Burst\(\)", max=16), img="m_athanor_lit.jpg"),
            S("Derrumbe del nivel 3", "¿Qué tan rápido cae el techo?",
              "Empieza a 0.45 celdas/s y acelera con cada celda hasta 0.72, más rápido que gatear (0.56): solo escapas gateando con Shift. Unas piedras caen 2 celdas por delante como aviso.",
              P("CollapseChase.cs", r"public static float DifficultyFactor", r"Mathf\.Min\(maxCellsPerSecond", incl=True)),
            S("Bajar de nivel", "¿Cómo se pasa al siguiente nivel?",
              "Una corrutina funde a negro, teletransporta al jugador a la entrada de abajo, guarda el checkpoint y vuelve a mostrar la imagen.",
              P("DescentHatch.cs", r"static IEnumerator Descend\(")),
        ],
    },
    {
        "id": "zombis", "depth": "−72 m", "title": "Inteligencia de los zombis",
        "sum": "Máquina de estados sobre un NavMeshAgent: patrullan, oyen, ven, persiguen y buscan. 20 zombis en dificultad Normal.",
        "tree": [("Scripts/AI/Zombie.cs", "estados, vista, oído, voz"),
                 ("Scripts/AI/ZombieDirector.cs", "cuántos y dónde"),
                 ("Scripts/AI/NavMeshBaker.cs", "NavMesh en tiempo de ejecución"),
                 ("Scripts/AI/Noise.cs", "evento de ruido"),
                 ("Scripts/AI/DeathSequence.cs", "cámara de muerte"),
                 ("Scripts/Characters/CharacterLibrary.cs", "instancia los modelos")],
        "specs": [
            S("Máquina de estados", "¿Cómo deciden qué hacer?",
              "Cada 0.15 s revisan si te ven y ejecutan la regla de su estado: Patrulla, Investiga, Persigue, Busca, Dormido o Aturdido.",
              P("Zombie.cs", r"switch \(Current\)", max=34), img="errante.jpg"),
            S("Vista", "¿Cómo te ve un zombi?",
              "Cono de visión más línea de vista (Physics.Linecast). Alcance: 14 m con lámpara, 5 m a oscuras, 1.5 m agachado; en un nicho, nada.",
              P("Zombie.cs", r"bool CanSeePlayer\(\)")),
            S("Oído", "¿Cómo te oyen?",
              "Noise es un evento estático. Correr, chapotear, abrir rejas o usar un barril llaman a Noise.Emit; los zombis en el radio van a investigar.",
              P("Noise.cs", r"public static class Noise"),
              P("Zombie.cs", r"void OnNoise\(")),
            S("NavMesh en tiempo de ejecución", "¿Por qué no atraviesan paredes?",
              "Se hornea un NavMesh sobre los colliders del nivel al iniciar, porque los niveles no existen en el editor. El agente mide 1.6 m: no cabe en nichos.",
              P("NavMeshBaker.cs", r"public static void Bake\(")),
            S("Cuántos y dónde", "¿Cuántos zombis hay?",
              "Según nivel, zona y dificultad (extra = −1, 0 o +1). La primera zona del nivel 1 queda libre como tutorial.",
              P("ZombieDirector.cs", r"int extra =", r"// NarrowPassage")),
            S("Siempre visibles", "¿Por qué antes se oían pero no se veían?",
              "Unity ocultaba el modelo con la caja de su pose inicial, que quedaba mal al reescalarlo. updateWhenOffscreen lo corrige.",
              P("CharacterLibrary.cs", r"// Normalise height", r"return go\.AddComponent", incl=True)),
        ],
    },
    {
        "id": "sustos", "depth": "−84 m", "title": "Sustos y tensión",
        "sum": "Un director reparte sustos con ritmo y un latido sube cuando un zombi se acerca.",
        "tree": [("Scripts/Scares/ScareDirector.cs", "cuándo y qué susto"),
                 ("Scripts/Scares/TensionFx.cs", "latido y visión cerrada"),
                 ("Scripts/Systems/HangedOne.cs", "los Colgados"),
                 ("Scripts/Systems/ReflectionBoss.cs", "El Reflejo, jefe final")],
        "specs": [
            S("Ritmo de los sustos", "¿Cada cuánto hay un susto?",
              "Espera aleatoria (más corta en niveles profundos), nunca repite el último y no interrumpe una persecución.",
              P("ScareDirector.cs", r"void Update\(\)"), img="scare_face.jpg"),
            S("Cada susto revisa el lugar", "¿Cómo evitan que un susto salga dentro de una pared?",
              "Play() comprueba que el sitio sirva (por ejemplo, 5 m libres delante) y lanza una corrutina con la secuencia.",
              P("ScareDirector.cs", r"public bool Play\(ScareKind kind", max=26)),
            S("Latido", "¿Cómo sabe el jugador que viene un zombi?",
              "TensionFx mide la distancia al zombi más cercano del nivel y sube el volumen del latido y la viñeta.",
              P("TensionFx.cs", r"void Update\(\)", max=24)),
        ],
    },
    {
        "id": "sonido", "depth": "−96 m", "title": "Sonido",
        "sum": "Audio 3D: cada sonido sale de donde está. Grabaciones por grupo y sonidos sintetizados de respaldo.",
        "tree": [("Scripts/Systems/SoundBank.cs", "carga los grupos de Resources/Audio"),
                 ("Scripts/Systems/GameAudio.cs", "pasos, respiración, ambiente, sustos"),
                 ("Resources/Audio/", "steps_stone, steps_dust, zombie, monster, breath, drip, ambience_cave, ambience_hell, gate, bonecrack, laugh"),
                 ("../../tools/fetch-sounds.ps1", "descarga y créditos")],
        "specs": [
            S("Grupos de sonido", "¿Cómo se eligen los sonidos?",
              "Cada carpeta de Resources/Audio es un grupo; Pick elige un clip al azar para que no suene repetido y PlayAt lo toca en 3D.",
              P("SoundBank.cs", r"public static AudioClip\[\] Get\("),
              P("SoundBank.cs", r"public static bool PlayAt\(")),
            S("Sonido del agua", "¿Cómo suena caminar en el agua?",
              "Con pasos grabados de vadeo; al correr se suma un chapoteo. La galería inundada tiene su propio ambiente de goteo y los Ahogados salen del agua con un chapoteo.",
              P("GameAudio.cs", r"if \(water\)", r"else", max=14)),
            S("La voz de Scarlett", "¿De quién es la respiración que se oye?",
              "De Scarlett: 19 respiraciones y un grito de muerte femeninos, hechos por el equipo subiendo el tono (+6 y +7 semitonos) de las grabaciones originales. Al morir suena su grito y, si faltara, el sintetizado.",
              P("DeathSequence.cs", r"// Scarlett's own cry", r"GameAudio\.Scream\(1f\);", incl=True)),
            S("Voz de los zombis", "¿Por qué gimen más cuando te persiguen?",
              "Gemidos en ráfagas: cada 4–9 s patrullando y cada 1.2–2.5 s cazando, a veces con un grito de monstruo.",
              P("Zombie.cs", r"void Voice\(bool on\)")),
            S("Sonido detrás del muro", "¿Por qué un zombi detrás de la pared suena apagado?",
              "Un rayo del zombi a la cámara: si choca con roca, un AudioLowPassFilter corta a 900 Hz y baja el volumen.",
              P("Zombie.cs", r"void Occlude\(\)")),
        ],
    },
    {
        "id": "interfaz", "depth": "−108 m", "title": "Menús, HUD y mapa",
        "sum": "Menús y HUD en IMGUI (OnGUI). El minimapa y el mapa completo se pintan en una textura, sin cámara extra.",
        "tree": [("Scripts/Systems/GameUI.cs", "menús, ATAJOS, pausa"),
                 ("Scripts/Systems/Minimap.cs", "minimapa circular y mapa completo (M)"),
                 ("Scripts/Missions/ObjectiveHud.cs", "objetivo actual"),
                 ("Scripts/Interaction/HudMessage.cs", "mensajes y fundidos")],
        "specs": [
            S("Menú principal", "¿Qué opciones tiene el menú?",
              "Nueva partida, continuar, ATAJOS, opciones y salir. IMGUI dibuja y detecta el clic en la misma línea.",
              P("GameUI.cs", r"case MenuPage\.Main:", r"case MenuPage\.Options:")),
            S("ATAJOS", "¿Cómo saltamos niveles en la demo?",
              "Empieza en cualquier nivel usando una ranura oculta; en pausa, SALTAR NIVEL completa el nivel y baja con la trampilla.",
              P("GameUI.cs", r"static void StartAtLevel\("),
              P("GameUI.cs", r"static void SkipLevel\(")),
            S("Lo explorado", "¿Cómo sabe el mapa qué recorriste?",
              "Cada frame se marcan como vistas las celdas alrededor del jugador en un arreglo bool del tamaño del nivel.",
              P("Minimap.cs", r"var here = _builder\.WorldToCell", r"_seen\[\(here\.y", incl=True)),
            S("Minimapa que gira", "¿Cómo gira el minimapa?",
              "Cada pixel del círculo se rota con el vector hacia donde miras y se busca su celda: tu dirección siempre queda arriba.",
              P("Minimap.cs", r"void Redraw\(GridMap map\)", max=32)),
            S("Mapa completo (M)", "¿Cómo se dibuja la flecha del jugador?",
              "Se gira la matriz de IMGUI alrededor de tu posición en el mapa y se dibuja la flecha con tu orientación.",
              P("Minimap.cs", r"// Where you are", r"GUI\.matrix = keep;", incl=True)),
        ],
    },
    {
        "id": "guardado", "depth": "−120 m", "title": "Guardado y dificultad",
        "sum": "Tres ranuras en JSON, un checkpoint al llegar a cada nivel y zonas seguras a mitad de nivel según la dificultad.",
        "tree": [("Scripts/Systems/SaveSystem.cs", "ranuras y checkpoint"),
                 ("Scripts/Systems/CheckpointSystem.cs", "zonas seguras: dónde, guardar, restaurar"),
                 ("Scripts/Systems/CheckpointMarker.cs", "el pedestal que guarda al pasar"),
                 ("Scripts/Systems/CheckpointRecord.cs", "lo que se escribe en save_N.checkpoint.json"),
                 ("Scripts/Systems/GameSettings.cs", "dificultad y opciones"),
                 ("Scripts/Interaction/LevelDirector.cs", "aplica la partida al cargar")],
        "specs": [
            S("Qué se guarda", "¿Qué guarda una partida?",
              "Nivel, aceite, cordura, dificultad y notas, en una clase [Serializable] que JsonUtility convierte a JSON.",
              P("SaveSystem.cs", r"public sealed class SaveData")),
            S("Guardado seguro", "¿Y si el juego se cierra mientras guarda?",
              "Se escribe a un .tmp y luego se renombra: nunca queda un archivo a medias.",
              P("SaveSystem.cs", r"public static void Save\(int slot")),
            S("Checkpoint", "¿Cuándo se guarda?",
              "Al llegar a la entrada de cada nivel (DescentHatch llama a Checkpoint).",
              P("SaveSystem.cs", r"public static void Checkpoint\(")),
            S("Zonas seguras a mitad de nivel", "¿Hay checkpoints dentro de un nivel?",
              "Sí: pedestales con una esfera de luz repartidos por el camino. Explorador tiene 3 por nivel, Normal 2 y Descenso 1; la cámara final, 1. Pasar por uno guarda.",
              P("CheckpointSystem.cs", r"public static int CountFor\("),
              P("CheckpointSystem.cs", r"public static void Populate\("), img="p_checkpoint.jpg"),
            S("Qué guarda una zona segura", "¿Qué se recupera al morir?",
              "La posición exacta, la semilla del nivel, el avance de cada objetivo y los objetos del diario, en un archivo aparte (save_N.checkpoint.json).",
              P("CheckpointSystem.cs", r"public static void SaveAt\(", max=34)),
            S("Volver a la zona segura", "¿Cómo te devuelve al checkpoint?",
              "Tras cargar la partida normal, Restore() te pone en el pedestal y LevelMissions.Restore() devuelve el avance: las rejas y la trampilla se vuelven a abrir solas.",
              P("CheckpointSystem.cs", r"public static void Restore\("),
              P("Missions.cs", r"public void Restore\(int\[\] have\)")),
        ],
    },
    {
        "id": "pruebas", "depth": "−132 m", "title": "Pruebas y build",
        "sum": "Una prueba de humo juega sola en Play mode y revisa más de 95 cosas; todo se compila y empaqueta desde la consola.",
        "tree": [("Editor/MvpSmokeTest.cs", "la prueba de humo"),
                 ("Editor/ScreenshotTour.cs", "capturas automáticas"),
                 ("Editor/GameBuilder.cs", "build de Windows"),
                 ("../../tools/unity.ps1", "check, scene, smoke, shots, method"),
                 ("../../tools/gencheck.ps1", "valida laberintos")],
        "specs": [
            S("Una comprobación", "¿Cómo demuestran que funciona?",
              "La prueba entra en Play mode sin ventana, hace lo que haría el jugador y marca PASS o FAIL. Ejemplo: el puzzle del atanor.",
              P("MvpSmokeTest.cs", r"var athanor = Object\.FindAnyObjectByType<Athanor>", r'Flamel hatch still waits', incl=True, after=1)),
            S("Compilar sin abrir Unity", "¿Cómo revisan errores rápido?",
              "tools\\unity.ps1 check compila todos los scripts con Roslyn (el compilador de C#) en segundos.",
              P("unity.ps1", r"if \(\$Task -eq 'check'\)", max=24)),
            S("Build", "¿Cómo se genera el .exe?",
              "GameBuilder.BuildWindows llama a BuildPipeline con la escena y produce Build\\Windows\\CatacombsDescent.exe.",
              P("GameBuilder.cs", r"public static void BuildWindows\(", max=24)),
        ],
    },
]

ASSETS = [
    ("Texturas de ladrillo, tela y yeso", "Poly Haven", "CC0"),
    ("Texturas de suelo y roca", "ambientCG", "CC0"),
    ("Pared de osario (cráneos y huesos)", "Catacomb Wall 001, 3dtextures.me", "CC0"),
    ("Agua estancada y ondas", "Slimy Water y Lake, Benkyou Studio (OpenGameArt)", "CC-BY 3.0"),
    ("Pasos en agua", "Water Step Splashes, Yo Frankie! (OpenGameArt)", "CC-BY 3.0"),
    ("Chapoteos y goteo", "qubodup (OpenGameArt)", "CC0"),
    ("Voz de Scarlett", "el equipo, sobre Breath Scared (Little Robot Sound Factory)", "CC-BY 3.0, derivada"),
    ("Barril, candelabros, rocas, cajas, vasijas", "Poly Haven", "CC0"),
    ("Zombis con animaciones", "Unity Asset Store (gratis; no se suben al repo público)", "EULA Asset Store"),
    ("Efectos de terror", "Little Robot Sound Factory, OpenGameArt", "CC-BY 3.0"),
    ("Pasos", "Fantozzi, OpenGameArt", "CC0"),
]

# --------------------------------------------------------------- page

import sys as _sys
_sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from manual_how import HOW

CSS = open(os.path.join(os.path.dirname(__file__), "manual.css"), encoding="utf-8").read()


def how_html(title):
    entry = HOW.get(title)
    if not entry:
        WARN.append(f"sin «cómo funciona»: {title}")
        return ""
    steps, params = entry
    ol = "".join(f"<li>{html.escape(x)}</li>" for x in steps)
    rows = "".join(f'<tr><td><span class="path">{html.escape(n)}</span></td><td>{html.escape(v)}</td></tr>' for n, v in params)
    table = (f'<h4>Parámetros y con base en qué trabaja</h4><table class="files params"><tbody>{rows}</tbody></table>' if rows else "")
    return (f'<details class="fold how"><summary>Cómo funciona</summary><div class="fold-body">'
            f'<ol class="steps">{ol}</ol>{table}</div></details>')


def spec_html(mid, k, s):
    pieces = "".join(code_html(p) for p in s["pieces"])
    first = s["pieces"][0].cut() if s["pieces"] else None
    where = f' <span class="path">{html.escape(first["file"].split("/")[-1])}</span>' if first else ""
    code = (f'<details class="fold src"><summary>Ver código{where}</summary><div class="fold-body">{pieces}</div></details>'
            if pieces else "")
    img = (f'<img class="shot" src="img/{s["img"]}" alt="{html.escape(s["title"])}" loading="lazy">' if s["img"] else "")
    return (f'<article class="spec" id="{mid}-{k + 1}">'
            f'<h3>{html.escape(s["title"])}</h3>'
            f'<p class="q">{html.escape(s["q"])}</p>'
            f'<p class="a">{html.escape(s["a"])}</p>'
            f'{img}{how_html(s["title"])}{code}</article>')


def module_html(m):
    specs = "".join(spec_html(m["id"], k, s) for k, s in enumerate(m["specs"]))
    index = "".join(f'<li><a href="#{m["id"]}-{k + 1}">{html.escape(s["title"])}</a></li>' for k, s in enumerate(m["specs"]))
    tree = scaffold() if m["tree"] is None else tree_html(m["tree"])
    return (f'<section class="module" id="{m["id"]}" data-title="{html.escape(m["title"])}">'
            f'<header><span class="depth">{m["depth"]}</span><h2>{html.escape(m["title"])}</h2>'
            f'<p class="lede">{html.escape(m["sum"])}</p></header>'
            f'<div class="overview"><div><h4>Archivos</h4>{tree}</div>'
            f'<div><h4>En este módulo</h4><ol class="toc">{index}</ol></div></div>'
            f'{specs}</section>')


def assets_html():
    rows = "".join(f"<tr><td>{html.escape(a)}</td><td>{html.escape(b)}</td><td>{html.escape(c)}</td></tr>" for a, b, c in ASSETS)
    return ('<section class="module" id="assets" data-title="Assets y licencias">'
            '<header><span class="depth">−144 m</span><h2>Assets y licencias</h2>'
            '<p class="lede">Lo que no se hizo por código, de dónde salió y con qué permiso se usa. Créditos completos en CREDITS.md.</p></header>'
            '<article class="spec" id="assets-1"><h3>Fuentes</h3><p class="q">¿Tienen permiso para usar estos recursos?</p>'
            '<p class="a">Sí: casi todo es CC0 (dominio público); los efectos de sonido son CC-BY y se acreditan; los zombis vienen gratis de la Asset Store y solo van dentro del ejecutable.</p>'
            f'<table class="files"><thead><tr><th>Asset</th><th>Fuente</th><th>Licencia</th></tr></thead><tbody>{rows}</tbody></table></article>'
            '</section>')


# --------------------------------------------------------------- pages

import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from manual_context import CONTEXT

JS = open(os.path.join(os.path.dirname(__file__), "manual.js"), encoding="utf-8").read()
FONTS = ('<link rel="preconnect" href="https://fonts.googleapis.com">'
         '<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>'
         '<link href="https://fonts.googleapis.com/css2?family=Atkinson+Hyperlegible:ital,wght@0,400;0,700;1,400'
         '&family=IM+Fell+English:ital@0;1&family=JetBrains+Mono:wght@400;600&display=swap" rel="stylesheet">')
TABS = [("index.html", "Código"), ("contexto.html", "Contexto del juego")]


def ctx_card(mid, k, c):
    img = f'<img class="shot" src="img/{c["img"]}" alt="{html.escape(c["title"])}" loading="lazy">' if c["img"] else ""
    return (f'<article class="spec" id="{mid}-{k + 1}"><h3>{html.escape(c["title"])}</h3>'
            f'<p class="q">{html.escape(c["q"])}</p><p class="a">{html.escape(c["a"])}</p>{c["body"]}{img}</article>')


def ctx_module(m):
    cards = "".join(ctx_card(m["id"], k, c) for k, c in enumerate(m["cards"]))
    return (f'<section class="module" id="{m["id"]}" data-title="{html.escape(m["title"])}">'
            f'<header><span class="depth">{m["depth"]}</span><h2>{html.escape(m["title"])}</h2>'
            f'<p class="lede">{html.escape(m["sum"])}</p></header>{cards}</section>')


def page(filename, title, kicker, intro, how, body, placeholder=None, quick=()):
    tabs = "".join(f'<a href="{href}"{" aria-current=\"page\"" if href == filename else ""}>{label}</a>' for href, label in TABS)
    search = (f'<label class="search"><span>Buscar</span><input type="search" class="q-input" '
              f'placeholder="{placeholder}" autocomplete="off"></label>') if placeholder else ""
    floating = f"""<button class="fab" type="button" aria-label="Buscar" aria-controls="sheet" aria-expanded="false">
  <svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5" fill="none" stroke="currentColor" stroke-width="2.4"/><path d="M15.5 15.5 21 21" stroke="currentColor" stroke-width="2.4" stroke-linecap="round"/></svg>
  <span class="fab-q" hidden></span>
</button>
<div class="sheet" id="sheet" role="dialog" aria-label="Buscar en el manual" hidden>
  <div class="sheet-head">
    <input type="search" class="q-input" placeholder="{placeholder}" autocomplete="off" enterkeyhint="search" aria-label="Buscar">
    <button type="button" class="sheet-close" aria-label="Cerrar">Cerrar</button>
  </div>
  <p class="sheet-label">Búsquedas rápidas</p>
  <div class="chips">{"".join(f'<button type="button" class="chip" data-q="{html.escape(q)}">{html.escape(q)}</button>' for q in quick)}</div>
  <div class="sheet-actions">
    <button type="button" class="sheet-clear">Limpiar</button>
    <button type="button" class="sheet-go">Ver resultados</button>
  </div>
</div>
""" if placeholder else ""
    doc = f"""<!doctype html>
<html lang="es">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{html.escape(kicker)}: As Above, So Below: Descenso</title>
<meta name="description" content="{html.escape(intro)}">
{FONTS}
<style>{CSS}</style>
</head>
<body>
<nav class="tabs" aria-label="Secciones del manual">{tabs}</nav>
<header class="hero">
  <div>
    <h1>{html.escape(title)} <i>{html.escape(kicker)}</i></h1>
    <p>{intro}</p>
    <p class="how">{how}</p>
  </div>
</header>
<div class="layout">
  <nav class="gauge" aria-label="Módulos">{search}<div class="rail"><span class="fill" aria-hidden="true"></span><ol id="gauge"></ol></div></nav>
  <main>
    <details class="mobile-nav" id="mnav">
      <summary><span>Módulos</span><span class="cur" id="mcur"></span></summary>
      <ol id="mlist"></ol><div class="bar" aria-hidden="true"></div>
    </details>
    <p class="empty" id="empty" hidden>Nada coincide con esa búsqueda. Prueba con otra palabra.</p>
    {body}
  </main>
</div>
<footer>As Above, So Below: Descenso. Cambar Solutions. Unity 6 con URP. Generado con tools/make-manual.py desde el código del repositorio:
<a href="https://github.com/Cambar-Solutions/CatacombsDescent">github.com/Cambar-Solutions/CatacombsDescent</a></footer>
{floating}<script>{JS}</script>
</body>
</html>
"""
    out = os.path.join(os.path.dirname(OUT), filename)
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(doc)
    return out


code_body = "".join(module_html(m) for m in MODULES) + assets_html()
spec_count = sum(len(m["specs"]) for m in MODULES) + 1
os.makedirs(os.path.dirname(OUT), exist_ok=True)
page("index.html", "As Above, So Below: Descenso", "Cómo funciona el código",
     f"{len(MODULES) + 1} módulos y {spec_count} piezas. Cada pieza trae la pregunta que te pueden hacer, "
     "la respuesta corta y el código real que la resuelve, con su archivo y sus líneas.",
     "Busca una palabra (por ejemplo <em>NavMesh</em>, <em>cordura</em> o <em>reja</em>) para ir directo a la respuesta.",
     code_body, "NavMesh, reja, sonido…",
     ["laberinto", "NavMesh", "zombi", "vista", "reja", "atanor", "cordura", "aceite", "sonido", "minimapa", "guardado", "deltaTime"])

ctx_count = sum(len(m["cards"]) for m in CONTEXT)
page("contexto.html", "As Above, So Below: Descenso", "Contexto del juego",
     "La historia, los niveles, los enemigos, la ficha técnica, los números clave y lo que hay que tener en cuenta antes de la defensa.",
     "Para responder una pregunta rápido, usa el buscador de la pestaña <a href=\"index.html\">Código</a>.",
     "".join(ctx_module(m) for m in CONTEXT))

for w in WARN:
    print("AVISO:", w)
print(f"OK código: {len(MODULES) + 1} módulos, {spec_count} piezas · contexto: {len(CONTEXT)} módulos, {ctx_count} tarjetas")