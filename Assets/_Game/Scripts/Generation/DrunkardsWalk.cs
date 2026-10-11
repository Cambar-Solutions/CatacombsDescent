namespace CatacombsDescent.Generation
{
    /// <summary>
    /// Drunkard's Walk (a.k.a. random walk cave carving).
    /// A "digger" starts at a point and stumbles around carving Floor cells,
    /// occasionally biased toward a goal so tunnels trend in a direction.
    /// Classic technique for organic, connected cave/tunnel systems.
    /// </summary>
    public static class DrunkardsWalk
    {
        /// <param name="map">Grid to carve into (Rock = solid).</param>
        /// <param name="rng">Seeded RNG.</param>
        /// <param name="startX">Start cell.</param>
        /// <param name="startY">Start cell.</param>
        /// <param name="steps">Number of walk steps.</param>
        /// <param name="carve">Cell type to carve (Floor by default).</param>
        /// <param name="goalBias">0 = pure random, 1 = always step toward goal.</param>
        /// <param name="goalX">Goal cell the walk drifts toward.</param>
        /// <param name="goalY">Goal cell the walk drifts toward.</param>
        /// <param name="brush">Carve radius (0 = 1 cell, 1 = 3x3, ...).</param>
        public static (int x, int y) Carve(
            GridMap map, RngXorShift rng,
            int startX, int startY, int steps,
            Cell carve = Cell.Floor,
            float goalBias = 0f, int goalX = 0, int goalY = 0,
            int brush = 0)
        {
            int x = startX, y = startY;
            CarveBrush(map, x, y, brush, carve);

            for (int i = 0; i < steps; i++)
            {
                int dx = 0, dy = 0;

                if (goalBias > 0f && rng.Chance(goalBias))
                {
                    // Biased step toward the goal (Manhattan pull).
                    if (System.Math.Abs(goalX - x) > System.Math.Abs(goalY - y))
                        dx = goalX > x ? 1 : -1;
                    else
                        dy = goalY > y ? 1 : -1;
                }
                else
                {
                    // Pure random cardinal step.
                    switch (rng.Range(0, 4))
                    {
                        case 0: dx = 1; break;
                        case 1: dx = -1; break;
                        case 2: dy = 1; break;
                        default: dy = -1; break;
                    }
                }

                int nx = x + dx, ny = y + dy;
                // Keep a 1-cell border so walls always enclose the level.
                if (nx <= 0 || ny <= 0 || nx >= map.Width - 1 || ny >= map.Height - 1) continue;

                x = nx; y = ny;
                CarveBrush(map, x, y, brush, carve);
            }
            return (x, y);
        }

        static void CarveBrush(GridMap map, int cx, int cy, int brush, Cell carve)
        {
            if (brush <= 0)
            {
                if (map.InBounds(cx, cy)) map[cx, cy] = carve;
                return;
            }
            for (int dy = -brush; dy <= brush; dy++)
            for (int dx = -brush; dx <= brush; dx++)
            {
                int x = cx + dx, y = cy + dy;
                if (x > 0 && y > 0 && x < map.Width - 1 && y < map.Height - 1)
                    map[x, y] = carve;
            }
        }
    }
}
