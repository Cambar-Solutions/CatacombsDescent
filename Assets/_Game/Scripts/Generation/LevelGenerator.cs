using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent.Generation
{
    /// <summary>
    /// The six descending zones from the GDD (section 9), in order.
    /// Each maps to a different mix of generation algorithms and mood.
    /// </summary>
    public enum ZoneKind
    {
        UpperCatacombs, // Drunkard's Walk + Cellular Automata — organic bone tunnels
        FlamelChamber,  // BSP — a structured chamber for the mirror puzzle
        NarrowPassage,  // one long Crawl corridor — forced crawling
        FloodedGallery, // Drunkard's Walk carved as Water — stealth, no light
        InfernalLevels, // BSP + noise distortion — imposible geometry rooms
        TheBottom       // BSP single ritual Chamber — the finale
    }

    /// <summary>The generated result for one level: grid + key points.</summary>
    public sealed class LevelResult
    {
        public GridMap Map;
        public ZoneKind Zone;
        public int Depth;
        public Vector2Int Entrance;
        public Vector2Int Exit;
        public List<RectInt2> Rooms = new List<RectInt2>();
    }

    /// <summary>
    /// Generates a single descending level by dispatching to the right
    /// algorithm mix for its zone, then guaranteeing entrance->exit connectivity.
    /// </summary>
    public static class LevelGenerator
    {
        public static LevelResult Generate(ZoneKind zone, int depth, int width, int height, int seed)
        {
            var rng = new RngXorShift(seed ^ (depth * 0x9E3779B));
            var map = new GridMap(width, height, Cell.Rock);
            var result = new LevelResult { Map = map, Zone = zone, Depth = depth };

            switch (zone)
            {
                case ZoneKind.UpperCatacombs:   GenOrganic(map, rng, result, waterInstead: false); break;
                case ZoneKind.FloodedGallery:   GenOrganic(map, rng, result, waterInstead: true);  break;
                case ZoneKind.NarrowPassage:    GenCrawl(map, rng, result); break;
                case ZoneKind.FlamelChamber:    GenChambers(map, rng, result, Cell.Chamber); break;
                case ZoneKind.InfernalLevels:   GenChambers(map, rng, result, Cell.Chamber); break;
                case ZoneKind.TheBottom:        GenRitual(map, rng, result); break;
            }

            // Guarantee traversability for organic/chamber layouts.
            if (zone != ZoneKind.NarrowPassage)
            {
                Connectivity.KeepLargestRegion(map);
                EnsureEntranceExit(map, rng, result);
            }

            // Ensure the entrance and exit cells themselves are solid floor so
            // the player always lands on ground — but do NOT widen them into a
            // 3x3 pad (that reads as a little room at the mouth of the tunnel).
            if (map[result.Entrance.x, result.Entrance.y] == Cell.Rock)
                map[result.Entrance.x, result.Entrance.y] = Cell.Floor;
            if (map[result.Exit.x, result.Exit.y] == Cell.Rock)
                map[result.Exit.x, result.Exit.y] = Cell.Floor;

            map[result.Entrance.x, result.Entrance.y] = Cell.Entrance;
            map[result.Exit.x, result.Exit.y] = Cell.Exit;
            return result;
        }

        // --- Organic tunnels (winding corridors with left/right turns) ---
        static void GenOrganic(GridMap map, RngXorShift rng, LevelResult r, bool waterInstead)
        {
            Cell carve = waterInstead ? Cell.Water : Cell.Floor;

            // Pure tunnel: always a single cell wide (one cellSize across). Never
            // wider — width 2+ reads as a room, not a corridor.
            int corridorWidth = 1;

            // Start near one edge, aim for the opposite edge so the tunnel spans.
            int startX = rng.Range(3, 8);
            int startY = rng.Range(map.Height / 4, map.Height * 3 / 4);
            int goalX = rng.Range(map.Width - 8, map.Width - 3);
            int goalY = rng.Range(map.Height / 4, map.Height * 3 / 4);

            // Winding, mostly-linear tunnel with the odd branch. Deeper = twistier,
            // fewer branches, so it stays a claustrophobic single passage.
            float turnChance = Mathf.Lerp(0.20f, 0.30f, Mathf.Clamp01(r.Depth / 5f));
            float branchChance = Mathf.Lerp(0.04f, 0.015f, Mathf.Clamp01(r.Depth / 5f));

            var end = WindingCorridors.Carve(
                map, rng, startX, startY, goalX, goalY,
                carve, corridorWidth, turnChance, branchChance);

            r.Entrance = FindNearestWalkable(map, startX, startY);
            r.Exit = FindNearestWalkable(map, end.x, end.y);
        }

        // --- One forced crawl corridor ---
        static void GenCrawl(GridMap map, RngXorShift rng, LevelResult r)
        {
            int cy = map.Height / 2;
            int wob = 0;
            for (int x = 1; x < map.Width - 1; x++)
            {
                if (rng.Chance(0.25f)) wob += rng.Range(-1, 2);
                wob = Mathf.Clamp(wob, -2, 2);
                int y = Mathf.Clamp(cy + wob, 2, map.Height - 3);
                map[x, y] = Cell.Crawl;
                map[x, y + 1] = Cell.Crawl; // 2-wide so the player fits
            }
            r.Entrance = new Vector2Int(1, cy);
            r.Exit = new Vector2Int(map.Width - 2, Mathf.Clamp(cy + wob, 2, map.Height - 3));
            map[r.Entrance.x, r.Entrance.y] = Cell.Crawl;
            map[r.Exit.x, r.Exit.y] = Cell.Crawl;
        }

        // --- BSP chambers ---
        static void GenChambers(GridMap map, RngXorShift rng, LevelResult r, Cell roomCell)
        {
            r.Rooms = BspDungeon.Generate(map, rng,
                minLeaf: 9, maxLeaf: 18, minRoom: 5, roomPadding: 1,
                roomCell: roomCell, corridorCell: Cell.Floor);

            if (r.Rooms.Count == 0)
            {
                // Fallback: one central room.
                var room = new RectInt2(map.Width / 4, map.Height / 4, map.Width / 2, map.Height / 2);
                for (int y = room.Y; y < room.MaxY; y++)
                for (int x = room.X; x < room.MaxX; x++) map[x, y] = roomCell;
                r.Rooms.Add(room);
            }

            var first = r.Rooms[0];
            var last = r.Rooms[r.Rooms.Count - 1];
            r.Entrance = new Vector2Int(first.CenterX, first.CenterY);
            r.Exit = new Vector2Int(last.CenterX, last.CenterY);
        }

        // --- The bottom: a single large ritual chamber ---
        static void GenRitual(GridMap map, RngXorShift rng, LevelResult r)
        {
            int w = Mathf.Min(map.Width - 6, 22);
            int h = Mathf.Min(map.Height - 6, 22);
            int x0 = (map.Width - w) / 2;
            int y0 = (map.Height - h) / 2;
            var room = new RectInt2(x0, y0, w, h);
            for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++) map[x, y] = Cell.Chamber;
            r.Rooms.Add(room);
            r.Entrance = new Vector2Int(room.CenterX, y0 + 1);
            r.Exit = new Vector2Int(room.CenterX, y0 + h - 2); // the Stone sits here
        }

        static void EnsureEntranceExit(GridMap map, RngXorShift rng, LevelResult r)
        {
            // Anchor both points onto the surviving (largest) walkable region.
            r.Entrance = FindNearestWalkable(map, r.Entrance.x, r.Entrance.y);
            r.Exit = FindNearestWalkable(map, r.Exit.x, r.Exit.y);

            // If the exit ended up too close to the entrance, push it away so the
            // level always has a real tunnel to traverse.
            if (Mathf.Abs(r.Exit.x - r.Entrance.x) + Mathf.Abs(r.Exit.y - r.Entrance.y) < 8)
            {
                var far = FindFarthestWalkable(map, r.Entrance);
                if (far.x != r.Entrance.x || far.y != r.Entrance.y) r.Exit = far;
            }

            // Guarantee a walkable path between them (2-wide so it reads as a tunnel).
            if (!Connectivity.AreConnected(map, r.Entrance.x, r.Entrance.y, r.Exit.x, r.Exit.y))
                CarveLine(map, r.Entrance.x, r.Entrance.y, r.Exit.x, r.Exit.y);
        }

        static Vector2Int FindFarthestWalkable(GridMap map, Vector2Int from)
        {
            Vector2Int best = from;
            int bestD = -1;
            for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
            {
                if (!map.IsWalkable(x, y)) continue;
                int d = Mathf.Abs(x - from.x) + Mathf.Abs(y - from.y);
                if (d > bestD) { bestD = d; best = new Vector2Int(x, y); }
            }
            return best;
        }

        static void CarveLine(GridMap map, int x1, int y1, int x2, int y2)
        {
            int x = x1, y = y1;
            void Dig(int cx, int cy)
            {
                // 2-wide corridor so it isn't a hairline crack.
                for (int dy = 0; dy <= 1; dy++)
                for (int dx = 0; dx <= 1; dx++)
                {
                    int px = cx + dx, py = cy + dy;
                    if (map.InBounds(px, py) && map[px, py] == Cell.Rock) map[px, py] = Cell.Floor;
                }
            }
            while (x != x2) { Dig(x, y); x += x2 > x ? 1 : -1; }
            while (y != y2) { Dig(x, y); y += y2 > y ? 1 : -1; }
            Dig(x, y);
        }

        static Vector2Int FindNearestWalkable(GridMap map, int sx, int sy)
        {
            sx = Mathf.Clamp(sx, 1, map.Width - 2);
            sy = Mathf.Clamp(sy, 1, map.Height - 2);
            if (map.IsWalkable(sx, sy)) return new Vector2Int(sx, sy);
            for (int radius = 1; radius < Mathf.Max(map.Width, map.Height); radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = sx + dx, y = sy + dy;
                    if (map.InBounds(x, y) && map.IsWalkable(x, y)) return new Vector2Int(x, y);
                }
            }
            return new Vector2Int(sx, sy);
        }
    }
}
