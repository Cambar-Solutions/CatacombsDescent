"""Builds docs/Presentacion_Defensa.pptx: support material to defend the project.

Uses the screenshots in Logs/shots (tools\\unity.ps1 shots) and the ASCII maps
from tools\\gencheck.ps1 (saved to Logs/maps.txt). Run:
    .\\tools\\gencheck.ps1 -Seeds 1 | Out-File -Encoding utf8 Logs\\maps.txt
    python tools\\make-presentation.py
"""
import os
import re
from PIL import Image
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE, MSO_CONNECTOR
from pptx.enum.text import PP_ALIGN, MSO_ANCHOR
from pptx.util import Inches, Pt

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHOTS = os.path.join(ROOT, "Logs", "shots")
MAPS_TXT = os.path.join(ROOT, "Logs", "maps.txt")
MAP_DIR = os.path.join(ROOT, "Logs", "maps")
OUT = os.path.join(ROOT, "docs", "Presentacion_Defensa.pptx")

BG = RGBColor(0x0E, 0x0C, 0x0A)
PANEL = RGBColor(0x1C, 0x17, 0x12)
GOLD = RGBColor(0xDB, 0xBD, 0x6B)
PALE = RGBColor(0xE6, 0xE1, 0xD6)
DIM = RGBColor(0x9A, 0x90, 0x80)
BLOOD = RGBColor(0xB8, 0x29, 0x1F)
FONT = "Segoe UI"

prs = Presentation()
prs.slide_width, prs.slide_height = Inches(13.333), Inches(7.5)
W, H = prs.slide_width, prs.slide_height
BLANK = prs.slide_layouts[6]


# ------------------------------------------------------------------ helpers

def shot(name):
    p = os.path.join(SHOTS, name + ".png")
    return p if os.path.exists(p) else None


def new_slide(section=None):
    s = prs.slides.add_slide(BLANK)
    s.background.fill.solid()
    s.background.fill.fore_color.rgb = BG
    if section:
        text(s, section.upper(), Inches(0.6), Inches(0.25), Inches(8), Inches(0.35), 11, DIM, bold=True)
    return s


def text(s, value, x, y, w, h, size=18, color=PALE, bold=False, align=PP_ALIGN.LEFT, anchor=MSO_ANCHOR.TOP):
    tb = s.shapes.add_textbox(x, y, w, h)
    tf = tb.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = anchor
    lines = value if isinstance(value, list) else [value]
    for i, line in enumerate(lines):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.alignment = align
        r = p.add_run()
        r.text = line
        r.font.size, r.font.bold, r.font.name = Pt(size), bold, FONT
        r.font.color.rgb = color
    return tb


def title(s, value, sub=None):
    text(s, value, Inches(0.6), Inches(0.55), Inches(12.1), Inches(0.9), 34, GOLD, bold=True)
    if sub:
        text(s, sub, Inches(0.6), Inches(1.35), Inches(12.1), Inches(0.5), 16, DIM)


def bullets(s, items, x, y, w, h, size=17):
    """items: str or (str, [sub items]). A leading '**x**' run is bolded gold."""
    tb = s.shapes.add_textbox(x, y, w, h)
    tf = tb.text_frame
    tf.word_wrap = True
    first = True

    def para(line, level):
        nonlocal first
        p = tf.paragraphs[0] if first else tf.add_paragraph()
        first = False
        p.space_after = Pt(6 if level == 0 else 3)
        m = re.match(r"\*\*(.+?)\*\*(.*)", line)
        lead, rest = (m.group(1), m.group(2)) if m else (None, line)
        bullet = p.add_run()
        bullet.text = ("•  " if level == 0 else "      –  ")
        bullet.font.size, bullet.font.name = Pt(size - 2 * level), FONT
        bullet.font.color.rgb = GOLD if level == 0 else DIM
        if lead:
            r = p.add_run()
            r.text = lead
            r.font.size, r.font.bold, r.font.name = Pt(size - 2 * level), True, FONT
            r.font.color.rgb = GOLD
        r = p.add_run()
        r.text = rest
        r.font.size, r.font.name = Pt(size - 2 * level), FONT
        r.font.color.rgb = PALE if level == 0 else DIM

    for it in items:
        if isinstance(it, tuple):
            para(it[0], 0)
            for sub in it[1]:
                para(sub, 1)
        else:
            para(it, 0)
    return tb


def picture(s, path, x, y, w=None, h=None, caption=None):
    if not path:
        return
    if w and h:
        # Fit inside the box keeping the aspect ratio, centred.
        iw, ih = Image.open(path).size
        k = min(w / iw, h / ih)
        pw, ph = int(iw * k), int(ih * k)
        pic = s.shapes.add_picture(path, x + (w - pw) // 2, y + (h - ph) // 2, pw, ph)
    else:
        pic = s.shapes.add_picture(path, x, y, w, h)
    pic.line.color.rgb = PANEL
    if caption:
        text(s, caption, pic.left, pic.top + pic.height + Inches(0.05), pic.width, Inches(0.4), 12, DIM,
             align=PP_ALIGN.CENTER)
    return pic


def box(s, label, x, y, w, h, fill=PANEL, color=PALE, size=13, bold=False):
    shp = s.shapes.add_shape(MSO_SHAPE.ROUNDED_RECTANGLE, x, y, w, h)
    shp.fill.solid()
    shp.fill.fore_color.rgb = fill
    shp.line.color.rgb = GOLD
    shp.line.width = Pt(1)
    tf = shp.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    for i, line in enumerate(label.split("\n")):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.alignment = PP_ALIGN.CENTER
        r = p.add_run()
        r.text = line
        r.font.size, r.font.name = Pt(size if i == 0 else size - 2), FONT
        r.font.bold = bold or i == 0
        r.font.color.rgb = color if i == 0 else DIM
    return shp


def arrow(s, a, b):
    c = s.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, a.left + a.width, a.top + a.height // 2,
                               b.left, b.top + b.height // 2)
    c.line.color.rgb = GOLD
    c.line.width = Pt(1.5)
    c.line._get_or_add_ln().append(_arrow_head())


def _arrow_head():
    from pptx.oxml.ns import qn
    from lxml import etree
    el = etree.Element(qn("a:tailEnd"))
    el.set("type", "triangle")
    return el


def table(s, rows, x, y, w, col_w=None, size=13, row_h=Inches(0.42)):
    shp = s.shapes.add_table(len(rows), len(rows[0]), x, y, w, row_h * len(rows))
    t = shp.table
    if col_w:
        for i, cw in enumerate(col_w):
            t.columns[i].width = Inches(cw)
    for r, row in enumerate(rows):
        for c, val in enumerate(row):
            cell = t.cell(r, c)
            cell.fill.solid()
            cell.fill.fore_color.rgb = RGBColor(0x2A, 0x21, 0x18) if r == 0 else (PANEL if r % 2 else BG)
            cell.margin_left = cell.margin_right = Inches(0.08)
            tf = cell.text_frame
            tf.word_wrap = True
            p = tf.paragraphs[0]
            run = p.add_run()
            run.text = val
            run.font.size, run.font.name = Pt(size), FONT
            run.font.bold = r == 0
            run.font.color.rgb = GOLD if r == 0 else PALE
    return shp


def notes(s, value):
    s.notes_slide.notes_text_frame.text = value


# ------------------------------------------------------------------ maps

MAP_COLORS = {
    "#": (20, 17, 14), "o": (196, 160, 96), "n": (120, 170, 110), "G": (200, 50, 40),
    "~": (50, 95, 125), "c": (130, 105, 75), "E": (80, 200, 90), "X": (240, 200, 70),
}
ZONE_TINTS = [(150, 130, 100), (120, 115, 140), (110, 140, 120), (150, 110, 100)]


def parse_maps():
    if not os.path.exists(MAPS_TXT):
        return {}
    maps, name, rows = {}, None, []
    for raw in open(MAPS_TXT, encoding="utf-8-sig"):
        line = raw.rstrip("\n").rstrip("\r")
        m = re.match(r"=== (\w+)", line)
        if m:
            if name and rows:
                maps[name] = rows
            name, rows = m.group(1), []
        elif name and line and set(line) <= set("#0123456789onG~cEXs.="):
            rows.append(line)
    if name and rows:
        maps[name] = rows
    return maps


def render_map(name, rows, px=14):
    os.makedirs(MAP_DIR, exist_ok=True)
    w, h = max(len(r) for r in rows), len(rows)
    img = Image.new("RGB", (w * px, h * px), MAP_COLORS["#"])
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch.isdigit():
                col = ZONE_TINTS[int(ch) % len(ZONE_TINTS)]
            else:
                col = MAP_COLORS.get(ch, (150, 130, 100))
            if col != MAP_COLORS["#"]:
                img.paste(col, (x * px + 1, y * px + 1, (x + 1) * px - 1, (y + 1) * px - 1))
    path = os.path.join(MAP_DIR, name + ".png")
    img.save(path)
    return path


MAPS = {k: render_map(k, v) for k, v in parse_maps().items()}

# ------------------------------------------------------------------ slides

# 1. Cover
s = new_slide()
cover = shot("level0_UpperCatacombs")
if cover:
    os.makedirs(MAP_DIR, exist_ok=True)
    dark = os.path.join(MAP_DIR, "_cover.png")
    Image.eval(Image.open(cover).convert("RGB"), lambda v: int(v * 0.45)).save(dark)
    picture(s, dark, 0, 0, W, H)
text(s, "As Above, So Below: Descenso", Inches(0.8), Inches(2.4), Inches(11.7), Inches(1.2), 48, GOLD, bold=True)
text(s, "Material de apoyo para la defensa del proyecto", Inches(0.8), Inches(3.55), Inches(11.7), Inches(0.6), 22, PALE)
text(s, "Survival horror en primera persona · Unity 6 + URP · Cambar Solutions",
     Inches(0.8), Inches(4.2), Inches(11.7), Inches(0.5), 16, DIM)
text(s, "\u201cLa única forma de salir es hacia el fondo.\u201d", Inches(0.8), Inches(6.4), Inches(11.7), Inches(0.5), 14, DIM)

# 2. Index
s = new_slide()
title(s, "Contenido")
sections = [
    ("1", "El juego", "concepto, historia, objetivo"),
    ("2", "Cómo está construido", "arquitectura, flujo, carpetas"),
    ("3", "Escenas y pantallas", "una escena generada por código"),
    ("4", "Mapa y niveles", "generación procedural, los 6 niveles"),
    ("5", "Funcionalidades", "jugador, recursos, misiones, IA, sustos"),
    ("6", "Menú y opciones", "botones, ATAJOS, controles"),
    ("7", "Sonido", "audio 3D, grabaciones, oclusión"),
    ("8", "Assets y licencias", "qué se usó y de dónde salió"),
    ("9", "Pruebas y preguntas", "cómo demostramos que funciona"),
]
for i, (n, name, desc) in enumerate(sections):
    col, row = i // 5, i % 5
    x, y = Inches(0.8 + col * 6.2), Inches(1.7 + row * 1.05)
    text(s, n, x, y, Inches(0.6), Inches(0.8), 30, GOLD, bold=True)
    text(s, name, x + Inches(0.7), y + Inches(0.02), Inches(5.2), Inches(0.45), 20, PALE, bold=True)
    text(s, desc, x + Inches(0.7), y + Inches(0.45), Inches(5.2), Inches(0.4), 14, DIM)

# ---------------------------------------------------------------- 1. El juego
s = new_slide("1 · El juego")
title(s, "De qué trata", "Basado en el GDD \u201cAsí en la Tierra como en el Infierno\u201d")
bullets(s, [
    "**Género: **survival horror en primera persona, para un jugador.",
    "**Historia: **Scarlett baja a las catacumbas de París buscando la Piedra Filosofal de Nicolas Flamel. "
    "Cada nivel es más profundo y más irreal; al final se enfrenta a su propia culpa (El Reflejo).",
    "**Objetivo: **bajar los 6 niveles cumpliendo la misión de cada uno, sin perder la cordura ni la luz, "
    "y sin que te atrapen los muertos.",
    "**Cómo se pierde: **cordura en 0, atrapado por un zombi, El Ardiente o El Reflejo, o sepultado en el derrumbe.",
    "**Cómo se gana: **vencer a El Reflejo y tomar la Piedra.",
], Inches(0.6), Inches(2.0), Inches(6.6), Inches(5))
picture(s, shot("errante"), Inches(7.5), Inches(2.0), Inches(5.3), Inches(4.6), "Un Errante en el osario")

s = new_slide("1 · El juego")
title(s, "Bucle de juego", "Lo que el jugador repite en cada nivel")
steps = ["Explorar\nlaberinto con la lámpara", "Cumplir la misión\nobjetos, válvulas, puzzle",
         "Abrir rejas\ndesbloquea la zona siguiente", "Bajar por la trampilla\nse guarda el progreso"]
prev = None
for i, st in enumerate(steps):
    b = box(s, st, Inches(0.6 + i * 3.15), Inches(2.3), Inches(2.6), Inches(1.4), size=16)
    if prev:
        arrow(s, prev, b)
    prev = b
bullets(s, [
    "**Presión constante: **el aceite se gasta (unos 5 min por tanque) y solo se recupera en barriles.",
    "**Amenaza: **zombis que te ven con la luz y te oyen al correr; puedes apagar la lámpara o esconderte en un nicho.",
    "**Tensión: **sustos con ritmo, latido que sube cuando un zombi se acerca, cordura que distorsiona la pantalla.",
], Inches(0.6), Inches(4.3), Inches(12), Inches(3))

# ---------------------------------------------------------------- 2. Construcción
s = new_slide("2 · Cómo está construido")
title(s, "Arquitectura en tiempo de ejecución", "Todo el nivel se genera por código al iniciar")
a = box(s, "Catacombs.unity\njugador, cámara, lámpara,\nGameManager, builder", Inches(0.5), Inches(2.1), Inches(2.8), Inches(1.5))
b = box(s, "CatacombsBuilder\n6 laberintos, mallas,\nagua, props", Inches(3.7), Inches(2.1), Inches(2.8), Inches(1.5))
c = box(s, "LevelDirector\nNavMesh, misiones,\nnotas, dificultad", Inches(6.9), Inches(2.1), Inches(2.8), Inches(1.5))
d = box(s, "ZombieDirector\ncoloca zombis\nsegún dificultad", Inches(10.1), Inches(2.1), Inches(2.8), Inches(1.5))
arrow(s, a, b), arrow(s, b, c), arrow(s, c, d)
row2 = [("GameManager", "estados: menú, jugando,\npausa, game over, victoria"),
        ("GameUI", "menús IMGUI:\ninicio, ranuras, ATAJOS"),
        ("SaveSystem", "JSON, 3 ranuras,\ncheckpoint por nivel"),
        ("Missions", "objetivos por nivel,\nabren rejas y trampilla")]
for i, (n, dsc) in enumerate(row2):
    box(s, n + "\n" + dsc, Inches(0.5 + i * 3.2), Inches(4.3), Inches(2.8), Inches(1.4))
text(s, "Comunicación: eventos (OnStateChanged, Noise.Emitted, Objective completado) y singletons (GameManager.Instance).",
     Inches(0.5), Inches(6.2), Inches(12.4), Inches(0.6), 15, DIM)
notes(s, "Orden: DescentDirector.Start llama a CatacombsBuilder.Build; LevelDirector (orden 50) hornea el NavMesh, "
         "llama a MissionDirector.Setup por nivel, coloca notas y Colgados, aplica GameSettings y ZombieDirector.Populate.")

s = new_slide("2 · Cómo está construido")
title(s, "Organización del código", "Assets/_Game/Scripts · un MonoBehaviour por archivo · namespace CatacombsDescent")
table(s, [
    ["Carpeta", "Qué contiene", "Ejemplos"],
    ["Generation", "Laberinto y planos de cada nivel (C# puro, se prueba sin Unity)", "MazeCarver, LevelGenerator, GridMap"],
    ["(raíz)", "Construcción del mundo, jugador, lámpara, decoración", "CatacombsBuilder, CreativePlayer, OilLamp, PropScatterer, OilBarrel"],
    ["Interaction", "Todo lo que se usa con E, diario, trampillas, rejas", "Interactable, PlayerInteractor, IronGate, DescentHatch, Journal"],
    ["Missions", "Objetivos por nivel y sus objetos", "MissionDirector, Missions, Valve, Telephone, WallCarving"],
    ["AI", "Zombis, NavMesh, ruido, cámara de muerte", "Zombie, ZombieDirector, NavMeshBaker, Noise, DeathSequence"],
    ["Scares", "Sustos y latido", "ScareDirector, TensionFx"],
    ["Characters", "Modelos de la Asset Store, pose del ahorcado", "CharacterLibrary, HangedPose, ZombieAnimDriver"],
    ["Systems", "Juego, menús, guardado, audio, cordura, minimapa, jefe", "GameManager, GameUI, SaveSystem, GameAudio, Minimap, ReflectionBoss"],
    ["Editor", "Herramientas: generar escena, pruebas, capturas, build", "CatacombsSceneGenerator, MvpSmokeTest, ScreenshotTour, GameBuilder"],
], Inches(0.5), Inches(1.9), Inches(12.3), col_w=[1.6, 5.4, 5.3], size=12)

# ---------------------------------------------------------------- 3. Escenas
s = new_slide("3 · Escenas y pantallas")
title(s, "Una sola escena, generada por código", "Assets/_Game/Scenes/Catacombs.unity")
bullets(s, [
    "**Por qué una escena: **el juego es un descenso continuo; los 6 niveles están apilados en el eje Y (12 m entre uno y otro).",
    "**La escena se crea con una herramienta: **CatacombsSceneGenerator arma materiales, jugador, cámara, linterna, "
    "niebla y GameManager (comando tools\\unity.ps1 scene).",
    "**Los niveles se generan al dar Play: **así la escena pesa poco y el laberinto cambia si cambia la semilla.",
    "**Pantallas (IMGUI en GameUI): **splash → menú principal → ranuras / ATAJOS / opciones → juego → pausa → game over o victoria.",
    "**Reiniciar o continuar **recarga la misma escena y aplica el checkpoint guardado.",
], Inches(0.6), Inches(2.0), Inches(6.8), Inches(5))
flow = ["Splash", "Menú principal", "Jugando", "Pausa", "Game over / Victoria"]
for i, f in enumerate(flow):
    box(s, f, Inches(8.4), Inches(2.0 + i * 0.95), Inches(4.2), Inches(0.7), size=15)

# ---------------------------------------------------------------- 4. Mapa
s = new_slide("4 · Mapa y niveles")
title(s, "Cómo se genera el laberinto", "Generation/MazeCarver.cs · celdas de 2 m · semilla 1337")
bullets(s, [
    "**Backtracker recursivo: **avanza a un vecino sin visitar rompiendo la pared; si no hay, regresa (pila). "
    "Resultado: un laberinto perfecto con un solo camino entre dos puntos.",
    "**Salida: **la celda más lejana a la entrada (BFS), para que el camino sea largo.",
    "**Rejas: **se ponen en celdas del camino principal; como son puntos de corte, no se pueden rodear.",
    "**Zonas: **relleno por inundación que no cruza rejas; bucles, salas y nichos solo dentro de una zona.",
    "**Validador: **tools\\gencheck.ps1 prueba cientos de semillas sin abrir Unity.",
], Inches(0.6), Inches(2.0), Inches(6.4), Inches(5), size=16)
if "UpperCatacombs" in MAPS:
    picture(s, MAPS["UpperCatacombs"], Inches(7.3), Inches(1.9), Inches(5.6), Inches(4.6),
            "Nivel 1 visto desde arriba: colores = zonas, rojo = reja, verde = nicho/entrada, dorado = salida")

level_info = [
    ("UpperCatacombs", "level0_UpperCatacombs", "1. Catacumbas superiores",
     ["3 fragmentos del mapa de Papillon", "Llave del guardián del osario", "Pared de osario, Colgado en la entrada"]),
    ("FlamelChamber", "level1_FlamelChamber", "2. La Cámara de Flamel",
     ["4 ingredientes de la Gran Obra", "Puzzle del atanor: negro, blanco, oro, sangre", "Fallar revienta el horno y atrae zombis"]),
    ("NarrowPassage", "level2_NarrowPassage", "3. El pasaje estrecho",
     ["Recuperar la cámara de Benji", "Al tomarla, el túnel se derrumba detrás", "Gateo contrarreloj"]),
    ("FloodedGallery", "level3_FloodedGallery", "4. La galería inundada",
     ["Girar 3 válvulas para bajar el agua", "Ahogados dormidos bajo el agua", "Chapotear hace ruido"]),
    ("InfernalLevels", "level4_InfernalLevels", "5. Los niveles infernales",
     ["Seguir el sonido de 3 teléfonos", "Cada llamada es una visión", "El Ardiente caza aquí"]),
    ("TheBottom", "level5_TheBottom", "6. El fondo",
     ["Ordenar los recuerdos", "Confesarse ante 3 espejos", "El Reflejo y la Piedra Filosofal"]),
]
for i in range(0, 6, 2):
    s = new_slide("4 · Mapa y niveles")
    title(s, "Los niveles", "Cada nivel tiene su zona del GDD, su misión y su amenaza")
    for j, (key, img, name, items) in enumerate(level_info[i:i + 2]):
        x = Inches(0.5 + j * 6.4)
        picture(s, shot(img), x, Inches(1.9), Inches(3.9), Inches(2.6))
        if key in MAPS:
            picture(s, MAPS[key], x + Inches(4.0), Inches(1.9), Inches(2.0), Inches(2.6))
        text(s, name, x, Inches(4.7), Inches(6), Inches(0.5), 20, GOLD, bold=True)
        bullets(s, items, x, Inches(5.25), Inches(6), Inches(2), size=15)

s = new_slide("4 · Mapa y niveles")
title(s, "Puzzle del nivel 2: el atanor de Flamel", "Interaction/Athanor.cs · Interaction/AthanorVessel.cs")
bullets(s, [
    "**Idea: **la Gran Obra de la alquimia tiene 4 etapas por color: Nigredo (negro), Albedo (blanco), Citrinitas (amarillo) y Rubedo (rojo).",
    "**Ingredientes: **hueso calcinado, sal de lágrimas, azufre y cinabrio, escondidos en callejones sin salida del laberinto.",
    "**Vasijas: **cada ingrediente encontrado llena su vasija junto al horno; están en orden aleatorio para que la posición no sea pista.",
    "**Pista: **la inscripción \u201cDel negro nace el blanco, del blanco el oro, del oro la sangre\u201d y la nota de Flamel.",
    "**Acierto: **la llama toma el color de la etapa. Con las 4, la trampilla se abre.",
    "**Error: **el horno revienta, apaga la lámpara 6 s, baja la cordura y hace un ruido de 30 m que atrae a los zombis.",
], Inches(0.6), Inches(2.0), Inches(6.4), Inches(5), size=15)
picture(s, shot("m_athanor"), Inches(7.3), Inches(1.9), Inches(5.6), Inches(2.3), "Antes: brasas y vasijas")
picture(s, shot("m_athanor_lit"), Inches(7.3), Inches(4.6), Inches(5.6), Inches(2.3), "Después: Rubedo, el atanor arde en rojo")

# ---------------------------------------------------------------- 5. Funcionalidades
s = new_slide("5 · Funcionalidades")
title(s, "Jugador y recursos")
table(s, [
    ["Sistema", "Cómo funciona", "Archivo"],
    ["Movimiento", "CharacterController; velocidad × Time.deltaTime; gravedad acumulada", "CreativePlayer.cs"],
    ["Agacharse / gatear", "C y Ctrl bajan la cápsula y la cámara; bajo techo bajo gatea solo", "CrouchHide.cs"],
    ["Aliento", "Correr (Shift) lo gasta; agotado no puedes correr hasta recuperar 35 %", "Stamina.cs"],
    ["Aceite", "Baja con el tiempo (≈5 min); a 0 se apaga. Se rellena en barriles con E", "OilLamp.cs, OilBarrel.cs"],
    ["Cordura", "Baja en la oscuridad y con sustos; Volume de URP: viñeta, grano, distorsión", "SanitySystem.cs, SanityEffects.cs"],
    ["Minimapa", "Circular, gira con el jugador, radio corto, solo lo explorado (M)", "Minimap.cs"],
    ["Diario", "Tab: objetivos, objetos y notas encontradas", "Journal.cs"],
    ["Esconderse", "36 nichos de techo bajo: los zombis no entran ni te ven ahí", "MazeCarver.cs, Zombie.cs"],
], Inches(0.5), Inches(1.7), Inches(12.3), col_w=[2.2, 7.1, 3.0], size=13, row_h=Inches(0.55))

s = new_slide("5 · Funcionalidades")
title(s, "Misiones e interacción", "Missions/ · Interaction/")
bullets(s, [
    "**Objetivos ordenados por nivel: **cada uno tiene texto, cuántos pide y cuántos llevas (Missions.cs).",
    "**MissionDirector **coloca los objetos en callejones sin salida de la zona correcta y, al completar un objetivo, abre su reja.",
    "**Interactuar (E): **PlayerInteractor lanza un raycast desde la cámara; todo lo usable hereda de Interactable.",
    "**Barril de aceite: **rellena la mitad del tanque, tiene usos limitados y hace ruido (puede atraer zombis).",
    "**Trampilla: **se abre al terminar la misión; al bajar se guarda el checkpoint.",
], Inches(0.6), Inches(2.0), Inches(6.4), Inches(5))
picture(s, shot("m_valve"), Inches(7.3), Inches(1.9), Inches(2.75), Inches(2.0), "Válvula (nivel 4)")
picture(s, shot("m_phone"), Inches(10.15), Inches(1.9), Inches(2.75), Inches(2.0), "Teléfono (nivel 5)")
picture(s, shot("p_barrel"), Inches(7.3), Inches(4.4), Inches(2.75), Inches(2.0), "Barril de aceite")
picture(s, shot("gate"), Inches(10.15), Inches(4.4), Inches(2.75), Inches(2.0), "Reja de hierro")

s = new_slide("5 · Funcionalidades")
title(s, "Inteligencia de los zombis", "AI/Zombie.cs · máquina de estados del GDD §21")
states = ["Patrulla", "Investiga", "Persigue", "Busca"]
prev = None
for i, st in enumerate(states):
    b = box(s, st, Inches(0.6 + i * 3.15), Inches(1.9), Inches(2.5), Inches(0.75), size=17)
    if prev:
        arrow(s, prev, b)
    prev = b
bullets(s, [
    "**Vista: **cono de visión + línea de vista (Physics.Linecast). 14 m con la lámpara, 5 m a oscuras, 1.5 m agachado; en un nicho eres invisible.",
    "**Oído: **Noise.Emit(posición, radio) al correr, chapotear, abrir rejas o usar el barril.",
    "**Movimiento: **NavMeshAgent sobre un NavMesh horneado al iniciar (los niveles no existen en el editor).",
    "**Tipos: **Errante (patrulla), Ahogado (bajo el agua) y El Ardiente (apaga tu luz si lo alumbras).",
    "**Cantidad: **20 zombis en Normal (14 en Explorador, 26 en Descenso); la zona inicial del nivel 1 queda libre como tutorial.",
    "**Muerte: **DeathSequence gira la cámara hacia el zombi, sacude y pone la pantalla roja.",
], Inches(0.6), Inches(3.0), Inches(7.4), Inches(4.3), size=15)
picture(s, shot("ardiente"), Inches(8.3), Inches(2.95), Inches(4.6), Inches(1.75), "El Ardiente")
picture(s, shot("reflejo"), Inches(8.3), Inches(5.15), Inches(4.6), Inches(1.75), "El Reflejo (jefe)")

s = new_slide("5 · Funcionalidades")
title(s, "Sustos y tensión", "Scares/ScareDirector.cs · Scares/TensionFx.cs")
bullets(s, [
    "**Ritmo: **espera aleatoria (más corta en niveles profundos), nunca repite el último susto y no interrumpe una persecución.",
    "**Tipos: **cara que se lanza, Colgado que cae, la lámpara muere, pasos detrás, susurro al oído.",
    "**Latido: **sube con la cercanía del zombi más próximo y cierra la vista.",
    "**Corrutinas **(IEnumerator + yield return) reparten cada susto en varios frames.",
], Inches(0.6), Inches(2.0), Inches(5.6), Inches(5), size=16)
picture(s, shot("scare_face"), Inches(6.5), Inches(1.9), Inches(3.1), Inches(2.3), "Cara que se lanza")
picture(s, shot("scare_drop"), Inches(9.75), Inches(1.9), Inches(3.1), Inches(2.3), "Colgado que cae")
picture(s, shot("colgado"), Inches(6.5), Inches(4.65), Inches(3.1), Inches(2.3), "Los Colgados")
picture(s, shot("ghostface"), Inches(9.75), Inches(4.65), Inches(3.1), Inches(2.3), "Caras en la oscuridad")

# ---------------------------------------------------------------- 6. Menú
s = new_slide("6 · Menú y opciones")
title(s, "Opciones del menú", "Systems/GameUI.cs (IMGUI)")
table(s, [
    ["Botón", "Qué hace"],
    ["NUEVA PARTIDA", "Eliges dificultad (Fácil, Normal, Descenso) y una de 3 ranuras"],
    ["CONTINUAR", "Carga el último checkpoint de una ranura"],
    ["ATAJOS", "Empieza directo en cualquiera de los 6 niveles (modo demostración, no toca tus partidas)"],
    ["OPCIONES", "Volumen, sensibilidad del ratón, muerte permanente en Descenso"],
    ["Pausa (Esc)", "Reanudar, SALTAR NIVEL (solo en ATAJOS), reiniciar nivel, opciones, salir al menú"],
    ["Game over", "Volver al checkpoint o al menú"],
], Inches(0.5), Inches(1.8), Inches(7.6), col_w=[2.1, 5.5], size=13, row_h=Inches(0.6))
text(s, "Controles", Inches(8.6), Inches(1.8), Inches(4), Inches(0.5), 20, GOLD, bold=True)
table(s, [
    ["Tecla", "Acción"],
    ["W A S D", "Moverse"], ["Shift", "Correr"], ["Espacio", "Saltar"], ["C / Ctrl", "Agacharse / gatear"],
    ["E", "Interactuar"], ["F", "Lámpara"], ["Tab", "Diario"], ["M", "Minimapa"], ["Esc", "Pausa"],
], Inches(8.6), Inches(2.35), Inches(4.2), col_w=[1.5, 2.7], size=13, row_h=Inches(0.43))

s = new_slide("6 · Menú y opciones")
title(s, "Cómo usar ATAJOS en la demostración")
bullets(s, [
    "**1. **Menú principal → ATAJOS → elige el nivel (por ejemplo, NIVEL 4: LA GALERÍA INUNDADA).",
    "**2. **Juega un poco para mostrar la misión, los zombis y el ambiente de ese nivel.",
    "**3. **Esc → SALTAR NIVEL: completa el nivel y te baja al siguiente con el mismo fundido de la trampilla.",
    "**4. **En el último nivel el botón dice IR AL FINAL y muestra la pantalla de victoria.",
    "**Seguro: **usa una ranura oculta (SaveSystem.DemoSlot); tus 3 partidas no se tocan.",
], Inches(0.6), Inches(1.9), Inches(12), Inches(5), size=19)

# ---------------------------------------------------------------- 7. Sonido
s = new_slide("7 · Sonido")
title(s, "Sonido", "Systems/GameAudio.cs · Systems/SoundBank.cs · Resources/Audio/<grupo>")
bullets(s, [
    "**Audio 3D: **cada fuente usa spatialBlend = 1, así el sonido sale de donde está (gemidos, goteo, teléfonos).",
    "**Grabaciones reales: **pasos en piedra y polvo, respiración, gemidos de zombi, monstruo, huesos, rejas, risas, ambiente de cueva y del infierno.",
    "**SoundBank **carga los grupos de Resources/Audio y elige un clip al azar para no repetir.",
    "**Oclusión: **si hay roca entre el zombi y tú, su voz pasa por un filtro paso bajo y baja de volumen: suena detrás del muro.",
    "**Respaldo: **si faltan las grabaciones, los sonidos se sintetizan por código.",
    "**Fuentes: **Little Robot Sound Factory (CC-BY 3.0) y Fantozzi (CC0) en OpenGameArt.",
], Inches(0.6), Inches(2.0), Inches(7.4), Inches(5), size=16)
table(s, [["Grupo", "Uso"], ["steps_stone / steps_dust", "pasos"], ["zombie / monster", "gemidos y gritos"],
          ["breath", "respiración al correr"], ["drip", "goteo, barril"], ["gate / bonecrack", "rejas, huesos"],
          ["ambience_cave / _hell", "ambiente por nivel"], ["laugh", "sustos"]],
      Inches(8.4), Inches(2.0), Inches(4.4), col_w=[2.4, 2.0], size=12)

# ---------------------------------------------------------------- 8. Assets
s = new_slide("8 · Assets y licencias")
title(s, "De dónde salió cada asset")
table(s, [
    ["Tipo", "Asset", "Fuente / licencia"],
    ["Texturas", "Ladrillo húmedo, tela de saco, yeso (huesos)", "Poly Haven · CC0"],
    ["Texturas", "Ladrillo, adoquín del suelo, roca", "ambientCG · CC0"],
    ["Textura", "Pared de osario (huesos y cráneos)", "Generada por código (OssuaryTexture.cs)"],
    ["Modelos", "Barril de madera, candelabros de bronce, rocas, cajas", "Poly Haven · CC0"],
    ["Personajes", "Zombis hombre y mujer con animaciones", "Unity Asset Store (gratis; no se suben al repo)"],
    ["Audio", "Efectos de terror", "Little Robot Sound Factory · CC-BY 3.0"],
    ["Audio", "Pasos", "Fantozzi · CC0"],
], Inches(0.5), Inches(1.7), Inches(8), col_w=[1.5, 3.6, 2.9], size=12, row_h=Inches(0.55))
picture(s, shot("p_candle"), Inches(8.8), Inches(1.7), Inches(4.1), Inches(2.4), "Candelabros de bronce (CC0) iluminando el pasillo")
picture(s, shot("niche"), Inches(8.8), Inches(4.45), Inches(4.1), Inches(2.4), "Nicho para esconderse")
text(s, "Los paquetes de la Asset Store están en .gitignore porque el repositorio es público y la licencia no permite "
        "publicarlos; van dentro del ejecutable. Créditos completos en CREDITS.md.",
     Inches(0.5), Inches(6.35), Inches(8), Inches(0.9), 13, DIM)

# ---------------------------------------------------------------- 9. Pruebas
s = new_slide("9 · Pruebas y preguntas")
title(s, "Cómo demostramos que funciona", "tools\\unity.ps1")
table(s, [
    ["Comando", "Qué hace"],
    ["check", "Compila todos los scripts con Roslyn en segundos, sin abrir Unity"],
    ["scene", "Regenera la escena, los materiales y los prefabs de props"],
    ["smoke", "Entra en Play mode sin ventana y recorre misiones, zombis, barriles, sustos, guardado y el jefe (95 comprobaciones)"],
    ["shots", "Toma capturas de cada nivel, enemigo, susto y objeto (las de esta presentación)"],
    ["gencheck.ps1", "Valida cientos de laberintos: rejas que sí bloquean y todo alcanzable"],
    ["GameBuilder.BuildWindows", "Genera el ejecutable Build\\Windows\\CatacombsDescent.exe"],
], Inches(0.5), Inches(1.9), Inches(12.3), col_w=[3.0, 9.3], size=14, row_h=Inches(0.62))

s = new_slide("9 · Pruebas y preguntas")
title(s, "Preguntas probables")
table(s, [
    ["Pregunta", "Respuesta corta"],
    ["¿Por qué la escena casi no tiene objetos?", "Todo se genera por código al dar Play, a partir de una semilla."],
    ["¿Qué algoritmo genera el laberinto?", "Backtracker recursivo (DFS con pila) y BFS para distancias."],
    ["¿Para qué sirve Time.deltaTime?", "Para que el movimiento sea igual a 30 o 144 FPS."],
    ["¿Cómo ve el zombi al jugador?", "Cono de visión + Physics.Linecast; el alcance depende de la lámpara."],
    ["¿Por qué un NavMesh en tiempo de ejecución?", "Porque los niveles no existen en el editor."],
    ["¿Qué es un prefab?", "Una plantilla de objeto para instanciarla varias veces (zombis, barriles)."],
    ["¿Qué es una corrutina?", "Una función que se pausa con yield return y sigue en otro frame."],
    ["¿Cómo se guarda?", "JSON con JsonUtility en persistentDataPath; se escribe a .tmp y se renombra."],
    ["¿Cómo se comunican los sistemas?", "Eventos (OnStateChanged, Noise.Emitted) y singletons."],
], Inches(0.5), Inches(1.6), Inches(12.3), col_w=[4.6, 7.7], size=13, row_h=Inches(0.52))
notes(s, "Más detalle de cada respuesta en docs/DEFENSA.md.")

# Closing
s = new_slide()
end = shot("level5_TheBottom")
if end:
    dark = os.path.join(MAP_DIR, "_end.png")
    Image.eval(Image.open(end).convert("RGB"), lambda v: int(v * 0.45)).save(dark)
    picture(s, dark, 0, 0, W, H)
text(s, "Gracias", Inches(0.8), Inches(2.8), Inches(11.7), Inches(1.2), 54, GOLD, bold=True)
text(s, "Repositorio: github.com/Cambar-Solutions/CatacombsDescent", Inches(0.8), Inches(4.1), Inches(11.7),
     Inches(0.5), 18, PALE)

os.makedirs(os.path.dirname(OUT), exist_ok=True)
prs.save(OUT)
print(f"OK {len(prs.slides)} diapositivas -> {OUT}")
