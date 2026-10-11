using System.Collections.Generic;

namespace CatacombsDescent.Generation
{
    /// <summary>
    /// Connectivity utilities via flood fill (BFS).
    /// Ensures a generated level is actually traversable: finds the largest
    /// connected walkable region and fills isolated pockets back to Rock, then
    /// can carve a guaranteed corridor between two points if they ended up split.
    /// </summary>
    public static class Connectivity
    {
        static readonly int[] Dx = { 1, -1, 0, 0 };
        static readonly int[] Dy = { 0, 0, 1, -1 };

        /// <summary>
        /// Keeps only the largest connected walkable region; everything else
        /// becomes Rock. Returns the size (in cells) of the region kept.
        /// </summary>
        public static int KeepLargestRegion(GridMap map)
        {
            int w = map.Width, h = map.Height;
            var region = new int[w * h];
            for (int i = 0; i < region.Length; i++) region[i] = -1;

            int bestId = -1, bestSize = 0, id = 0;
            var regionsSizes = new List<int>();
            var queue = new Queue<int>();

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                if (region[idx] != -1 || !map.IsWalkable(x, y)) continue;

                int size = 0;
                region[idx] = id;
                queue.Enqueue(idx);
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    int cx = cur % w, cy = cur / w;
                    size++;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + Dx[d], ny = cy + Dy[d];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int nIdx = ny * w + nx;
                        if (region[nIdx] != -1 || !map.IsWalkable(nx, ny)) continue;
                        region[nIdx] = id;
                        queue.Enqueue(nIdx);
                    }
                }
                regionsSizes.Add(size);
                if (size > bestSize) { bestSize = size; bestId = id; }
                id++;
            }

            if (bestId < 0) return 0;

            // Fill every cell not in the largest region back to Rock.
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                if (map.IsWalkable(x, y) && region[idx] != bestId)
                    map[x, y] = Cell.Rock;
            }
            return bestSize;
        }

        /// <summary>True if b is reachable from a over walkable cells.</summary>
        public static bool AreConnected(GridMap map, int ax, int ay, int bx, int by)
        {
            if (!map.IsWalkable(ax, ay) || !map.IsWalkable(bx, by)) return false;
            int w = map.Width, h = map.Height;
            var seen = new bool[w * h];
            var queue = new Queue<int>();
            int start = ay * w + ax;
            seen[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cx = cur % w, cy = cur / w;
                if (cx == bx && cy == by) return true;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + Dx[d], ny = cy + Dy[d];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int nIdx = ny * w + nx;
                    if (seen[nIdx] || !map.IsWalkable(nx, ny)) continue;
                    seen[nIdx] = true;
                    queue.Enqueue(nIdx);
                }
            }
            return false;
        }
    }
}
