using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Places the dead in each level, by zone and difficulty (GDD §20: more and
    /// more aggressive as you descend). The first zones of the first level stay
    /// empty so the tutorial teaches light and hiding before the first chase.
    /// </summary>
    public static class ZombieDirector
    {
        public static void Populate(CatacombsBuilder builder)
        {
            int extra = GameSettings.Current == Difficulty.Descenso ? 1 : GameSettings.Current == Difficulty.Explorador ? -1 : 0;
            for (int i = 0; i < builder.Levels.Count; i++)
            {
                var lv = builder.Levels[i];
                if (lv?.Go == null) continue;
                int last = lv.Result.ZoneCount - 1;
                switch (lv.Zone)
                {
                    case ZoneKind.UpperCatacombs:
                        // Zone 0 stays empty (tutorial); the dead wait behind the first gate.
                        for (int z = 1; z <= last; z++)
                            Spawn(builder, lv, i, ZombieKind.Errante, Mathf.Max(1, 2 + extra), zone: z);
                        break;
                    case ZoneKind.FlamelChamber:
                        Spawn(builder, lv, i, ZombieKind.Errante, 4 + extra, zone: 0);
                        break;
                    case ZoneKind.FloodedGallery:
                        Spawn(builder, lv, i, ZombieKind.Ahogado, Mathf.Max(2, 4 + extra), zone: -1, water: true);
                        Spawn(builder, lv, i, ZombieKind.Errante, 2 + extra, zone: -1);
                        break;
                    case ZoneKind.InfernalLevels:
                        // El Ardiente first: the errantes would otherwise fill every spaced spot in zone 0.
                        Spawn(builder, lv, i, ZombieKind.Ardiente, 1, zone: 0);
                        Spawn(builder, lv, i, ZombieKind.Errante, 5 + extra, zone: -1);
                        break;
                    // NarrowPassage: crawl tunnels the dead cannot enter (the cave-in is the threat).
                    // TheBottom: El Reflejo only.
                }
            }
        }

        /// <summary>Spawn far from the entrance, away from mission props and from each other.</summary>
        static void Spawn(CatacombsBuilder builder, CatacombsBuilder.LevelRef lv, int index, ZombieKind kind, int count, int zone, bool water = false)
        {
            if (count <= 0) return;
            var res = lv.Result;
            var cells = new List<Vector2Int>();
            for (int y = 0; y < res.Map.Height; y++)
            for (int x = 0; x < res.Map.Width; x++)
            {
                var c = new Vector2Int(x, y);
                var cell = res.Map[x, y];
                bool ok = water ? cell == Cell.Water : cell == Cell.Floor || cell == Cell.Chamber;
                if (!ok || lv.Protected.Contains(c)) continue;
                if (zone >= 0 && MazeCarver.ZoneAt(res, c) != zone) continue;
                if (Mathf.Abs(x - res.Entrance.x) + Mathf.Abs(y - res.Entrance.y) < 12) continue;
                cells.Add(c);
            }
            var rng = new System.Random(builder.seed * 13 + index * 7 + (int)kind);
            var placed = new List<Vector2Int>();
            for (int tries = 0; tries < 200 && placed.Count < count && cells.Count > 0; tries++)
            {
                var c = cells[rng.Next(cells.Count)];
                bool spaced = true;
                foreach (var p in placed) if (Mathf.Abs(p.x - c.x) + Mathf.Abs(p.y - c.y) < 6) spaced = false;
                if (!spaced) continue;
                if (Zombie.Create(builder, lv, index, c, kind) != null) placed.Add(c);
            }
        }
    }
}
