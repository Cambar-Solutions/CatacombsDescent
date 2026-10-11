#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Headless diagnostic for the "collapse behind the player" mechanic. Builds
    /// the catacombs, walks a path along the first level's real tunnel cells, and
    /// drives the exact same collapse logic the DescentDirector uses — then
    /// reports how many cave-in blocks were produced. Lets us verify the sealing
    /// from the CLI without opening the editor or entering Play mode.
    ///
    ///   unity run . -- -executeMethod CatacombsDescent.EditorTools.CollapseProbe.Run
    /// </summary>
    public static class CollapseProbe
    {
        public static void Run()
        {
            try
            {
                int made = Probe();
                Debug.Log($"[CollapseProbe] RESULT collapses={made}");
                EditorApplication.Exit(made > 0 ? 0 : 2);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[CollapseProbe] FAILED: " + e);
                EditorApplication.Exit(1);
            }
        }

        static int Probe()
        {
            var go = new GameObject("ProbeCatacombs");
            var builder = go.AddComponent<CatacombsBuilder>();
            builder.scatterProps = false; // geometry only, faster
            builder.Build();

            if (builder.Levels.Count == 0)
            {
                Debug.LogError("[CollapseProbe] no levels built");
                return 0;
            }

            Debug.Log($"[CollapseProbe] FaceSpots={builder.FaceSpots.Count} (with props off)");

            var lvl = builder.Levels[0];
            var map = lvl.Result.Map;

            // Trace an actual walkable path across level 0, entrance -> exit, by
            // greedy 4-neighbour stepping toward the exit through walkable cells.
            var path = TracePath(map, lvl.Result.Entrance, lvl.Result.Exit);
            Debug.Log($"[CollapseProbe] level0 zone={lvl.Zone} pathCells={path.Count} " +
                      $"entrance={lvl.Result.Entrance} exit={lvl.Result.Exit}");

            // Replicate DescentDirector.UpdateTrail against this path.
            const int trailLength = 6;
            var trail = new List<Vector2Int>();
            int collapses = 0;
            foreach (var cell in path)
            {
                trail.Add(cell);
                while (trail.Count > trailLength)
                {
                    var old = trail[0];
                    trail.RemoveAt(0);
                    if (Mathf.Abs(old.x - cell.x) + Mathf.Abs(old.y - cell.y) <= 1) continue;
                    if (builder.CollapseCell(0, old)) collapses++;
                }
            }

            // Also sanity-check the world->cell round trip on the entrance.
            Vector3 entranceWorld = new Vector3(
                (lvl.Result.Entrance.x + 0.5f) * builder.cellSize,
                lvl.TopY + 1f,
                (lvl.Result.Entrance.y + 0.5f) * builder.cellSize);
            var rt = builder.WorldToCell(entranceWorld);
            Debug.Log($"[CollapseProbe] roundtrip entrance {lvl.Result.Entrance} -> world {entranceWorld} -> cell {rt}");

            Object.DestroyImmediate(go);
            return collapses;
        }

        // Greedy path from a to b through walkable cells (enough to exercise the
        // collapse logic; not a perfect shortest path).
        static List<Vector2Int> TracePath(GridMap map, Vector2Int a, Vector2Int b)
        {
            var path = new List<Vector2Int>();
            var seen = new HashSet<Vector2Int>();
            var cur = a;
            path.Add(cur); seen.Add(cur);
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

            for (int step = 0; step < map.Width * map.Height; step++)
            {
                if (cur == b) break;
                Vector2Int best = cur;
                int bestD = int.MaxValue;
                foreach (var d in dirs)
                {
                    var n = cur + d;
                    if (!map.InBounds(n.x, n.y) || !map.IsWalkable(n.x, n.y) || seen.Contains(n)) continue;
                    int dist = Mathf.Abs(n.x - b.x) + Mathf.Abs(n.y - b.y);
                    if (dist < bestD) { bestD = dist; best = n; }
                }
                if (best == cur) break; // stuck (dead end) — enough for the probe
                cur = best; path.Add(cur); seen.Add(cur);
            }
            return path;
        }
    }
}
#endif
