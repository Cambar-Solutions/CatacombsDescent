using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Scatters procedural detail props across a generated level to sell the
    /// catacombs mood: bone piles and skulls (Paris catacombs), candles that emit
    /// warm light, stone columns and rubble. Placement is seed-driven and biased
    /// by zone, so each descent looks hand-dressed without any manual work.
    ///
    /// Props are built from Unity primitives (no external art) and combined under
    /// one parent per level. This is map dressing only — no gameplay behaviour.
    /// </summary>
    public static class PropScatterer
    {
        public struct Palette
        {
            public float boneDensity;   // piles per 100 cells
            public float candleDensity;
            public float columnChance;  // per chamber
            public float rubbleDensity;
        }

        public static Palette PaletteFor(ZoneKind zone)
        {
            switch (zone)
            {
                case ZoneKind.UpperCatacombs:
                    return new Palette { boneDensity = 6f, candleDensity = 1.2f, columnChance = 0.3f, rubbleDensity = 1.5f };
                case ZoneKind.FlamelChamber:
                    return new Palette { boneDensity = 2f, candleDensity = 2.5f, columnChance = 0.9f, rubbleDensity = 0.5f };
                case ZoneKind.NarrowPassage:
                    return new Palette { boneDensity = 8f, candleDensity = 0.3f, columnChance = 0f, rubbleDensity = 3f };
                case ZoneKind.FloodedGallery:
                    return new Palette { boneDensity = 3f, candleDensity = 0.6f, columnChance = 0.4f, rubbleDensity = 2f };
                case ZoneKind.InfernalLevels:
                    return new Palette { boneDensity = 5f, candleDensity = 1.8f, columnChance = 0.6f, rubbleDensity = 2.5f };
                case ZoneKind.TheBottom:
                    return new Palette { boneDensity = 2f, candleDensity = 4f, columnChance = 0f, rubbleDensity = 0.5f };
                default:
                    return new Palette { boneDensity = 2f, candleDensity = 1f, columnChance = 0.3f, rubbleDensity = 1.5f };
            }
        }

        public static void Scatter(
            Transform levelRoot, LevelResult level, int seed,
            float cellSize, float wallHeight, float crawlHeight,
            Material boneMat, Material stoneMat, Material candleMat)
        {
            var rng = new RngXorShift(seed ^ (level.Depth * 0x51ED270B));
            var map = level.Map;
            var pal = PaletteFor(level.Zone);

            var props = new GameObject("Props");
            props.transform.SetParent(levelRoot, false);
            var propsT = props.transform;

            // Collect walkable cells once.
            var floorCells = new List<Vector2Int>();
            for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (GridMap.IsWalkable(map[x, y]) && map[x, y] != Cell.Crawl)
                    floorCells.Add(new Vector2Int(x, y));

            if (floorCells.Count == 0) return;

            int cellCount = floorCells.Count;
            int bonePiles = Mathf.RoundToInt(cellCount / 100f * pal.boneDensity);
            int candles = Mathf.RoundToInt(cellCount / 100f * pal.candleDensity);
            int rubble = Mathf.RoundToInt(cellCount / 100f * pal.rubbleDensity);

            for (int i = 0; i < bonePiles; i++)
                SpawnBonePile(propsT, RandomCell(rng, floorCells), cellSize, rng, boneMat);

            for (int i = 0; i < candles; i++)
                SpawnCandle(propsT, RandomCell(rng, floorCells), cellSize, rng, candleMat);

            for (int i = 0; i < rubble; i++)
                SpawnRubble(propsT, RandomCell(rng, floorCells), cellSize, rng, stoneMat);

            // Oil flasks — refuel pickups. A handful per level.
            int oilFlasks = Mathf.Clamp(Mathf.RoundToInt(cellCount / 100f * 1.2f), 2, 12);
            for (int i = 0; i < oilFlasks; i++)
                SpawnOil(propsT, RandomCell(rng, floorCells), cellSize, rng, candleMat);

            // Columns in chambers (BSP rooms).
            foreach (var room in level.Rooms)
            {
                if (!rng.Chance(pal.columnChance)) continue;
                int count = rng.Range(1, 5);
                for (int i = 0; i < count; i++)
                {
                    int cx = room.X + rng.Range(1, Mathf.Max(2, room.W - 1));
                    int cy = room.Y + rng.Range(1, Mathf.Max(2, room.H - 1));
                    if (map.IsWalkable(cx, cy))
                        SpawnColumn(propsT, new Vector2Int(cx, cy), cellSize, wallHeight, stoneMat);
                }
            }
        }

        static Vector2Int RandomCell(RngXorShift rng, List<Vector2Int> cells)
            => cells[rng.Range(0, cells.Count)];

        static Vector3 CellCenter(Vector2Int c, float cellSize)
            => new Vector3((c.x + 0.5f) * cellSize, 0f, (c.y + 0.5f) * cellSize);

        static void SpawnBonePile(Transform parent, Vector2Int cell, float cs, RngXorShift rng, Material mat)
        {
            var pile = new GameObject("BonePile");
            pile.transform.SetParent(parent, false);
            pile.transform.localPosition = CellCenter(cell, cs) + new Vector3(rng.Range(-0.3f, 0.3f), 0f, rng.Range(-0.3f, 0.3f));

            int bones = rng.Range(4, 10);
            for (int i = 0; i < bones; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                b.name = "bone";
                b.transform.SetParent(pile.transform, false);
                b.transform.localPosition = new Vector3(rng.Range(-0.4f, 0.4f), 0.06f + rng.Range(0f, 0.1f), rng.Range(-0.4f, 0.4f));
                float s = rng.Range(0.05f, 0.12f);
                b.transform.localScale = new Vector3(s, rng.Range(0.15f, 0.35f), s);
                b.transform.localRotation = Quaternion.Euler(rng.Range(60f, 120f), rng.Range(0f, 360f), rng.Range(0f, 360f));
                if (mat) b.GetComponent<MeshRenderer>().sharedMaterial = mat;
                Object.DestroyImmediate(b.GetComponent<Collider>());
            }
            // a skull on top
            var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skull.name = "skull";
            skull.transform.SetParent(pile.transform, false);
            skull.transform.localPosition = new Vector3(rng.Range(-0.2f, 0.2f), 0.18f, rng.Range(-0.2f, 0.2f));
            skull.transform.localScale = Vector3.one * rng.Range(0.14f, 0.2f);
            if (mat) skull.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(skull.GetComponent<Collider>());
        }

        static void SpawnCandle(Transform parent, Vector2Int cell, float cs, RngXorShift rng, Material mat)
        {
            var candle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            candle.name = "Candle";
            candle.transform.SetParent(parent, false);
            candle.transform.localPosition = CellCenter(cell, cs) + new Vector3(rng.Range(-0.35f, 0.35f), 0.12f, rng.Range(-0.35f, 0.35f));
            candle.transform.localScale = new Vector3(0.06f, rng.Range(0.1f, 0.22f), 0.06f);
            if (mat) candle.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(candle.GetComponent<Collider>());

            var lightGo = new GameObject("CandleLight");
            lightGo.transform.SetParent(candle.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.6f, 0.25f);
            l.range = rng.Range(1.6f, 2.4f);       // tight pool — a candle, not a lamp
            l.intensity = rng.Range(0.5f, 0.9f);   // faint; your torch is the real light
            l.shadows = LightShadows.None;

            // A small flame on the wick, flickering with its light.
            var flameMat = Resources.Load<Material>("Mat_Flame");
            var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "Flame";
            flame.transform.SetParent(candle.transform, false);
            flame.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            // Undo the candle's thin non-uniform scale so the flame keeps its shape.
            var cs3 = candle.transform.localScale;
            flame.transform.localScale = new Vector3(0.025f / cs3.x, 0.06f / cs3.y, 0.025f / cs3.z);
            if (flameMat) flame.GetComponent<MeshRenderer>().sharedMaterial = flameMat;
            flame.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(flame.GetComponent<Collider>());

            var flicker = candle.AddComponent<CandleFlicker>();
            flicker.flameLight = l;
            flicker.flame = flame.transform;
        }

        static void SpawnRubble(Transform parent, Vector2Int cell, float cs, RngXorShift rng, Material mat)
        {
            var r = GameObject.CreatePrimitive(PrimitiveType.Cube);
            r.name = "Rubble";
            r.transform.SetParent(parent, false);
            r.transform.localPosition = CellCenter(cell, cs) + new Vector3(rng.Range(-0.4f, 0.4f), 0.08f, rng.Range(-0.4f, 0.4f));
            r.transform.localScale = new Vector3(rng.Range(0.15f, 0.45f), rng.Range(0.1f, 0.3f), rng.Range(0.15f, 0.45f));
            r.transform.localRotation = Quaternion.Euler(rng.Range(-15f, 15f), rng.Range(0f, 360f), rng.Range(-15f, 15f));
            if (mat) r.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(r.GetComponent<Collider>());
        }

        static void SpawnOil(Transform parent, Vector2Int cell, float cs, RngXorShift rng, Material mat)
        {
            // Flask body (a small amber cube) + glow so the player spots it.
            var flask = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flask.name = "OilPickup";
            flask.transform.SetParent(parent, false);
            flask.transform.localPosition = CellCenter(cell, cs) + new Vector3(rng.Range(-0.3f, 0.3f), 0.35f, rng.Range(-0.3f, 0.3f));
            flask.transform.localScale = new Vector3(0.18f, 0.26f, 0.18f);
            flask.transform.localRotation = Quaternion.Euler(0f, rng.Range(0f, 360f), 0f);
            if (mat) flask.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(flask.GetComponent<Collider>());

            var glowGo = new GameObject("OilGlow");
            glowGo.transform.SetParent(flask.transform, false);
            glowGo.transform.localPosition = Vector3.zero;
            var l = glowGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.75f, 0.35f);
            l.range = 4f;
            l.intensity = 1.6f;
            l.shadows = LightShadows.None;

            flask.AddComponent<OilPickup>();
        }

        static void SpawnColumn(Transform parent, Vector2Int cell, float cs, float height, Material mat)
        {
            var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            col.name = "Column";
            col.transform.SetParent(parent, false);
            col.transform.localPosition = CellCenter(cell, cs) + new Vector3(0f, height * 0.5f, 0f);
            col.transform.localScale = new Vector3(cs * 0.35f, height * 0.5f, cs * 0.35f);
            if (mat) col.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
