using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Populates the built catacombs with the GDD's gameplay objects once the
    /// level registry exists: a <see cref="DescentHatch"/> at every exit, the
    /// alchemical puzzle that locks the Cámara de Flamel, and the Flamel notes
    /// and story fragments. It also adds the player-side components
    /// (<see cref="PlayerInteractor"/>). It bootstraps itself on scene load, so
    /// the saved scene does not need regenerating.
    /// </summary>
    [DefaultExecutionOrder(50)] // after DescentDirector (0), which builds Levels
    public sealed class LevelDirector : MonoBehaviour
    {
        public CatacombsBuilder builder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstalled();

        // The first scene (and the scene already open when the editor enters
        // Play mode) does not always raise sceneLoaded; this covers it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureInstalled()
        {
            if (FindAnyObjectByType<CatacombsBuilder>() == null) return;
            if (FindAnyObjectByType<LevelDirector>() != null) return;
            new GameObject("LevelDirector").AddComponent<LevelDirector>();
        }

        void Start()
        {
            if (builder == null) builder = FindAnyObjectByType<CatacombsBuilder>();
            if (builder == null) return;
            if (builder.Levels.Count == 0) builder.Build();
            Missions.Clear(); // a fresh scene starts every level's missions over
            NavMeshBaker.Bake(builder); // level geometry only: gates and props carve or stay out

            var player = GameObject.FindWithTag("Player");
            if (player != null && player.GetComponent<PlayerInteractor>() == null)
                player.AddComponent<PlayerInteractor>();
            if (player != null && player.GetComponent<Stamina>() == null)
                player.AddComponent<Stamina>();
            if (player != null && player.GetComponent<CameraFeel>() == null)
                player.AddComponent<CameraFeel>();
            if (player != null && player.GetComponent<GameAudio>() == null)
                player.AddComponent<GameAudio>();
            if (player != null && player.GetComponent<LampDust>() == null)
                player.AddComponent<LampDust>();
            if (player != null && player.GetComponent<TensionFx>() == null)
                player.AddComponent<TensionFx>();
            if (player != null && player.GetComponent<ScareDirector>() == null)
                player.AddComponent<ScareDirector>();
            if (FindAnyObjectByType<ObjectiveHud>() == null)
                gameObject.AddComponent<ObjectiveHud>();
            if (FindAnyObjectByType<Minimap>() == null)
                gameObject.AddComponent<Minimap>();
            if (FindAnyObjectByType<SanityEffects>() == null)
                gameObject.AddComponent<SanityEffects>();

            Populate();

            var save = SaveSystem.Pending;
            SaveSystem.Pending = null;
            if (save != null) GameSettings.Current = (Difficulty)Mathf.Clamp(save.difficulty, 0, 2);
            GameSettings.Apply();
            CheckpointSystem.Populate(builder); // before the zombies: none spawn on a safe zone
            ZombieDirector.Populate(builder); // after the difficulty is known
            GameManager.OnStateChanged += OnGameState;
            if (save != null && player != null) ApplySave(save, player.transform);
        }

        void OnDestroy() => GameManager.OnStateChanged -= OnGameState;

        /// <summary>Descenso with permadeath: dying erases the run (GDD §20).</summary>
        static void OnGameState(GameState s)
        {
            if (s == GameState.GameOver && GameSettings.Current == Difficulty.Descenso && GameSettings.Permadeath)
                SaveSystem.Delete(SaveSystem.ActiveSlot);
        }

        /// <summary>
        /// Resume from a checkpoint: drop the player at the saved level's
        /// entrance and restore oil, sanity and collected notes. Checkpoints are
        /// safe zones, so oil and sanity get a floor to avoid respawning into an
        /// instant second death.
        /// </summary>
        void ApplySave(SaveData save, Transform player)
        {
            int level = Mathf.Clamp(save.level, 0, builder.Levels.Count - 1);
            if (level > 0)
            {
                float cs = builder.cellSize;
                DescentHatch.Teleport(player, builder.Levels[level].EntranceWorld + new Vector3(cs * 0.5f, 1.2f, cs * 0.5f));
            }

            var lamp = FindAnyObjectByType<OilLamp>();
            if (lamp != null) lamp.oil = Mathf.Max(save.oil, 0.35f);
            var sanity = FindAnyObjectByType<SanitySystem>();
            if (sanity != null) sanity.sanity = Mathf.Max(save.sanity, 0.6f);

            var collected = new HashSet<string>();
            int count = Mathf.Min(save.noteTitles.Count, save.noteBodies.Count);
            for (int i = 0; i < count; i++)
            {
                Journal.Instance.AddSilently(new NoteData(save.noteTitles[i], save.noteBodies[i]));
                collected.Add(save.noteTitles[i]);
            }
            foreach (var note in FindObjectsByType<FlamelNote>(FindObjectsSortMode.None))
                if (collected.Contains(note.title)) Destroy(note.gameObject);
            foreach (var relic in FindObjectsByType<Relic>(FindObjectsSortMode.None))
                if (collected.Contains("Reliquia: " + relic.title)) Destroy(relic.gameObject);

            HudMessage.Show(LevelNames.Get(builder.Levels[level].Zone), 4f);
            CheckpointSystem.Restore(save, player); // mid-level safe zone, if this save has one
        }

        void Populate()
        {
            var levels = builder.Levels;
            for (int i = 0; i < levels.Count; i++)
            {
                var level = levels[i];
                if (level == null || level.Go == null) continue;

                MissionDirector.Setup(builder, level, i);

                var notes = NoteLibrary.ForZone(level.Zone);
                for (int n = 0; n < notes.Count; n++)
                {
                    // Spread notes along the route: first one early, later ones deeper.
                    float frac = notes.Count == 1 ? 0.5f : Mathf.Lerp(0.2f, 0.75f, n / (float)(notes.Count - 1));
                    if (TryPickCell(level, frac, out var cell))
                    {
                        var local = new Vector3((cell.x + 0.5f) * builder.cellSize, 0.12f, (cell.y + 0.5f) * builder.cellSize);
                        FlamelNote.Create(level.Go.transform, local, notes[n], builder.candleMaterial);
                    }
                }

                PlaceHanged(level);
            }
        }

        /// <summary>
        /// Los Colgados (GDD §12): some hang over the main route (crossed by
        /// timing), one guards a secret dead end holding a relic (the reward).
        /// Difficulty rises with depth (GDD §20).
        /// </summary>
        void PlaceHanged(CatacombsBuilder.LevelRef level)
        {
            int onRoute;
            switch (level.Zone)
            {
                case ZoneKind.UpperCatacombs: onRoute = 0; break;
                case ZoneKind.FloodedGallery: onRoute = 1; break;
                case ZoneKind.InfernalLevels: onRoute = 2; break;
                default: return; // crawl ceilings, the puzzle room and the finale stay clear
            }

            var map = level.Result.Map;
            var route = ShortestRoute(map, level.Result.Entrance, level.Result.Exit);
            if (route.Count < 8) return;
            float cs = builder.cellSize;
            var used = new HashSet<Vector2Int>();

            Vector3 Local(Vector2Int c) => new Vector3((c.x + 0.5f) * cs, 0f, (c.y + 0.5f) * cs);

            for (int i = 0; i < onRoute; i++)
            {
                var c = route[Mathf.RoundToInt(route.Count * Mathf.Lerp(0.35f, 0.7f, onRoute == 1 ? 0.5f : i / (float)(onRoute - 1)))];
                if (level.Protected.Contains(c) || map[c.x, c.y] == Cell.Crawl) continue;
                HangedOne.Create(level.Go.transform, Local(c), level.Ceil, builder.clothMaterial, builder.clothMaterial);
                used.Add(c);
            }

            // Secret: a dead end at least 2 cells off the route, guarded at its mouth.
            var routeDist = DistanceFrom(map, route);
            Vector2Int best = default, mouth = default;
            int bestScore = int.MaxValue;
            for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var c = map[x, y];
                if (c != Cell.Floor && c != Cell.Chamber && c != Cell.Water) continue;
                if (level.Protected.Contains(new Vector2Int(x, y))) continue;
                int rd = routeDist[y * map.Width + x];
                if (rd < 2) continue;
                int open = 0; Vector2Int nb = default;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (map.IsWalkable(nx, ny)) { open++; nb = new Vector2Int(nx, ny); }
                }
                if (open != 1 || map[nb.x, nb.y] == Cell.Crawl) continue;
                // Close to the route so it is discoverable, but clearly a side passage.
                int score = Mathf.Abs(rd - 3);
                if (score < bestScore) { bestScore = score; best = new Vector2Int(x, y); mouth = nb; }
            }
            if (bestScore == int.MaxValue) return;

            HangedOne.Create(level.Go.transform, Local(mouth), level.Ceil, builder.clothMaterial, builder.clothMaterial);
            float floorY = map[best.x, best.y] == Cell.Water ? -builder.floodDepth : 0f;
            Relic.Create(level.Go.transform, Local(best) + Vector3.up * floorY, NoteLibrary.RelicFor(level.Zone), builder.candleMaterial);
            level.Protected.Add(best);
            level.Protected.Add(mouth);
        }

        static List<Vector2Int> ShortestRoute(GridMap map, Vector2Int from, Vector2Int to)
        {
            var prev = new int[map.Width * map.Height];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);
            prev[from.y * map.Width + from.x] = -1;
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                if (p == to) break;
                for (int d = 0; d < 4; d++)
                {
                    int nx = p.x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = p.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (!map.IsWalkable(nx, ny)) continue;
                    int i = ny * map.Width + nx;
                    if (prev[i] != -2) continue;
                    prev[i] = p.y * map.Width + p.x;
                    q.Enqueue(new Vector2Int(nx, ny));
                }
            }
            var path = new List<Vector2Int>();
            int cur = to.y * map.Width + to.x;
            if (prev[cur] == -2) return path;
            while (cur >= 0) { path.Add(new Vector2Int(cur % map.Width, cur / map.Width)); cur = prev[cur]; }
            path.Reverse();
            return path;
        }

        static int[] DistanceFrom(GridMap map, List<Vector2Int> sources)
        {
            var dist = new int[map.Width * map.Height];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            var q = new Queue<Vector2Int>();
            foreach (var s in sources) { dist[s.y * map.Width + s.x] = 0; q.Enqueue(s); }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                int d0 = dist[p.y * map.Width + p.x];
                for (int d = 0; d < 4; d++)
                {
                    int nx = p.x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = p.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (!map.IsWalkable(nx, ny)) continue;
                    int i = ny * map.Width + nx;
                    if (dist[i] >= 0) continue;
                    dist[i] = d0 + 1;
                    q.Enqueue(new Vector2Int(nx, ny));
                }
            }
            for (int i = 0; i < dist.Length; i++) if (dist[i] < 0) dist[i] = int.MaxValue;
            return dist;
        }

        /// <summary>
        /// A floor cell whose walking distance from the entrance is about
        /// <paramref name="frac"/> of the farthest reachable cell.
        /// </summary>
        static bool TryPickCell(CatacombsBuilder.LevelRef level, float frac, out Vector2Int cell)
        {
            var map = level.Result.Map;
            var start = level.Result.Entrance;
            var dist = new int[map.Width * map.Height];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;

            var order = new List<Vector2Int>();
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);
            dist[start.y * map.Width + start.x] = 0;
            int max = 0;
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                order.Add(p);
                int d0 = dist[p.y * map.Width + p.x];
                max = Mathf.Max(max, d0);
                for (int d = 0; d < 4; d++)
                {
                    int nx = p.x + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int ny = p.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (!map.IsWalkable(nx, ny)) continue;
                    int i = ny * map.Width + nx;
                    if (dist[i] >= 0) continue;
                    dist[i] = d0 + 1;
                    q.Enqueue(new Vector2Int(nx, ny));
                }
            }

            int want = Mathf.RoundToInt(max * frac);
            cell = default;
            int best = int.MaxValue;
            foreach (var p in order)
            {
                var c = map[p.x, p.y];
                if (c != Cell.Floor && c != Cell.Chamber && c != Cell.Crawl) continue;
                if (level.Protected.Contains(p)) continue;
                int diff = Mathf.Abs(dist[p.y * map.Width + p.x] - want);
                if (diff < best) { best = diff; cell = p; }
            }
            return best != int.MaxValue;
        }
    }

    /// <summary>The notes and story fragments placed in each GDD area (§8, §9, §18).</summary>
    public static class NoteLibrary
    {
        /// <summary>The relic guarded by Los Colgados in each level that has one.</summary>
        public static NoteData RelicFor(ZoneKind zone)
        {
            switch (zone)
            {
                case ZoneKind.UpperCatacombs:
                    return new NoteData("El reloj de papá",
                        "Su reloj de bolsillo, parado a las 3:12. La hora en que murió.\n\nNo sé cómo llegó aquí abajo. Lo traía puesto en el funeral.");
                case ZoneKind.FloodedGallery:
                    return new NoteData("Medalla de natación",
                        "\"Tom Hughes — 1er lugar, 1992\". George nunca nos dijo el nombre de su hermano.\n\nLa medalla está seca. Todo lo demás aquí gotea.");
                case ZoneKind.InfernalLevels:
                    return new NoteData("Mi teléfono",
                        "Es mi teléfono. Lo tengo en el bolsillo y, a la vez, aquí en la piedra.\n\nPantalla: \"1 llamada perdida — Papá\".");
                default:
                    return new NoteData("Reliquia", "Un objeto que no debería estar aquí.");
            }
        }

        public static List<NoteData> ForZone(ZoneKind zone)
        {
            var list = new List<NoteData>();
            switch (zone)
            {
                case ZoneKind.UpperCatacombs:
                    list.Add(new NoteData("Diario de Scarlett — Día 1",
                        "Entramos por la boca de servicio de Denfert-Rochereau. Seis millones de muertos en las paredes, y ninguno me mira tanto como la foto de papá que llevo en el bolsillo.\n\n" +
                        "Él estaba seguro: Flamel escondió la Piedra bajo París. Voy a terminar lo que él empezó."));
                    list.Add(new NoteData("Inscripción en latín",
                        "\"Visita Interiora Terrae Rectificando Invenies Occultum Lapidem.\"\n\n" +
                        "George la traduce en voz baja: visita el interior de la tierra y, rectificando, hallarás la piedra oculta.\n\n" +
                        "La única forma de salir es hacia el fondo."));
                    break;

                case ZoneKind.FlamelChamber:
                    list.Add(new NoteData("Nota de Flamel — La Gran Obra",
                        "\"Lo que está abajo es como lo que está arriba, y lo que está arriba es como lo que está abajo.\"\n\n" +
                        "Escondí los cuatro ingredientes en los rincones del laberinto. El atanor solo arde si la Obra sigue su orden: " +
                        "primero la noche (Nigredo), luego la pureza (Albedo), después el oro (Citrinitas) y al final la sangre (Rubedo).\n\n" +
                        "Quien los eche al fuego en otro orden despertará a los que duermen aquí abajo."));
                    break;

                case ZoneKind.NarrowPassage:
                    list.Add(new NoteData("Diario de Scarlett — El teléfono",
                        "Papá me llamó la noche antes de morir. Vi su nombre en la pantalla y no contesté. Estaba cansada de sus teorías.\n\n" +
                        "Aquí abajo, en este agujero donde apenas cabe mi cuerpo, juraría que escucho sonar un teléfono."));
                    break;

                case ZoneKind.FloodedGallery:
                    list.Add(new NoteData("Cuaderno de George",
                        "Mi hermano se ahogó cuando teníamos once años. Yo estaba en la orilla.\n\n" +
                        "El agua de esta galería está demasiado quieta. Apaga la luz si oyes algo. No dejes que te vea."));
                    break;

                case ZoneKind.InfernalLevels:
                    list.Add(new NoteData("Inscripción sobre la puerta",
                        "\"Lasciate ogne speranza, voi ch'intrate.\"\n\n" +
                        "Las paredes ya no son de piedra. El fuego no calienta. Cada pasillo me devuelve algo que hice.\n\n" +
                        "Esto no es el infierno de Dante. Es el mío."));
                    break;

                case ZoneKind.TheBottom:
                    list.Add(new NoteData("Últimas palabras de Flamel",
                        "\"La Piedra no se encuentra: se acepta. Quien baja hasta el fondo de sí mismo y perdona lo que ve, puede volver a subir.\"\n\n" +
                        "Papá, no contesté. Lo siento."));
                    break;
            }
            return list;
        }
    }
}
