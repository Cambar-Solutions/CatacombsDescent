using System;

namespace CatacombsDescent.Generation
{
    /// <summary>Semantic type of a grid cell within a level floor plan.</summary>
    public enum Cell : byte
    {
        Rock = 0,      // solid, un-carved stone (wall / fill)
        Floor = 1,     // walkable carved space
        Water = 2,     // flooded gallery — walkable but slows and douses light
        Crawl = 3,     // low-ceiling passage — forces the player to crawl
        Chamber = 4,   // large open room (Flamel chamber, ritual room)
        Entrance = 5,  // stairwell down from the previous level (spawn)
        Exit = 6       // stairwell / hatch down to the next level (descent)
    }

    /// <summary>
    /// A 2D floor plan for one descending level. (x, y) are grid coordinates;
    /// the vertical descent between levels is applied later when meshing.
    /// Origin (0,0) is the bottom-left; +x east, +y north.
    /// </summary>
    public sealed class GridMap
    {
        public readonly int Width;
        public readonly int Height;
        readonly Cell[] _cells;

        public GridMap(int width, int height, Cell fill = Cell.Rock)
        {
            Width = width;
            Height = height;
            _cells = new Cell[width * height];
            if (fill != Cell.Rock)
                for (int i = 0; i < _cells.Length; i++) _cells[i] = fill;
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public Cell this[int x, int y]
        {
            get => _cells[y * Width + x];
            set => _cells[y * Width + x] = value;
        }

        public Cell Get(int x, int y, Cell outOfBounds = Cell.Rock)
            => InBounds(x, y) ? _cells[y * Width + x] : outOfBounds;

        /// <summary>True if the cell is any walkable (non-solid) type.</summary>
        public static bool IsWalkable(Cell c) => c != Cell.Rock;

        public bool IsWalkable(int x, int y) => InBounds(x, y) && IsWalkable(_cells[y * Width + x]);

        /// <summary>Count of 8-neighbour cells that are solid Rock (for cellular automata).</summary>
        public int CountSolidNeighbours(int x, int y)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                // Treat out-of-bounds as solid so caves close off at the edges.
                if (!InBounds(nx, ny) || _cells[ny * Width + nx] == Cell.Rock) count++;
            }
            return count;
        }

        public void Fill(Cell c)
        {
            for (int i = 0; i < _cells.Length; i++) _cells[i] = c;
        }

        public Cell[] Snapshot() => (Cell[])_cells.Clone();
        public void Restore(Cell[] snapshot) => Array.Copy(snapshot, _cells, _cells.Length);
    }

    /// <summary>Simple integer rectangle used by the BSP room carver.</summary>
    public struct RectInt2
    {
        public int X, Y, W, H;
        public RectInt2(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        public int CenterX => X + W / 2;
        public int CenterY => Y + H / 2;
        public int MaxX => X + W;
        public int MaxY => Y + H;
    }
}
