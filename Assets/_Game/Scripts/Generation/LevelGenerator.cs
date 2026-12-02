using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent.Generation
{
    /// <summary>
    /// The six descending zones from the GDD (section 9), in order.
    /// Each maps to a different labyrinth shape and mood.
    /// </summary>
    public enum ZoneKind
    {
        UpperCatacombs, // ossuary labyrinth, 3 zones: the tutorial level
        FlamelChamber,  // labyrinth around the sealed hatch room (mirror puzzle)
        NarrowPassage,  // small labyrinth of crawl tunnels
        FloodedGallery, // labyrinth with patches of black water, 2 zones
        InfernalLevels, // twisting labyrinth with many loops and rooms, 2 zones
        TheBottom       // a single ritual chamber: the finale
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

        // Maze structure (empty for the ritual chamber).
        public List<Vector2Int> MainPath = new List<Vector2Int>();
        /// <summary>Gate k separates zone k from zone k+1, in path order.</summary>
        public List<Vector2Int> Gates = new List<Vector2Int>();
        public int ZoneCount = 1;
        /// <summary>Zone per cell (y * width + x); use <see cref="MazeCarver.ZoneAt"/>.</summary>
        public int[] ZoneOf;
        public List<Vector2Int> Niches = new List<Vector2Int>();
        public List<Vector2Int> DeadEnds = new List<Vector2Int>();
    }

    /// <summary>Generates one descending level for its zone.</summary>
    public static class LevelGenerator
    {
        public static LevelResult Generate(ZoneKind zone, int depth, int width, int height, int seed)
        {
            var rng = new RngXorShift(seed ^ (depth * 0x9E3779B));
            var result = new LevelResult { Zone = zone, Depth = depth };

            if (zone == ZoneKind.TheBottom)
            {
                result.Map = new GridMap(width, height, Cell.Rock);
                GenRitual(result.Map, result);
            }
            else
            {
                var o = OptionsFor(zone);
                // Smaller labyrinths use part of the grid: fewer cells to walk (or crawl).
                result.Map = new GridMap(Mathf.Min(width, o.size), Mathf.Min(height, o.size), Cell.Rock);
                MazeCarver.Generate(result.Map, rng, result, o.maze);
            }

            var map = result.Map;
            map[result.Entrance.x, result.Entrance.y] = Cell.Entrance;
            map[result.Exit.x, result.Exit.y] = Cell.Exit;
            return result;
        }

        static (int size, MazeOptions maze) OptionsFor(ZoneKind zone)
        {
            switch (zone)
            {
                case ZoneKind.UpperCatacombs:
                    return (35, new MazeOptions { Gates = 2, Straightness = 0.55f, LoopChance = 0.06f, Rooms = 3, RoomRadius = 1, Niches = 14, Corridor = Cell.Floor });
                case ZoneKind.FlamelChamber:
                    return (35, new MazeOptions { Gates = 0, Straightness = 0.6f, LoopChance = 0.08f, Rooms = 4, RoomRadius = 1, ExitRoomRadius = 2, Niches = 12, Corridor = Cell.Floor });
                case ZoneKind.NarrowPassage:
                    return (19, new MazeOptions { Gates = 0, Straightness = 0.7f, LoopChance = 0f, Rooms = 0, Niches = 0, Corridor = Cell.Crawl });
                case ZoneKind.FloodedGallery:
                    return (35, new MazeOptions { Gates = 1, Straightness = 0.5f, LoopChance = 0.1f, Rooms = 3, RoomRadius = 1, Niches = 10, Corridor = Cell.Floor, WaterChance = 0.45f });
                default: // InfernalLevels
                    return (39, new MazeOptions { Gates = 1, Straightness = 0.3f, LoopChance = 0.15f, Rooms = 4, RoomRadius = 2, Niches = 14, Corridor = Cell.Floor });
            }
        }

        // --- The bottom: a single large ritual chamber ---
        static void GenRitual(GridMap map, LevelResult r)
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
    }
}
