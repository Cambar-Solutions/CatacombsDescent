using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Dresses a generated level so it reads as an abandoned quarry-turned-ossuary:
    /// brass candleholders with live flames, fallen rock, the quarrymen's old
    /// crates and oil barrels (the lamp refills), stone columns in chambers.
    ///
    /// Models are Poly Haven CC0 prefabs in <c>Resources/Props</c> (built by
    /// <c>Editor/PropLibraryBuilder</c>); each spawner falls back to a primitive
    /// if its prefab is missing. Solid props hug a wall and take one cell each,
    /// so a 2 m corridor always keeps a 1.3 m lane for the player and the zombies.
    /// </summary>
    public static class PropScatterer
    {
        public struct Palette
        {
            public float crateDensity;  // per 100 cells
            public float candleDensity;
            public float columnChance;  // per chamber
            public float rubbleDensity;
        }

        public static Palette PaletteFor(ZoneKind zone)
        {
            switch (zone)
            {
                case ZoneKind.UpperCatacombs:
                    return new Palette { crateDensity = 2.5f, candleDensity = 1.2f, columnChance = 0.3f, rubbleDensity = 2f };
                case ZoneKind.FlamelChamber:
                    return new Palette { crateDensity = 1.5f, candleDensity = 2.5f, columnChance = 0.9f, rubbleDensity = 0.8f };
                case ZoneKind.NarrowPassage:
                    return new Palette { crateDensity = 0.8f, candleDensity = 0.4f, columnChance = 0f, rubbleDensity = 4f };
                case ZoneKind.FloodedGallery:
                    return new Palette { crateDensity = 1.5f, candleDensity = 0.6f, columnChance = 0.4f, rubbleDensity = 2.5f };
                case ZoneKind.InfernalLevels:
                    return new Palette { crateDensity = 1f, candleDensity = 1.8f, columnChance = 0.6f, rubbleDensity = 3f };
                case ZoneKind.TheBottom:
                    return new Palette { crateDensity = 0.5f, candleDensity = 4f, columnChance = 0f, rubbleDensity = 0.8f };
                default:
                    return new Palette { crateDensity = 1.5f, candleDensity = 1f, columnChance = 0.3f, rubbleDensity = 2f };
            }
        }

        static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        public static void Scatter(
            Transform levelRoot, LevelResult level, int seed,
            float cellSize, float wallHeight, float crawlHeight,
            Material stoneMat, Material candleMat)
        {
            var rng = new RngXorShift(seed ^ (level.Depth * 0x51ED270B));
            var map = level.Map;
            var pal = PaletteFor(level.Zone);

            var props = new GameObject("Props");
            props.transform.SetParent(levelRoot, false);
            var propsT = props.transform;

            // Dry, full-height cells; the start and the way down stay clear.
            var floorCells = new List<Vector2Int>();
            for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var c = map[x, y];
                if (c == Cell.Floor || c == Cell.Chamber) floorCells.Add(new Vector2Int(x, y));
            }
            if (floorCells.Count == 0) return;

            float per100 = floorCells.Count / 100f;
            var solidTaken = new HashSet<Vector2Int>();

            for (int i = Mathf.RoundToInt(per100 * pal.candleDensity); i > 0; i--)
                SpawnCandle(propsT, RandomCell(rng, floorCells), cellSize, rng, candleMat);

            for (int i = Mathf.RoundToInt(per100 * pal.rubbleDensity); i > 0; i--)
                SpawnRubble(propsT, RandomCell(rng, floorCells), cellSize, rng, stoneMat);

            for (int i = Mathf.RoundToInt(per100 * pal.crateDensity); i > 0; i--)
                if (TryWallSpot(map, floorCells, rng, solidTaken, cellSize, out var pos, out var yaw))
                    SpawnCrates(propsT, pos, yaw, rng);

            // Oil barrels: the only way to refuel, a handful per level.
            int barrels = Mathf.Clamp(Mathf.RoundToInt(per100 * 0.8f), 2, 8);
            for (int i = 0; i < barrels; i++)
                if (TryWallSpot(map, floorCells, rng, solidTaken, cellSize, out var pos, out var yaw))
                    SpawnOilBarrel(propsT, pos, yaw, candleMat);

            foreach (var room in level.Rooms)
            {
                if (!rng.Chance(pal.columnChance)) continue;
                for (int i = rng.Range(1, 5); i > 0; i--)
                {
                    int cx = room.X + rng.Range(1, Mathf.Max(2, room.W - 1));
                    int cy = room.Y + rng.Range(1, Mathf.Max(2, room.H - 1));
                    if (map.IsWalkable(cx, cy))
                        SpawnColumn(propsT, new Vector2Int(cx, cy), cellSize, wallHeight, stoneMat);
                }
            }
        }

        // ---------------- placement ----------------

        static Vector2Int RandomCell(RngXorShift rng, List<Vector2Int> cells)
            => cells[rng.Range(0, cells.Count)];

        static Vector3 CellCenter(Vector2Int c, float cellSize)
            => new Vector3((c.x + 0.5f) * cellSize, 0f, (c.y + 0.5f) * cellSize);

        /// <summary>
        /// A free cell with rock on at least one side; returns a point pushed
        /// against that wall and a yaw facing away from it.
        /// </summary>
        static bool TryWallSpot(GridMap map, List<Vector2Int> cells, RngXorShift rng,
                                HashSet<Vector2Int> taken, float cs, out Vector3 pos, out float yaw)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var c = RandomCell(rng, cells);
                if (taken.Contains(c)) continue;
                int start = rng.Range(0, 4);
                for (int k = 0; k < 4; k++)
                {
                    var d = Dirs[(start + k) % 4];
                    if (map.IsWalkable(c.x + d.x, c.y + d.y)) continue;
                    taken.Add(c);
                    pos = CellCenter(c, cs) + new Vector3(d.x, 0f, d.y) * (cs * 0.5f - 0.38f)
                        + new Vector3(d.y, 0f, d.x) * rng.Range(-0.4f, 0.4f);
                    yaw = Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg;
                    return true;
                }
            }
            pos = default; yaw = 0f;
            return false;
        }

        static GameObject Prop(string name, Transform parent, Vector3 localPos, float yaw, float scale = 1f)
        {
            var prefab = Resources.Load<GameObject>("Props/" + name);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void AddBoxCollider(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(b.center);
            var s = go.transform.lossyScale;
            box.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
        }

        // ---------------- spawners ----------------

        static void SpawnCandle(Transform parent, Vector2Int cell, float cs, RngXorShift rng, Material mat)
        {
            var pos = CellCenter(cell, cs) + new Vector3(rng.Range(-0.6f, 0.6f), 0f, rng.Range(-0.6f, 0.6f));
            var holder = Prop("brass_candleholders", parent, pos, rng.Range(0f, 360f));
            Transform flame = null;
            float top;
            if (holder != null)
            {
                // The model ships three holders side by side: keep one, centred.
                int keep = rng.Range(0, holder.transform.GetChild(0).childCount);
                var set = holder.transform.GetChild(0);
                for (int i = set.childCount - 1; i >= 0; i--)
                    if (i != keep) Object.DestroyImmediate(set.GetChild(i).gameObject);
                var b = RendererBounds(holder);
                holder.transform.position += new Vector3(holder.transform.position.x - b.center.x, 0f,
                                                         holder.transform.position.z - b.center.z);
                top = RendererBounds(holder).max.y - holder.transform.position.y;
            }
            else
            {
                holder = Primitive(PrimitiveType.Cylinder, "Candle", parent, pos + Vector3.up * 0.12f,
                                   new Vector3(0.06f, rng.Range(0.1f, 0.22f), 0.06f), mat);
                Object.DestroyImmediate(holder.GetComponent<Collider>());
                top = holder.transform.localScale.y * 2f;
                var f = Primitive(PrimitiveType.Sphere, "Flame", parent, pos + Vector3.up * (top + 0.04f),
                                  new Vector3(0.025f, 0.06f, 0.025f), Resources.Load<Material>("Mat_Flame"));
                f.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Object.DestroyImmediate(f.GetComponent<Collider>());
                f.transform.SetParent(holder.transform, true);
                flame = f.transform;
            }

            var lightGo = new GameObject("CandleLight");
            lightGo.transform.SetParent(holder.transform, false);
            lightGo.transform.position = holder.transform.position + Vector3.up * (top + 0.1f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.6f, 0.25f);
            l.range = rng.Range(1.8f, 2.6f);      // a candle's pool, not a lamp
            l.intensity = rng.Range(0.5f, 0.9f);
            l.shadows = LightShadows.None;

            var flicker = holder.AddComponent<CandleFlicker>();
            flicker.flameLight = l;
            flicker.flame = flame;
        }

        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void SpawnRubble(Transform parent, Vector2Int cell, float cs, RngXorShift rng, Material mat)
        {
            // A small heap: one big stone and a couple of chips around it.
            var center = CellCenter(cell, cs) + new Vector3(rng.Range(-0.5f, 0.5f), 0f, rng.Range(-0.5f, 0.5f));
            int stones = rng.Range(1, 4);
            for (int i = 0; i < stones; i++)
            {
                float s = i == 0 ? rng.Range(0.5f, 0.9f) : rng.Range(0.2f, 0.45f);
                var p = center + (i == 0 ? Vector3.zero : new Vector3(rng.Range(-0.35f, 0.35f), 0f, rng.Range(-0.35f, 0.35f)));
                var rock = Prop("rock_07", parent, p, rng.Range(0f, 360f), s);
                if (rock == null)
                {
                    rock = Primitive(PrimitiveType.Cube, "Rubble", parent, p + Vector3.up * 0.08f,
                                     new Vector3(rng.Range(0.15f, 0.4f), rng.Range(0.1f, 0.25f), rng.Range(0.15f, 0.4f)) * s, mat);
                    Object.DestroyImmediate(rock.GetComponent<Collider>());
                }
                rock.transform.localRotation *= Quaternion.Euler(rng.Range(-12f, 12f), 0f, rng.Range(-12f, 12f));
            }
        }

        static void SpawnCrates(Transform parent, Vector3 pos, float yaw, RngXorShift rng)
        {
            var crate = Prop("wooden_crate_01", parent, pos, yaw + rng.Range(-15f, 15f), rng.Range(0.85f, 1.05f));
            if (crate == null) return;
            AddBoxCollider(crate);
            if (rng.Chance(0.35f)) // a second one stacked, slightly askew
            {
                var top = Prop("wooden_crate_01", crate.transform, new Vector3(0f, 0.6f, 0f), rng.Range(-25f, 25f), 0.85f);
                if (top != null) top.transform.localPosition += new Vector3(rng.Range(-0.06f, 0.06f), 0f, rng.Range(-0.06f, 0.06f));
            }
        }

        static void SpawnOilBarrel(Transform parent, Vector3 pos, float yaw, Material fallback)
        {
            var barrel = Prop("wine_barrel_01", parent, pos, yaw);
            if (barrel == null)
            {
                barrel = Primitive(PrimitiveType.Cylinder, "wine_barrel_01", parent, pos + Vector3.up * 0.5f,
                                   new Vector3(0.6f, 0.5f, 0.6f), fallback);
            }
            else AddBoxCollider(barrel);

            // A faint amber glow from the oil-soaked rim so the player can spot it.
            var glowGo = new GameObject("OilGlow");
            glowGo.transform.SetParent(barrel.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var l = glowGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.7f, 0.3f);
            l.range = 3.5f;
            l.intensity = 1.2f;
            l.shadows = LightShadows.None;

            barrel.AddComponent<OilBarrel>().glow = l;
        }

        static void SpawnColumn(Transform parent, Vector2Int cell, float cs, float height, Material mat)
            => Primitive(PrimitiveType.Cylinder, "Column", parent, CellCenter(cell, cs) + new Vector3(0f, height * 0.5f, 0f),
                         new Vector3(cs * 0.35f, height * 0.5f, cs * 0.35f), mat);
    }
}
