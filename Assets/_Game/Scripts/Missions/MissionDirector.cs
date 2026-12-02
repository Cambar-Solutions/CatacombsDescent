using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Builds each level's missions (docs/PLAN_v0.3.md, phase 2): objectives,
    /// the props that complete them, and which gate each one opens. Items for
    /// zone k always lie in zone k, in dead ends (the labyrinth's hidden corners).
    /// The hatch stays sealed until only "go down" is left.
    /// </summary>
    public static class MissionDirector
    {
        public static void Setup(CatacombsBuilder builder, CatacombsBuilder.LevelRef level, int index)
        {
            var m = Missions.For(index);
            m.Objectives.Clear();
            var runner = level.Go.AddComponent<LevelMissionRunner>();
            runner.levelIndex = index;

            var gates = new List<IronGate>();
            for (int g = 0; g < level.Result.Gates.Count; g++)
                gates.Add(IronGate.Create(builder, level, index, g, builder.ironMaterial));

            bool last = index == builder.Levels.Count - 1;
            DescentHatch hatch = null;
            if (!last)
            {
                hatch = DescentHatch.Create(builder, level, index);
                hatch.locked = true;
                hatch.lockedHint = "La trampilla está sellada. Aún te queda algo por hacer aquí (Tab: diario).";
            }

            var ctx = new Ctx { builder = builder, level = level, m = m, runner = runner, gates = gates };
            switch (level.Zone)
            {
                case ZoneKind.UpperCatacombs: Upper(ctx); break;
                case ZoneKind.FlamelChamber: Flamel(ctx); break;
                case ZoneKind.NarrowPassage: Narrow(ctx); break;
                case ZoneKind.FloodedGallery: Flooded(ctx); break;
                case ZoneKind.InfernalLevels: Infernal(ctx); break;
                case ZoneKind.TheBottom: Bottom(ctx); break;
            }

            if (hatch != null)
            {
                m.Descend = m.Add("Baja por la trampilla V.I.T.R.I.O.L.");
                m.Completed += _ => { if (m.Current == m.Descend) hatch.Unlock(); };
                if (m.Current == m.Descend) hatch.Unlock();
            }
        }

        sealed class Ctx
        {
            public CatacombsBuilder builder;
            public CatacombsBuilder.LevelRef level;
            public LevelMissions m;
            public LevelMissionRunner runner;
            public List<IronGate> gates;
            public float Cs => builder.cellSize;
            public Vector3 Local(Vector2Int c) => new Vector3((c.x + 0.5f) * Cs, Floor(c), (c.y + 0.5f) * Cs);
            public float Floor(Vector2Int c) => level.Result.Map[c.x, c.y] == Cell.Water ? -builder.floodDepth : 0f;
            public MissionItem.Materials Mats => new MissionItem.Materials
            { paper = builder.candleMaterial, iron = builder.ironMaterial, dark = builder.rockMaterial };
            public void OpenGateWhenDone(Objective o, int gate, string message)
            {
                m.Completed += done =>
                {
                    if (done != o || gate >= gates.Count) return;
                    gates[gate].Open();
                    HudMessage.Show(message, 5f);
                };
            }
        }

        // ---------------------------------------------------------------- levels

        static void Upper(Ctx c)
        {
            var frag = c.m.Add("Encuentra los fragmentos del mapa de Papillon", 3);
            var key = c.m.Add("Encuentra la llave del guardián del osario");
            c.OpenGateWhenDone(frag, 0, "Con el mapa completo ves por dónde seguir. Una reja se levanta a lo lejos.");
            c.OpenGateWhenDone(key, 1, "La llave gira en la cerradura de la reja del osario.");

            foreach (var cell in Pick(c, zone: 0, count: 3))
                MissionItem.Create(c.level.Go.transform, c.Local(cell), MissionItem.Look.MapFragment, "Fragmento del mapa", c.m, frag, c.Mats)
                    .pickupText = "Un trozo del mapa de Papillon, manchado de sangre seca.";

            // The guardian's key, in the deepest corner of zone 1, with a Colgado at the mouth.
            foreach (var cell in Pick(c, zone: 1, count: 1))
            {
                MissionItem.Create(c.level.Go.transform, c.Local(cell), MissionItem.Look.Key, "Llave del guardián", c.m, key, c.Mats)
                    .pickupText = "Una llave de hierro, fría como si alguien la acabara de soltar.";
                var mouth = Mouth(c.level.Result.Map, cell);
                c.level.Protected.Add(mouth);
                HangedOne.Create(c.level.Go.transform, c.Local(mouth), c.level.Ceil, c.builder.clothMaterial, c.builder.clothMaterial);
            }
        }

        static void Flamel(Ctx c)
        {
            var athanor = Athanor.Create(c.builder, c.level, c.builder.seed);
            var ingr = c.m.Add("Reúne los 4 ingredientes de la Gran Obra", 4);
            var fire = c.m.Add("Enciende el atanor de Flamel en el orden de la Gran Obra");
            if (athanor == null) { c.m.Progress(ingr, 4); c.m.Progress(fire); return; }
            athanor.SolvedEvent += () => c.m.Progress(fire);

            int stage = 0;
            foreach (var cell in Pick(c, zone: 0, count: Athanor.Stages.Length))
            {
                var st = Athanor.Stages[stage];
                int s = stage++;
                var item = MissionItem.Create(c.level.Go.transform, c.Local(cell), MissionItem.Look.Ingredient, st.ingredient,
                                              c.m, ingr, c.Mats, st.color);
                item.pickupText = st.pickupText + " Su vasija junto al atanor ya no está vacía.";
                item.PickedUp += _ => athanor.Fill(s);
            }
            // Too few hiding spots for every flask (tiny zone): the rest wait in their vessels.
            for (; stage < Athanor.Stages.Length; stage++) { athanor.Fill(stage); c.m.Progress(ingr); }
        }

        static void Narrow(Ctx c)
        {
            var cam = c.m.Add("Recupera la cámara de Benji");
            var res = c.level.Result;
            // The dead end farthest from both the entrance and the exit: a real detour.
            Vector2Int best = res.Exit;
            int bestScore = -1;
            var fromIn = Distances(res.Map, res.Entrance);
            var fromOut = Distances(res.Map, res.Exit);
            foreach (var d in res.DeadEnds)
            {
                if (c.level.Protected.Contains(d)) continue;
                int score = Mathf.Min(fromIn[d.x, d.y], fromOut[d.x, d.y]);
                if (score > bestScore) { bestScore = score; best = d; }
            }
            if (bestScore < 0) { c.m.Progress(cam); return; }
            c.level.Protected.Add(best);

            var chase = c.level.Go.AddComponent<CollapseChase>();
            chase.builder = c.builder;
            chase.levelIndex = c.level.Index;
            var item = MissionItem.Create(c.level.Go.transform, c.Local(best), MissionItem.Look.Camera, "Cámara de Benji", c.m, cam, c.Mats);
            item.pickupText = "La cámara de Benji. Sigue grabando. En la pantalla, detrás de ti, algo se mueve.";
            item.PickedUp += _ => chase.Begin(best);
        }

        static void Flooded(Ctx c)
        {
            var valves = c.m.Add("Gira las 3 válvulas para bajar el agua", 3);
            c.OpenGateWhenDone(valves, 0, "El agua baja con un gorgoteo. La compuerta de hierro se levanta.");
            c.m.Completed += o => { if (o == valves) c.runner.Sink(c.level.Go.transform.Find("Water"), 0.3f, 5f); };

            int placed = 0;
            foreach (var cell in Pick(c, zone: 0, count: 3))
            {
                Valve.Create(c.level.Go.transform, c.Local(cell), EndWall(c.level.Result.Map, cell), c.Cs, c.m, valves, c.builder.ironMaterial);
                placed++;
            }
            if (placed < 3) c.m.Progress(valves, 3 - placed);
        }

        static void Infernal(Ctx c)
        {
            var phones = c.m.Add("Sigue el sonido del teléfono y contesta", 3);
            c.OpenGateWhenDone(phones, 0, "\"Lasciate ogne speranza, voi ch'intrate.\" La puerta del infierno se abre.");
            if (c.gates.Count > 0)
                WorldText.Create(c.gates[0].transform, "LASCIATE OGNE SPERANZA", new Vector3(0f, c.level.Ceil - 0.25f, -0.15f),
                                 Quaternion.Euler(0f, 180f, 0f), 0.02f, new Color(0.7f, 0.15f, 0.1f, 0.9f));

            string[] calls =
            {
                "...Scarlett, soy papá. Sé que estás ahí. Contesta, por favor...",
                "...encontré algo en las notas de Flamel. No puedo esperar a mañana. Llámame...",
                "...hija, no me siento bien. Solo quería oír tu voz. Te quiero...\n<size=16>Pip. Fin del mensaje. 03:12.</size>",
            };
            Telephone prev = null, first = null;
            int i = 0;
            foreach (var cell in Pick(c, zone: 0, count: 3))
            {
                var phone = Telephone.Create(c.level.Go.transform, c.Local(cell), calls[i++], c.m, phones, c.builder.ironMaterial);
                if (prev != null) prev.next = phone; else first = phone;
                prev = phone;
            }
            if (i < 3) c.m.Progress(phones, 3 - i);
            if (first != null) c.runner.onEnter = first.StartRinging;
        }

        static void Bottom(Ctx c)
        {
            var mem = c.m.Add("Ordena los recuerdos de aquella noche");
            var conf = c.m.Add("Confiésate ante los espejos", 3);
            var stone = c.m.Add("Toma la Piedra Filosofal");
            var boss = ReflectionBoss.Create(c.builder, c.level);
            boss.MemoriesRecalled += () => c.m.Progress(mem);
            boss.Confessed += () => c.m.Progress(conf);
            boss.Accepted += () => c.m.Progress(stone);
        }

        // ---------------------------------------------------------------- placement

        /// <summary>
        /// Up to <paramref name="count"/> cells in <paramref name="zone"/>, spread
        /// out: dead ends first (farthest from the entrance), then other floor
        /// cells. Picked cells and their mouths become protected.
        /// </summary>
        static List<Vector2Int> Pick(Ctx c, int zone, int count)
        {
            var res = c.level.Result;
            var dist = Distances(res.Map, res.Entrance);
            var candidates = new List<Vector2Int>();
            foreach (var d in res.DeadEnds)
                if (MazeCarver.ZoneAt(res, d) == zone && !c.level.Protected.Contains(d) && res.Map[d.x, d.y] != Cell.Crawl) candidates.Add(d);
            candidates.Sort((a, b) => dist[b.x, b.y].CompareTo(dist[a.x, a.y]));

            var picked = new List<Vector2Int>();
            foreach (int minSpacing in new[] { 8, 4, 0 })
            {
                foreach (var d in candidates)
                {
                    if (picked.Count >= count) break;
                    if (picked.Contains(d)) continue;
                    bool spaced = true;
                    foreach (var p in picked) if (Mathf.Abs(p.x - d.x) + Mathf.Abs(p.y - d.y) < minSpacing) spaced = false;
                    if (spaced) picked.Add(d);
                }
                if (picked.Count >= count) break;
            }
            // Fallback: far floor cells of the zone (rare, small zones).
            if (picked.Count < count)
            {
                var floor = new List<Vector2Int>();
                for (int y = 0; y < res.Map.Height; y++)
                for (int x = 0; x < res.Map.Width; x++)
                {
                    var p = new Vector2Int(x, y);
                    var cell = res.Map[x, y];
                    if ((cell == Cell.Floor || cell == Cell.Chamber) && MazeCarver.ZoneAt(res, p) == zone && !c.level.Protected.Contains(p) && !picked.Contains(p))
                        floor.Add(p);
                }
                floor.Sort((a, b) => dist[b.x, b.y].CompareTo(dist[a.x, a.y]));
                for (int i = 0; i < floor.Count && picked.Count < count; i += 5) picked.Add(floor[i]);
            }
            foreach (var p in picked) { c.level.Protected.Add(p); c.level.Protected.Add(Mouth(res.Map, p)); }
            return picked;
        }

        /// <summary>The walkable neighbour of a dead end (where you stand to face it).</summary>
        static Vector2Int Mouth(GridMap map, Vector2Int c)
        {
            foreach (var d in Dirs) if (map.IsWalkable(c.x + d.x, c.y + d.y)) return c + d;
            return c;
        }

        /// <summary>Direction from the cell centre to the wall that faces whoever walks in.</summary>
        static Vector3 EndWall(GridMap map, Vector2Int c)
        {
            var open = Mouth(map, c) - c;
            if (open == Vector2Int.zero)
                foreach (var d in Dirs) if (!map.IsWalkable(c.x + d.x, c.y + d.y)) { open = -d; break; }
            return new Vector3(-open.x, 0f, -open.y);
        }

        static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        static int[,] Distances(GridMap map, Vector2Int from)
        {
            var d = new int[map.Width, map.Height];
            for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++) d[x, y] = -1;
            var q = new Queue<Vector2Int>();
            d[from.x, from.y] = 0;
            q.Enqueue(from);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var dir in Dirs)
                {
                    var n = p + dir;
                    if (!map.IsWalkable(n.x, n.y) || d[n.x, n.y] >= 0) continue;
                    d[n.x, n.y] = d[p.x, p.y] + 1;
                    q.Enqueue(n);
                }
            }
            return d;
        }
    }
}
