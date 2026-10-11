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
            public bool skullWalls;     // dense skull dressing on walls
        }

        public static Palette PaletteFor(ZoneKind zone)
        {
            switch (zone)
            {
                case ZoneKind.UpperCatacombs:
                    return new Palette { boneDensity = 6f, candleDensity = 1.2f, columnChance = 0.3f, rubbleDensity = 1.5f, skullWalls = true };
                case ZoneKind.FlamelChamber:
                    return new Palette { boneDensity = 2f, candleDensity = 2.5f, columnChance = 0.9f, rubbleDensity = 0.5f, skullWalls = true };
                case ZoneKind.NarrowPassage:
                    return new Palette { boneDensity = 8f, candleDensity = 0.3f, columnChance = 0f, rubbleDensity = 3f, skullWalls = true };
                case ZoneKind.FloodedGallery:
                    return new Palette { boneDensity = 3f, candleDensity = 0.6f, columnChance = 0.4f, rubbleDensity = 2f, skullWalls = true };
                case ZoneKind.InfernalLevels:
                    return new Palette { boneDensity = 5f, candleDensity = 1.8f, columnChance = 0.6f, rubbleDensity = 2.5f, skullWalls = true };
                case ZoneKind.TheBottom:
                    return new Palette { boneDensity = 2f, candleDensity = 4f, columnChance = 0f, rubbleDensity = 0.5f, skullWalls = false };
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

            // Skulls & bones embedded in the walls (Paris catacombs ossuary look).
            if (pal.skullWalls)
                EmbedWallBones(propsT, map, rng, cellSize, wallHeight, boneMat);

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

        // Studs skulls and bones into wall faces along the ossuary corridors.
        static void EmbedWallBones(Transform parent, GridMap map, RngXorShift rng,
            float cs, float wallHeight, Material mat)
        {
            var group = new GameObject("WallBones");
            group.transform.SetParent(parent, false);

            // Cardinal directions: offset into the wall + face normal.
            var dirs = new (int dx, int dy)[] { (1, 0), (-1, 0), (0, 1), (0, -1) };

            for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
            {
                if (!GridMap.IsWalkable(map[x, y]) || map[x, y] == Cell.Crawl) continue;

                foreach (var d in dirs)
                {
                    if (map.Get(x + d.dx, y + d.dy) != Cell.Rock) continue;
                    if (!rng.Chance(0.35f)) continue; // only some wall segments

                    // Position on the wall face of this cell.
                    float baseX = (x + 0.5f) * cs + d.dx * (cs * 0.48f);
                    float baseZ = (y + 0.5f) * cs + d.dy * (cs * 0.48f);
                    // Lateral jitter along the wall.
                    float along = rng.Range(-cs * 0.35f, cs * 0.35f);
                    float ox = d.dx != 0 ? 0f : along;
                    float oz = d.dy != 0 ? 0f : along;

                    // Stack 1-3 skulls/bones at varying heights.
                    int count = rng.Range(1, 4);
                    for (int k = 0; k < count; k++)
                    {
                        float hgt = rng.Range(0.4f, wallHeight - 0.4f);
                        var pos = new Vector3(baseX + ox, hgt, baseZ + oz);

                        if (rng.Chance(0.55f))
                            MakeSkull(group.transform, pos, cs, rng, mat);
                        else
                            MakeEmbeddedBone(group.transform, pos, cs, rng, mat, d);
                    }
                }
            }
        }

        static void MakeSkull(Transform parent, Vector3 localPos, float cs, RngXorShift rng, Material mat)
        {
            var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skull.name = "WallSkull";
            skull.transform.SetParent(parent, false);
            skull.transform.localPosition = localPos;
            float s = rng.Range(0.16f, 0.24f);
            skull.transform.localScale = new Vector3(s, s * 1.15f, s * 0.9f);
            skull.transform.localRotation = Quaternion.Euler(rng.Range(-12f, 12f), rng.Range(0f, 360f), rng.Range(-8f, 8f));
            if (mat) skull.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(skull.GetComponent<Collider>());

            // Two eye sockets (small dark spheres) for a skull read.
            for (int e = -1; e <= 1; e += 2)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = "socket";
                eye.transform.SetParent(skull.transform, false);
                eye.transform.localPosition = new Vector3(0.22f * e, 0.1f, 0.42f);
                eye.transform.localScale = Vector3.one * 0.3f;
                Object.DestroyImmediate(eye.GetComponent<Collider>());
                var mr = eye.GetComponent<MeshRenderer>();
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.02f));
                mr.sharedMaterial = m;
            }
        }

        static void MakeEmbeddedBone(Transform parent, Vector3 localPos, float cs, RngXorShift rng, Material mat, (int dx, int dy) d)
        {
            // Crossed femurs (the classic ossuary "X"), laid flat against the wall.
            var pair = new GameObject("WallBone");
            pair.transform.SetParent(parent, false);
            pair.transform.localPosition = localPos;
            // Orient the pair so its flat side hugs the wall.
            float faceRot = d.dy != 0 ? 90f : 0f;
            pair.transform.localRotation = Quaternion.Euler(0f, faceRot, 0f);

            for (int s = -1; s <= 1; s += 2)
            {
                var bone = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                bone.name = "femur";
                bone.transform.SetParent(pair.transform, false);
                float len = rng.Range(0.5f, 0.75f);
                // Thin, flattened against the wall (small Z), crossed at ~30 deg.
                bone.transform.localScale = new Vector3(0.06f, len, 0.05f);
                bone.transform.localRotation = Quaternion.Euler(90f, 0f, 30f * s + rng.Range(-6f, 6f));
                if (mat) bone.GetComponent<MeshRenderer>().sharedMaterial = mat;
                Object.DestroyImmediate(bone.GetComponent<Collider>());

                // Knuckle knobs at each end for a bone silhouette.
                for (int e = -1; e <= 1; e += 2)
                {
                    var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    knob.name = "knob";
                    knob.transform.SetParent(bone.transform, false);
                    knob.transform.localPosition = new Vector3(0f, e * 0.5f, 0f);
                    knob.transform.localScale = new Vector3(1.7f, 0.5f, 1.7f);
                    if (mat) knob.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    Object.DestroyImmediate(knob.GetComponent<Collider>());
                }
            }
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
