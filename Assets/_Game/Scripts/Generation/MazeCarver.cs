using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent.Generation
{
    /// <summary>How a maze level is shaped.</summary>
    public struct MazeOptions
    {
        public int Gates;          // locked gates on the main path: Gates + 1 zones
        public float Straightness; // 0..1 chance a corridor keeps its direction
        public float LoopChance;   // extra openings inside a zone (alternative routes)
        public int Rooms;          // small chambers carved around maze junctions
        public int RoomRadius;     // 1 = 3x3, 2 = 5x5
        public int ExitRoomRadius; // > 0 carves a chamber around the exit (puzzles)
        public int Niches;         // dead-end alcoves with a low ceiling, for hiding
        public Cell Corridor;      // Floor, Crawl...
        public float WaterChance;  // share of corridor cells turned to Water (patchy)
    }

    /// <summary>
    /// Carves a 1-cell-wide labyrinth (recursive backtracker on odd cells), then
    /// splits it into ordered zones with gates on the main path. Gates sit on
    /// corridor cells that are cut points of the perfect maze, and every later
    /// opening (loops, rooms, niches) is only allowed where it touches a single
    /// zone, so a closed gate can never be walked around.
    /// </summary>
    public static class MazeCarver
    {
        const int Unassigned = -1;
        const int GateIdBase = 1000; // ZoneOf for a gate cell = GateIdBase + gate index

        public static void Generate(GridMap map, RngXorShift rng, LevelResult r, MazeOptions o)
        {
            int nx = (map.Width - 1) / 2, ny = (map.Height - 1) / 2;
            Vector2Int Node(int i, int j) => new Vector2Int(1 + 2 * i, 1 + 2 * j);

            // --- 1. Perfect maze (spanning tree over the node lattice).
            var visited = new bool[nx, ny];
            var stack = new Stack<Vector2Int>();
            int si = 0, sj = ny / 2;
            stack.Push(new Vector2Int(si, sj));
            visited[si, sj] = true;
            map[Node(si, sj).x, Node(si, sj).y] = o.Corridor;
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            var lastDir = new Dictionary<Vector2Int, Vector2Int>();
            var options = new List<Vector2Int>(4);
            while (stack.Count > 0)
            {
                var cur = stack.Peek();
                options.Clear();
                foreach (var d in dirs)
                {
                    int a = cur.x + d.x, b = cur.y + d.y;
                    if (a >= 0 && b >= 0 && a < nx && b < ny && !visited[a, b]) options.Add(d);
                }
                if (options.Count == 0) { stack.Pop(); continue; }

                Vector2Int pick = options[rng.Range(0, options.Count)];
                if (lastDir.TryGetValue(cur, out var keep) && options.Contains(keep) && rng.Chance(o.Straightness))
                    pick = keep;

                var next = cur + pick;
                visited[next.x, next.y] = true;
                var cn = Node(cur.x, cur.y);
                map[cn.x + pick.x, cn.y + pick.y] = o.Corridor; // knock the wall between
                var nn = Node(next.x, next.y);
                map[nn.x, nn.y] = o.Corridor;
                lastDir[next] = pick;
                stack.Push(next);
            }

            // --- 2. Entrance on the west side, exit at the farthest point of the tree.
            r.Entrance = Node(si, sj);
            var dist = Bfs(map, r.Entrance, null);
            r.Exit = r.Entrance;
            for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (dist[x, y] > dist[r.Exit.x, r.Exit.y]) r.Exit = new Vector2Int(x, y);
            r.MainPath = PathTo(map, dist, r.Exit);

            // --- 3. Gates: straight corridor cells spread along the main path.
            var zoneOf = new int[map.Width * map.Height];
            for (int i = 0; i < zoneOf.Length; i++) zoneOf[i] = Unassigned;
            r.ZoneOf = zoneOf;
            var gateSet = new HashSet<Vector2Int>();
            for (int g = 0; g < o.Gates; g++)
            {
                int want = Mathf.RoundToInt(r.MainPath.Count * (g + 1f) / (o.Gates + 1f));
                for (int k = 0; k < r.MainPath.Count; k++)
                {
                    int idx = want + ((k & 1) == 0 ? k / 2 : -(k / 2 + 1));
                    if (idx <= 2 || idx >= r.MainPath.Count - 3) continue;
                    var c = r.MainPath[idx];
                    if (!IsStraight(map, c)) continue;
                    if (gateSet.Contains(c) || NearAny(c, gateSet, 4)) continue;
                    gateSet.Add(c);
                    break;
                }
            }
            // Order gates along the path and label zones: crossing gate k leads to zone k+1.
            var pathIndex = new Dictionary<Vector2Int, int>();
            for (int i = 0; i < r.MainPath.Count; i++) pathIndex[r.MainPath[i]] = i;
            var gates = new List<Vector2Int>(gateSet);
            gates.Sort((a, b) => pathIndex[a].CompareTo(pathIndex[b]));
            r.Gates = gates;
            for (int g = 0; g < gates.Count; g++) zoneOf[Index(map, gates[g])] = GateIdBase + g;

            int zone = 0;
            Flood(map, zoneOf, r.Entrance, zone);
            for (int g = 0; g < gates.Count; g++)
            {
                int after = pathIndex[gates[g]] + 1;
                Flood(map, zoneOf, r.MainPath[after], ++zone);
            }
            r.ZoneCount = zone + 1;

            // --- 4. Openings that never bridge two zones.
            // Loops: knock out walls between two cells of the same zone.
            for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
            {
                bool wallBetween = map[x, y] == Cell.Rock && ((x & 1) != (y & 1));
                if (!wallBetween || !rng.Chance(o.LoopChance)) continue;
                TryOpen(map, zoneOf, new Vector2Int(x, y), o.Corridor, requireTwoSides: true);
            }

            // Rooms around random junction nodes (never on gates or the entrance).
            r.Rooms = new List<RectInt2>();
            for (int n = 0, guard = 0; n < o.Rooms && guard < 200; guard++)
            {
                var c = Node(rng.Range(1, nx - 1), rng.Range(1, ny - 1));
                if (Manhattan(c, r.Entrance) < 6 || NearAny(c, gateSet, o.RoomRadius + 2)) continue;
                if (CarveRoom(map, zoneOf, c, o.RoomRadius, r)) n++;
            }
            if (o.ExitRoomRadius > 0) CarveRoom(map, zoneOf, r.Exit, o.ExitRoomRadius, r);

            // --- 5. Flooding (patchy water in corridors), then dead ends.
            if (o.WaterChance > 0f)
            {
                int noiseSeed = (int)rng.NextUInt();
                for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (map[x, y] != o.Corridor) continue;
                    if (SmoothNoise(x * 0.2f, y * 0.2f, noiseSeed) < o.WaterChance) map[x, y] = Cell.Water;
                }
            }

            r.DeadEnds = new List<Vector2Int>();
            for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
            {
                var c = new Vector2Int(x, y);
                if (!map.IsWalkable(x, y) || c == r.Entrance || c == r.Exit || gateSet.Contains(c)) continue;
                if (OpenNeighbours(map, c) == 1) r.DeadEnds.Add(c);
            }

            // --- 6. Niches: some dead-end tips get a low ceiling, an alcove to hide in.
            // A reserve of dead ends stays free for mission props.
            const int ReservedDeadEnds = 8;
            r.Niches = new List<Vector2Int>();
            for (int n = 0; n < o.Niches && r.DeadEnds.Count > ReservedDeadEnds; n++)
            {
                int i = rng.Range(0, r.DeadEnds.Count);
                var c = r.DeadEnds[i];
                r.DeadEnds.RemoveAt(i);
                if (map[c.x, c.y] == Cell.Water) { n--; continue; }
                map[c.x, c.y] = Cell.Crawl;
                r.Niches.Add(c);
            }
        }

        /// <summary>Zone of a cell (-1 rock/unknown). Gate cells report the zone they lead out of.</summary>
        public static int ZoneAt(LevelResult r, Vector2Int c)
        {
            if (r.ZoneOf == null || !r.Map.InBounds(c.x, c.y)) return 0;
            int z = r.ZoneOf[c.y * r.Map.Width + c.x];
            return z >= GateIdBase ? z - GateIdBase : z;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Seeded value noise in [0,1], smooth between integer lattice points.</summary>
        static float SmoothNoise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed);
            float c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        static bool CarveRoom(GridMap map, int[] zoneOf, Vector2Int c, int radius, LevelResult r)
        {
            int zone = zoneOf[Index(map, c)];
            if (zone < 0 || zone >= GateIdBase) return false;
            int carved = 0;
            for (int y = c.y - radius; y <= c.y + radius; y++)
            for (int x = c.x - radius; x <= c.x + radius; x++)
            {
                if (x < 1 || y < 1 || x >= map.Width - 1 || y >= map.Height - 1) continue;
                var p = new Vector2Int(x, y);
                if (map[x, y] == Cell.Rock && !TryOpen(map, zoneOf, p, Cell.Chamber, requireTwoSides: false)) continue;
                if (map[x, y] != Cell.Rock && zoneOf[Index(map, p)] == zone) { if (map[x, y] != Cell.Chamber) map[x, y] = Cell.Chamber; carved++; }
            }
            if (carved == 0) return false;
            r.Rooms.Add(new RectInt2(c.x - radius, c.y - radius, radius * 2 + 1, radius * 2 + 1));
            return true;
        }

        /// <summary>
        /// Open a rock cell only if every walkable cell around it (8-neighbourhood)
        /// belongs to one zone; that zone is then assigned to it.
        /// </summary>
        static bool TryOpen(GridMap map, int[] zoneOf, Vector2Int p, Cell as_, bool requireTwoSides)
        {
            int zone = Unassigned, sides = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int x = p.x + dx, y = p.y + dy;
                if (!map.InBounds(x, y) || !map.IsWalkable(x, y)) continue;
                int z = zoneOf[y * map.Width + x];
                if (z == Unassigned) continue;
                if (z >= GateIdBase) return false;
                if (zone != Unassigned && z != zone) return false;
                zone = z;
                if (dx == 0 || dy == 0) sides++;
            }
            if (zone == Unassigned || (requireTwoSides && sides < 2)) return false;
            map[p.x, p.y] = as_;
            zoneOf[Index(map, p)] = zone;
            return true;
        }

        static void Flood(GridMap map, int[] zoneOf, Vector2Int start, int zone)
        {
            var q = new Queue<Vector2Int>();
            if (zoneOf[Index(map, start)] != Unassigned) return;
            zoneOf[Index(map, start)] = zone;
            q.Enqueue(start);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var n in Neighbours(p))
                {
                    if (!map.IsWalkable(n.x, n.y)) continue;
                    int i = Index(map, n);
                    if (zoneOf[i] != Unassigned) continue;
                    zoneOf[i] = zone;
                    q.Enqueue(n);
                }
            }
        }

        static int[,] Bfs(GridMap map, Vector2Int from, HashSet<Vector2Int> blocked)
        {
            var d = new int[map.Width, map.Height];
            for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++) d[x, y] = -1;
            var q = new Queue<Vector2Int>();
            d[from.x, from.y] = 0;
            q.Enqueue(from);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var n in Neighbours(p))
                {
                    if (!map.IsWalkable(n.x, n.y) || d[n.x, n.y] >= 0) continue;
                    if (blocked != null && blocked.Contains(n)) continue;
                    d[n.x, n.y] = d[p.x, p.y] + 1;
                    q.Enqueue(n);
                }
            }
            return d;
        }

        static List<Vector2Int> PathTo(GridMap map, int[,] dist, Vector2Int to)
        {
            var path = new List<Vector2Int> { to };
            var cur = to;
            while (dist[cur.x, cur.y] > 0)
            {
                foreach (var n in Neighbours(cur))
                    if (map.InBounds(n.x, n.y) && dist[n.x, n.y] == dist[cur.x, cur.y] - 1) { cur = n; break; }
                path.Add(cur);
            }
            path.Reverse();
            return path;
        }

        static bool IsStraight(GridMap map, Vector2Int c)
        {
            bool h = map.IsWalkable(c.x - 1, c.y) && map.IsWalkable(c.x + 1, c.y);
            bool v = map.IsWalkable(c.x, c.y - 1) && map.IsWalkable(c.x, c.y + 1);
            return OpenNeighbours(map, c) == 2 && (h || v)
                   && !map.IsWalkable(c.x - 1, c.y - 1) && !map.IsWalkable(c.x + 1, c.y + 1)
                   && !map.IsWalkable(c.x - 1, c.y + 1) && !map.IsWalkable(c.x + 1, c.y - 1);
        }

        static int OpenNeighbours(GridMap map, Vector2Int c)
        {
            int n = 0;
            foreach (var p in Neighbours(c)) if (map.IsWalkable(p.x, p.y)) n++;
            return n;
        }

        static bool NearAny(Vector2Int c, HashSet<Vector2Int> set, int radius)
        {
            foreach (var s in set) if (Manhattan(c, s) <= radius) return true;
            return false;
        }

        static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        static int Index(GridMap map, Vector2Int p) => p.y * map.Width + p.x;

        static IEnumerable<Vector2Int> Neighbours(Vector2Int p)
        {
            yield return new Vector2Int(p.x + 1, p.y);
            yield return new Vector2Int(p.x - 1, p.y);
            yield return new Vector2Int(p.x, p.y + 1);
            yield return new Vector2Int(p.x, p.y - 1);
        }
    }
}
