using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent.Generation
{
    /// <summary>
    /// Carves narrow, winding corridors that turn left/right as they advance,
    /// instead of wide open blobs. A digger walks in a heading, occasionally
    /// turning 90 degrees, and every so often forks a branch off to the side so
    /// the level reads as a maze of tunnels with intersections — not one room.
    ///
    /// Corridor width is controllable (and can shrink with depth for a
    /// claustrophobic "the tunnels close in" feel). This replaces the old
    /// Drunkard's-Walk-with-a-fat-brush approach for the organic zones.
    /// </summary>
    public static class WindingCorridors
    {
        // 4 cardinal headings; index matches Dir enum below.
        static readonly int[] Dx = { 0, 1, 0, -1 }; // N, E, S, W
        static readonly int[] Dy = { 1, 0, -1, 0 };

        struct Digger
        {
            public int X, Y, Dir, Life, Width;
        }

        /// <summary>
        /// Carve a network of winding corridors from a start heading toward a goal.
        /// </summary>
        /// <param name="map">Grid to carve (Rock = solid).</param>
        /// <param name="rng">Seeded RNG.</param>
        /// <param name="startX">Corridor origin.</param>
        /// <param name="startY">Corridor origin.</param>
        /// <param name="goalX">The digger drifts toward here so the level spans.</param>
        /// <param name="goalY">The digger drifts toward here so the level spans.</param>
        /// <param name="carve">Cell type to carve.</param>
        /// <param name="corridorWidth">1 = single-cell (tight), 2 = shoulder-width.</param>
        /// <param name="turnChance">Per-step chance to turn 90 degrees.</param>
        /// <param name="branchChance">Per-step chance to fork a side branch.</param>
        /// <returns>The final position of the main digger (used as the exit anchor).</returns>
        public static Vector2Int Carve(
            GridMap map, RngXorShift rng,
            int startX, int startY, int goalX, int goalY,
            Cell carve, int corridorWidth,
            float turnChance = 0.18f, float branchChance = 0.06f)
        {
            var diggers = new List<Digger>();
            int startDir = PickInitialDir(startX, startY, goalX, goalY, rng);

            var main = new Digger
            {
                X = Mathf.Clamp(startX, 2, map.Width - 3),
                Y = Mathf.Clamp(startY, 2, map.Height - 3),
                Dir = startDir,
                Life = (map.Width + map.Height) * 3,
                Width = corridorWidth
            };
            diggers.Add(main);

            Vector2Int mainEnd = new Vector2Int(main.X, main.Y);
            int guard = 0, maxSteps = map.Width * map.Height * 4;

            while (diggers.Count > 0 && guard++ < maxSteps)
            {
                for (int i = diggers.Count - 1; i >= 0; i--)
                {
                    var d = diggers[i];

                    Paint(map, d.X, d.Y, d.Width, carve);

                    // Decide heading for the next step.
                    if (rng.Chance(turnChance))
                        d.Dir = rng.Chance(0.5f) ? TurnLeft(d.Dir) : TurnRight(d.Dir);

                    // Gentle pull toward the goal so the network trends across
                    // the map (only the first/main digger cares about the goal).
                    bool isMain = i == 0;
                    if (isMain && rng.Chance(0.3f))
                        d.Dir = HeadingToward(d.X, d.Y, goalX, goalY, d.Dir);

                    int nx = d.X + Dx[d.Dir];
                    int ny = d.Y + Dy[d.Dir];

                    // Bounce off the border instead of dying at it.
                    if (nx <= 1 || ny <= 1 || nx >= map.Width - 2 || ny >= map.Height - 2)
                    {
                        d.Dir = TurnRight(TurnRight(d.Dir)); // reverse
                        nx = d.X + Dx[d.Dir];
                        ny = d.Y + Dy[d.Dir];
                    }

                    d.X = Mathf.Clamp(nx, 2, map.Width - 3);
                    d.Y = Mathf.Clamp(ny, 2, map.Height - 3);
                    d.Life--;

                    // Fork a side branch occasionally (turns off perpendicular).
                    if (diggers.Count < 12 && rng.Chance(branchChance))
                    {
                        var branch = new Digger
                        {
                            X = d.X, Y = d.Y,
                            Dir = rng.Chance(0.5f) ? TurnLeft(d.Dir) : TurnRight(d.Dir),
                            Life = d.Life / 2,
                            Width = Mathf.Max(1, d.Width) // branches stay tight
                        };
                        diggers.Add(branch);
                    }

                    if (isMain) mainEnd = new Vector2Int(d.X, d.Y);

                    if (d.Life <= 0) diggers.RemoveAt(i);
                    else diggers[i] = d;
                }
            }

            return mainEnd;
        }

        // Paint a corridor cross-section of the given width, centred on (cx,cy).
        // width 1 -> single cell; width 2 -> 2x2; width 3 -> 3x3, etc.
        static void Paint(GridMap map, int cx, int cy, int width, Cell carve)
        {
            int r = width / 2;
            int lo = -r;
            int hi = (width % 2 == 0) ? r - 1 : r; // even widths stay compact
            for (int dy = lo; dy <= hi; dy++)
            for (int dx = lo; dx <= hi; dx++)
            {
                int x = cx + dx, y = cy + dy;
                if (x > 0 && y > 0 && x < map.Width - 1 && y < map.Height - 1 && map[x, y] == Cell.Rock)
                    map[x, y] = carve;
            }
        }

        static int PickInitialDir(int sx, int sy, int gx, int gy, RngXorShift rng)
            => HeadingToward(sx, sy, gx, gy, rng.Range(0, 4));

        // Choose the cardinal heading that most reduces distance to the goal,
        // avoiding an immediate 180-degree reversal from the current heading.
        static int HeadingToward(int x, int y, int gx, int gy, int currentDir)
        {
            int dir;
            if (Mathf.Abs(gx - x) > Mathf.Abs(gy - y))
                dir = gx > x ? 1 : 3;       // E or W
            else
                dir = gy > y ? 0 : 2;       // N or S
            if (dir == TurnRight(TurnRight(currentDir))) return currentDir; // no reverse
            return dir;
        }

        static int TurnLeft(int dir) => (dir + 3) & 3;
        static int TurnRight(int dir) => (dir + 1) & 3;
    }
}
