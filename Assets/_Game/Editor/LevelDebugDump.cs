#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Debug utility: generates each zone's floor plan headless and dumps it as
    /// ASCII to the log, so we can verify the entrance actually connects to real
    /// tunnels without opening the editor. Not part of the game.
    ///   ' ' rock   '.' floor   '~' water   'c' crawl   'C' chamber
    ///   'E' entrance   'X' exit
    /// </summary>
    public static class LevelDebugDump
    {
        public static void DumpFromCLI()
        {
            var zones = new[]
            {
                ZoneKind.UpperCatacombs, ZoneKind.FlamelChamber, ZoneKind.NarrowPassage,
                ZoneKind.FloodedGallery, ZoneKind.InfernalLevels, ZoneKind.TheBottom
            };

            int seed = 1337, w = 48, h = 48;
            for (int i = 0; i < zones.Length; i++)
            {
                var r = LevelGenerator.Generate(zones[i], i, w, h, seed);
                int walk = CountWalkable(r.Map);
                bool connected = Connectivity.AreConnected(r.Map, r.Entrance.x, r.Entrance.y, r.Exit.x, r.Exit.y);
                Debug.Log($"=== Level {i} {zones[i]} | walkable={walk} | E={r.Entrance} X={r.Exit} | connected={connected} ===\n{ToAscii(r)}");
            }
            EditorApplication.Exit(0);
        }

        static int CountWalkable(GridMap map)
        {
            int n = 0;
            for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (GridMap.IsWalkable(map[x, y])) n++;
            return n;
        }

        static string ToAscii(LevelResult r)
        {
            var sb = new StringBuilder();
            var map = r.Map;
            for (int y = map.Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (x == r.Entrance.x && y == r.Entrance.y) { sb.Append('E'); continue; }
                    if (x == r.Exit.x && y == r.Exit.y) { sb.Append('X'); continue; }
                    switch (map[x, y])
                    {
                        case Cell.Rock: sb.Append(' '); break;
                        case Cell.Floor: sb.Append('.'); break;
                        case Cell.Water: sb.Append('~'); break;
                        case Cell.Crawl: sb.Append('c'); break;
                        case Cell.Chamber: sb.Append('C'); break;
                        case Cell.Entrance: sb.Append('E'); break;
                        case Cell.Exit: sb.Append('X'); break;
                        default: sb.Append('?'); break;
                    }
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
#endif
