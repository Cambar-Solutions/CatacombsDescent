namespace CatacombsDescent.Generation
{
    /// <summary>
    /// Cellular Automata cave smoothing (the classic 4-5 rule).
    /// Repeatedly applies: a cell becomes Rock if 5+ of its 8 neighbours are Rock,
    /// and opens up otherwise. Turns noisy/blocky carving into rounded, natural
    /// cave walls. Used as a post-pass over Drunkard's Walk tunnels.
    /// </summary>
    public static class CellularAutomata
    {
        /// <param name="map">Grid to smooth in place.</param>
        /// <param name="iterations">Smoothing passes (3-5 typical).</param>
        /// <param name="birthLimit">Neighbour count at/above which an open cell fills to Rock.</param>
        /// <param name="surviveLimit">Neighbour count below which a Rock cell opens up.</param>
        /// <param name="openCell">The walkable cell type to use when opening.</param>
        public static void Smooth(GridMap map, int iterations = 4,
            int birthLimit = 5, int surviveLimit = 4, Cell openCell = Cell.Floor)
        {
            for (int it = 0; it < iterations; it++)
            {
                var snapshot = map.Snapshot();
                int w = map.Width, h = map.Height;

                for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    // Never touch semantic special cells; only Rock<->openCell.
                    Cell cur = snapshot[y * w + x];
                    if (cur != Cell.Rock && cur != openCell) continue;

                    int solid = CountSolid(snapshot, w, h, x, y);

                    if (cur == Cell.Rock)
                    {
                        if (solid < surviveLimit) map[x, y] = openCell; // erode
                    }
                    else
                    {
                        if (solid >= birthLimit) map[x, y] = Cell.Rock;  // fill
                    }
                }
            }
        }

        static int CountSolid(Cell[] cells, int w, int h, int x, int y)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) { count++; continue; }
                if (cells[ny * w + nx] == Cell.Rock) count++;
            }
            return count;
        }
    }
}
