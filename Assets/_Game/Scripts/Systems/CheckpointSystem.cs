using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Automatic mid-level checkpoints (safe zones). Each level gets a few
    /// markers spread along the way from the entrance to the exit; how many
    /// depends on the difficulty (Explorador 3, Normal 2, Descenso 1; the final
    /// chamber always 1). Walking into one saves the exact position, the level
    /// seed, objective progress and diary objects in a sidecar file
    /// (<c>save_N.checkpoint.json</c>) next to the slot save.
    ///
    /// Hooks: <see cref="CatacombsBuilder.Build"/> → <see cref="ApplyPendingSeed"/>;
    /// <see cref="LevelDirector"/> → <see cref="Populate"/> (before the zombies, so
    /// none spawn on a safe zone) and <see cref="Restore"/>; a new game →
    /// <see cref="Clear"/>.
    /// </summary>
    public static class CheckpointSystem
    {
        static CatacombsBuilder _populatedBuilder;

        /// <summary>Markers ignore the player until then (just respawned on one).</summary>
        public static float SuppressUntil { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _populatedBuilder = null; SuppressUntil = 0f; }

        public static int CountFor(Difficulty d) => d switch
        {
            Difficulty.Explorador => 3,
            Difficulty.Descenso => 1,
            _ => 2,
        };

        static string RecordPath(int slot) => Path.Combine(Application.persistentDataPath, $"save_{slot + 1}.checkpoint.json");

        // ------------------------------------------------------------------ hooks

        /// <summary>Rebuild the same layout the checkpoint was saved in.</summary>
        public static void ApplyPendingSeed(CatacombsBuilder builder)
        {
            if (builder == null || SaveSystem.Pending == null) return;
            var r = Matching(SaveSystem.Pending);
            if (r == null) return;
            builder.seed = r.seed;
            builder.randomizeSeedOnBuild = false;
        }

        /// <summary>Place the markers of every level and protect a 3×3 pocket around each.</summary>
        public static void Populate(CatacombsBuilder builder)
        {
            if (builder == null || builder.Levels == null || builder == _populatedBuilder) return;
            _populatedBuilder = builder;
            SuppressUntil = 0f;
            int perLevel = CountFor(GameSettings.Current);
            foreach (var level in builder.Levels)
            {
                if (level?.Go == null || level.Result?.Map == null) continue;
                int count = level.Zone == ZoneKind.TheBottom ? 1 : perLevel;
                var cells = ChooseCells(level, count);
                for (int i = 0; i < cells.Count; i++) CreateMarker(builder, level, cells[i], i);
            }
        }

        /// <summary>Save the slot (as a level checkpoint) plus the exact point and progress.</summary>
        public static void SaveAt(CheckpointMarker marker)
        {
            if (marker == null || marker.builder == null) return;
            try
            {
                int level = marker.levelIndex;
                SaveSystem.Checkpoint(marker.builder, level);
                var save = SaveSystem.Load(SaveSystem.ActiveSlot);
                if (save == null) return;

                var p = marker.transform.position;
                var record = new CheckpointRecord
                {
                    level = level,
                    x = p.x, y = p.y + marker.spawnHeight, z = p.z,
                    difficulty = (int)GameSettings.Current,
                    seed = marker.builder.seed,
                    marker = marker.markerIndex,
                    savedAt = save.savedAt,
                    zoneName = save.zoneName,
                };
                var objectives = Missions.For(level).Objectives;
                record.objectiveHave = new int[objectives.Count];
                for (int i = 0; i < objectives.Count; i++) record.objectiveHave[i] = objectives[i].Have;
                var items = new List<string>();
                if (Journal.HasInstance) items.AddRange(Journal.Instance.Items);
                record.itemNames = items.ToArray();

                File.WriteAllText(RecordPath(SaveSystem.ActiveSlot), JsonUtility.ToJson(record, true));
                marker.MarkSaved();
                HudMessage.Show("<size=18>Zona segura\nProgreso guardado</size>", 3.4f);
                GameAudio.Sting(0.18f);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CheckpointSystem] Could not save checkpoint: " + e.Message);
            }
        }

        /// <summary>
        /// After a normal save restore: if this slot has a checkpoint for the same
        /// save, put the player on it and bring back objectives, gates and items.
        /// </summary>
        public static void Restore(SaveData save, Transform player)
        {
            if (save == null || player == null) return;
            var r = Matching(save);
            if (r == null) return;
            var builder = UnityEngine.Object.FindAnyObjectByType<CatacombsBuilder>();
            if (builder == null || builder.seed != r.seed) return; // different layout: keep the entrance

            SuppressUntil = Time.time + 2.5f;
            DescentHatch.Teleport(player, new Vector3(r.x, r.y, r.z));
            Missions.For(r.level).Restore(r.objectiveHave); // reopens gates and the hatch
            RestoreItems(builder, r);
            HudMessage.Show("<size=18>Checkpoint restaurado</size>\n" + (r.zoneName ?? string.Empty));
        }

        /// <summary>Forget the slot's checkpoint (new game, deleted save).</summary>
        public static void Clear(int slot)
        {
            try { if (File.Exists(RecordPath(slot))) File.Delete(RecordPath(slot)); }
            catch (Exception e) { Debug.LogWarning("[CheckpointSystem] Could not clear checkpoint: " + e.Message); }
        }

        /// <summary>The slot's checkpoint, if it belongs to exactly this save.</summary>
        public static CheckpointRecord Matching(SaveData save)
        {
            var r = Load(SaveSystem.ActiveSlot);
            return r != null && r.version >= 1 && r.level == save.level && r.savedAt == save.savedAt ? r : null;
        }

        static CheckpointRecord Load(int slot)
        {
            try
            {
                string path = RecordPath(slot);
                return File.Exists(path) ? JsonUtility.FromJson<CheckpointRecord>(File.ReadAllText(path)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CheckpointSystem] Could not read checkpoint: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Put the collected objects back in the diary and remove them from the
        /// level, so they can't be picked up (and counted) twice.
        /// </summary>
        static void RestoreItems(CatacombsBuilder builder, CheckpointRecord r)
        {
            if (r.itemNames == null || r.itemNames.Length == 0) return;
            var inLevel = new List<MissionItem>(builder.Levels[r.level].Go.GetComponentsInChildren<MissionItem>());
            foreach (var name in r.itemNames)
            {
                if (string.IsNullOrEmpty(name)) continue;
                Journal.Instance.AddItem(name);
                int i = inLevel.FindIndex(it => it != null && it.itemName == name);
                if (i < 0) continue;
                UnityEngine.Object.Destroy(inLevel[i].gameObject);
                inLevel.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ placement

        /// <summary>
        /// Spread the markers along the route (25 %…82 % of the way), preferring
        /// open floor cells with at least 3 open sides; relax the rules if needed.
        /// </summary>
        static List<Vector2Int> ChooseCells(CatacombsBuilder.LevelRef level, int count)
        {
            var chosen = new List<Vector2Int>();
            var map = level.Result.Map;
            if (count <= 0) return chosen;

            var route = level.Result.MainPath;
            if (level.Zone == ZoneKind.TheBottom || route == null || route.Count < 2)
                route = ShortestRoute(map, level.Result.Entrance, level.Result.Exit);
            var reachable = BfsOrder(map, level.Result.Entrance, out var dist);
            int maxDist = 0;
            foreach (int d in dist) maxDist = Mathf.Max(maxDist, d);
            bool narrow = level.Zone == ZoneKind.NarrowPassage, flooded = level.Zone == ZoneKind.FloodedGallery;

            for (int i = 0; i < count; i++)
            {
                float frac = count == 1 ? 0.55f : Mathf.Lerp(0.25f, 0.82f, i / (float)(count - 1));
                if (level.Zone == ZoneKind.TheBottom) frac = 0.08f; // the boss room: right at its door

                bool ok = false;
                Vector2Int cell = default;
                for (int pass = 0; pass < 3 && !ok; pass++)
                {
                    var rule = new Rule
                    {
                        minOpen = pass == 0 ? 3 : 2,
                        water = pass >= 2 || (flooded && pass >= 1),
                        crawl = narrow || pass >= 2,
                    };
                    ok = PickAlongRoute(map, level, route, chosen, frac, rule, out cell)
                         || PickByDistance(map, level, reachable, dist, chosen, frac, maxDist, rule, out cell);
                }
                if (!ok) ok = PickByDistance(map, level, reachable, dist, chosen, frac, maxDist,
                                             new Rule { minOpen = 1, water = true, crawl = true }, out cell);
                if (!ok) continue;
                chosen.Add(cell);
                ProtectPocket(level, cell);
            }
            return chosen;
        }

        struct Rule { public int minOpen; public bool water, crawl; }

        static bool PickAlongRoute(GridMap map, CatacombsBuilder.LevelRef level, List<Vector2Int> route,
                                   List<Vector2Int> chosen, float frac, Rule rule, out Vector2Int cell)
        {
            cell = default;
            if (route == null || route.Count < 3) return false;
            int target = Mathf.Clamp(Mathf.RoundToInt((route.Count - 1) * frac), 1, route.Count - 2);
            int best = int.MaxValue;
            for (int i = 1; i < route.Count - 1; i++)
            {
                int off = Mathf.Abs(i - target);
                if (off > 12 || !Acceptable(map, level, route[i], chosen, rule)) continue;
                int score = off * 10 + (OpenSides(map, route[i]) < 3 ? 3 : 0) + (map[route[i].x, route[i].y] == Cell.Water ? 6 : 0);
                if (score < best) { best = score; cell = route[i]; }
            }
            return best < int.MaxValue;
        }

        static bool PickByDistance(GridMap map, CatacombsBuilder.LevelRef level, List<Vector2Int> reachable, int[] dist,
                                   List<Vector2Int> chosen, float frac, int maxDist, Rule rule, out Vector2Int cell)
        {
            cell = default;
            int target = Mathf.RoundToInt(maxDist * frac);
            int best = int.MaxValue;
            foreach (var c in reachable)
            {
                if (!Acceptable(map, level, c, chosen, rule)) continue;
                int score = Mathf.Abs(dist[c.y * map.Width + c.x] - target) * 10 + (map[c.x, c.y] == Cell.Water ? 6 : 0);
                if (score < best) { best = score; cell = c; }
            }
            return best < int.MaxValue;
        }

        static bool Acceptable(GridMap map, CatacombsBuilder.LevelRef level, Vector2Int c, List<Vector2Int> chosen, Rule rule)
        {
            if (!map.InBounds(c.x, c.y) || c == level.Result.Entrance || c == level.Result.Exit || level.Protected.Contains(c))
                return false;
            var cell = map[c.x, c.y];
            bool usable = cell == Cell.Floor || cell == Cell.Chamber
                          || (cell == Cell.Water && rule.water) || (cell == Cell.Crawl && rule.crawl);
            if (!usable || OpenSides(map, c) < rule.minOpen) return false;
            foreach (var o in chosen)
                if (Mathf.Abs(o.x - c.x) + Mathf.Abs(o.y - c.y) < 4) return false;
            return true;
        }

        static void ProtectPocket(CatacombsBuilder.LevelRef level, Vector2Int center)
        {
            var map = level.Result.Map;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (map.IsWalkable(center.x + dx, center.y + dy)) level.Protected.Add(new Vector2Int(center.x + dx, center.y + dy));
        }

        static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        static int OpenSides(GridMap map, Vector2Int c)
        {
            int n = 0;
            foreach (var d in Dirs) if (map.IsWalkable(c.x + d.x, c.y + d.y)) n++;
            return n;
        }

        static List<Vector2Int> BfsOrder(GridMap map, Vector2Int start, out int[] dist)
        {
            dist = new int[map.Width * map.Height];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            var order = new List<Vector2Int>();
            if (!map.IsWalkable(start.x, start.y)) return order;
            var q = new Queue<Vector2Int>();
            dist[start.y * map.Width + start.x] = 0;
            q.Enqueue(start);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                order.Add(c);
                int d = dist[c.y * map.Width + c.x] + 1;
                foreach (var dir in Dirs)
                {
                    var n = c + dir;
                    if (!map.IsWalkable(n.x, n.y) || dist[n.y * map.Width + n.x] >= 0) continue;
                    dist[n.y * map.Width + n.x] = d;
                    q.Enqueue(n);
                }
            }
            return order;
        }

        static List<Vector2Int> ShortestRoute(GridMap map, Vector2Int from, Vector2Int to)
        {
            int w = map.Width;
            var prev = new int[w * map.Height];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            var q = new Queue<Vector2Int>();
            prev[from.y * w + from.x] = -1;
            q.Enqueue(from);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (c == to) break;
                foreach (var dir in Dirs)
                {
                    var n = c + dir;
                    if (!map.IsWalkable(n.x, n.y) || prev[n.y * w + n.x] != -2) continue;
                    prev[n.y * w + n.x] = c.y * w + c.x;
                    q.Enqueue(n);
                }
            }
            var route = new List<Vector2Int>();
            int k = to.y * w + to.x;
            if (prev[k] == -2) return route;
            for (; k >= 0; k = prev[k]) route.Add(new Vector2Int(k % w, k / w));
            route.Reverse();
            return route;
        }

        // ------------------------------------------------------------------ visuals

        static void CreateMarker(CatacombsBuilder builder, CatacombsBuilder.LevelRef level, Vector2Int cell, int index)
        {
            var kind = level.Result.Map[cell.x, cell.y];
            bool crawl = kind == Cell.Crawl;
            var go = new GameObject($"Checkpoint_{level.Index}_{index}");
            go.transform.SetParent(level.Go.transform, false);
            go.transform.localPosition = new Vector3((cell.x + 0.5f) * builder.cellSize,
                                                     kind == Cell.Water ? -builder.floodDepth : 0f,
                                                     (cell.y + 0.5f) * builder.cellSize);
            var marker = go.AddComponent<CheckpointMarker>();
            marker.builder = builder;
            marker.levelIndex = level.Index;
            marker.markerIndex = index;
            marker.spawnHeight = crawl ? 0.55f : 1.25f;

            // Stone base, iron post, a warm orb and a faint ring on the floor.
            float k = crawl ? 0.58f : 1f;
            var t = go.transform;
            RenderUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.08f * k, 0f), new Vector3(0.46f, 0.08f, 0.46f) * k, builder.rockMaterial);
            RenderUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.36f * k, 0f), new Vector3(0.1f, 0.28f, 0.1f) * k, builder.ironMaterial);
            marker.orb = RenderUtil.Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.74f * k, 0f), Vector3.one * (0.22f * k),
                                         Glass(new Color(1f, 0.73f, 0.34f, 0.92f))).GetComponent<Renderer>();
            marker.ring = RenderUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.02f, 0f), new Vector3(1.35f * k, 0.008f, 1.35f * k),
                                          Glass(new Color(0.86f, 0.74f, 0.42f, 0.5f))).GetComponent<Renderer>();
            marker.glow = RenderUtil.Glow(t, new Vector3(0f, 1.02f * k, 0f), new Color(1f, 0.72f, 0.38f), 7f * k, 2.2f);
            marker.baseGlowIntensity = 2.2f;
        }

        static Material Glass(Color c)
        {
            var m = RenderUtil.TransparentUnlit();
            if (m == null) return null;
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }
    }
}
