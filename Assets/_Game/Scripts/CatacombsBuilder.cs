using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Builds the full descending catacombs from procedurally generated floor
    /// plans. Each of the six GDD zones becomes one level; every level is placed
    /// deeper on the -Y axis than the last, and a vertical shaft links each exit
    /// to the next entrance so the whole thing reads as one continuous descent.
    ///
    /// Geometry is emitted as three combined meshes per level (floor, walls,
    /// ceiling) so each can take a different material. Colliders are added so the
    /// player can walk the tunnels.
    /// </summary>
    [ExecuteAlways]
    public sealed class CatacombsBuilder : MonoBehaviour
    {
        [Header("Seed")]
        public int seed = 1337;
        public bool randomizeSeedOnBuild = false;

        [Header("Level grid size (cells)")]
        public int levelWidth = 48;
        public int levelHeight = 48;

        [Header("World scale")]
        public float cellSize = 2f;          // metres per grid cell
        public float wallHeight = 2.6f;      // standard corridor height (level 0)
        public float minWallHeight = 1.9f;   // ceilings sink toward this as you descend
        public float crawlHeight = 1.1f;     // low ceiling forces crawling
        public float floodDepth = 0.9f;      // how far Water sits below the floor
        public float levelDrop = 12f;        // vertical gap between levels (marked descent)

        [Header("Surface irregularity")]
        public float floorJitter = 0.08f;    // subtle up/down on floor verts
        public float ceilJitter = 0.18f;     // subtle ceiling height variation
        public float wallJitter = 0f;        // (unused now — walls stay sealed)

        [Header("Materials (assigned by the editor generator)")]
        public Material floorMaterial;
        public Material wallMaterial;
        public Material rockMaterial;
        public Material boneMaterial;
        public Material candleMaterial;
        public Material clothMaterial;   // burlap: Los Colgados
        public Material waterMaterial;   // black still water surface
        public Material ossuaryMaterial; // stacked bones and skulls (Paris ossuary walls)

        [Tooltip("Height of the water surface above a flooded cell's sunken floor.")]
        public float waterLevel = 0.65f;

        [Header("Detail")]
        public bool scatterProps = true;

        // The six descending zones, in GDD order.
        static readonly ZoneKind[] Zones =
        {
            ZoneKind.UpperCatacombs,
            ZoneKind.FlamelChamber,
            ZoneKind.NarrowPassage,
            ZoneKind.FloodedGallery,
            ZoneKind.InfernalLevels,
            ZoneKind.TheBottom
        };

        public Vector3 PlayerSpawn { get; private set; }

        /// <summary>Candidate world positions for ghost faces (wall-adjacent,
        /// eye height). Populated during Build; consumed by the scene generator.</summary>
        public readonly List<Vector3> FaceSpots = new List<Vector3>();

        /// <summary>
        /// Everything the runtime needs to reason about one built level: its
        /// container GameObject, the floor plan it was meshed from, the world Y
        /// of its top, its ceiling height, and where its entrance/exit sit in the
        /// world. Lets the DescentDirector regenerate a level or seal the shaft
        /// that leads back up to it.
        /// </summary>
        public sealed class LevelRef
        {
            public int Index;
            public ZoneKind Zone;
            public GameObject Go;
            public LevelResult Result;
            public float TopY;
            public float Ceil;
            public Vector3 EntranceWorld;
            public Vector3 ExitWorld;
            /// <summary>The shaft dropping from the previous level's exit down to
            /// this level's entrance (null for level 0). Its top is where a seal
            /// plug is placed to block the way back up.</summary>
            public GameObject Shaft;
            public bool Sealed;
            public bool Regenerated;
            /// <summary>Cells that must never cave in (puzzles, hatch approach).</summary>
            public readonly HashSet<Vector2Int> Protected = new HashSet<Vector2Int>();
        }

        /// <summary>Built levels in descent order. Populated by Build().</summary>
        public readonly List<LevelRef> Levels = new List<LevelRef>();

        // The Levels registry lives in memory and is NOT serialized into the
        // scene — only the meshes the editor produced are saved. At runtime the
        // list is empty until Build() runs again; the DescentDirector triggers
        // that from its Start(), so no Awake rebuild is needed here.

        public void Build()
        {
            Clear();
            FaceSpots.Clear();
            Levels.Clear();
            if (randomizeSeedOnBuild) seed = System.Environment.TickCount;

            float levelTopY = 0f;
            Vector3 prevExitWorld = Vector3.zero;
            bool firstLevel = true;

            for (int i = 0; i < Zones.Length; i++)
            {
                var zone = Zones[i];
                var result = LevelGenerator.Generate(zone, i, levelWidth, levelHeight, seed);

                var levelGo = new GameObject($"Level_{i}_{zone}");
                levelGo.transform.SetParent(transform, false);
                levelGo.transform.localPosition = new Vector3(0f, levelTopY, 0f);

                // Ceilings sink as the descent deepens — the tunnels close in.
                float t = (Zones.Length > 1) ? (float)i / (Zones.Length - 1) : 0f;
                float levelCeil = Mathf.Lerp(wallHeight, minWallHeight, t);

                BuildLevelMesh(levelGo, result, levelCeil);
                CollectFaceSpots(result, levelTopY, levelCeil);

                if (scatterProps)
                    PropScatterer.Scatter(levelGo.transform, result, seed,
                        cellSize, wallHeight, crawlHeight,
                        boneMaterial, rockMaterial, candleMaterial);

                // World-space entrance/exit for shaft linking + spawn.
                Vector3 entranceWorld = CellToWorld(result.Entrance, levelTopY);
                Vector3 exitWorld = CellToWorld(result.Exit, levelTopY);

                var lref = new LevelRef
                {
                    Index = i,
                    Zone = zone,
                    Go = levelGo,
                    Result = result,
                    TopY = levelTopY,
                    Ceil = levelCeil,
                    EntranceWorld = entranceWorld,
                    ExitWorld = exitWorld,
                };

                if (firstLevel)
                {
                    // Spawn at the centre of the entrance cell, just above the floor.
                    PlayerSpawn = entranceWorld + new Vector3(cellSize * 0.5f, 1.2f, cellSize * 0.5f);
                    firstLevel = false;
                }
                else
                {
                    // Vertical shaft from the previous exit down to this entrance.
                    lref.Shaft = BuildShaft(levelGo.transform.parent, prevExitWorld, entranceWorld, levelCeil);
                }

                Levels.Add(lref);

                prevExitWorld = exitWorld;
                levelTopY -= (levelCeil + levelDrop); // descend, gap grows with the drop
            }
        }

        // -------------------------------------------------------------------
        // Runtime mutation — descent is irreversible, and the ground you left
        // behind is not the ground you'll find if you turn back.
        // -------------------------------------------------------------------

        /// <summary>
        /// Regenerate a single already-built level in place with a fresh sub-seed:
        /// a brand new floor plan, mesh and colliders replace the old ones, while
        /// the level keeps its world position and ceiling. Used to mutate tunnels
        /// the player has already passed so backtracking never leads to the same
        /// place. Level 0 (the entrance) and the bottom are never mutated.
        /// </summary>
        public void RegenerateLevel(int index)
        {
            if (index < 0 || index >= Levels.Count) return;
            var lref = Levels[index];
            if (lref == null || lref.Go == null) return;

            // Fresh sub-seed derived from the original so it stays deterministic
            // per run yet differs from the first incarnation of this level.
            int subSeed = unchecked(seed ^ ((index + 1) * 0x2545F491) ^ 0x51ED270B);
            var result = LevelGenerator.Generate(lref.Zone, index, levelWidth, levelHeight, subSeed);

            // Tear down the old geometry/props inside this level's container.
            for (int i = lref.Go.transform.childCount - 1; i >= 0; i--)
            {
                var c = lref.Go.transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }

            // Re-mesh + re-scatter at the same Y/ceiling.
            BuildLevelMesh(lref.Go, result, lref.Ceil);
            if (scatterProps)
                PropScatterer.Scatter(lref.Go.transform, result, subSeed,
                    cellSize, wallHeight, crawlHeight,
                    boneMaterial, rockMaterial, candleMaterial);

            lref.Result = result;
            lref.EntranceWorld = CellToWorld(result.Entrance, lref.TopY);
            lref.ExitWorld = CellToWorld(result.Exit, lref.TopY);
            lref.Regenerated = true;
        }

        /// <summary>
        /// Seal the shaft that drops into <paramref name="index"/> with a solid
        /// plug (with collider) at its top, so the player who dropped through can
        /// never climb back up. Idempotent. Returns true if a seal was placed.
        /// </summary>
        public bool SealShaftInto(int index)
        {
            if (index < 0 || index >= Levels.Count) return false;
            var lref = Levels[index];
            if (lref == null || lref.Sealed || lref.Shaft == null) return false;

            // The shaft runs from the previous level's exit (top) down to this
            // level's entrance (bottom). Cap it near the top with a thick slab.
            float topY = (index > 0) ? Levels[index - 1].ExitWorld.y : lref.TopY;
            Vector3 pos = new Vector3(lref.EntranceWorld.x + cellSize * 0.5f, topY - cellSize * 0.5f, lref.EntranceWorld.z + cellSize * 0.5f);

            var plug = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plug.name = "ShaftSeal";
            plug.transform.SetParent(lref.Shaft.transform, false);
            plug.transform.position = pos;
            plug.transform.localScale = new Vector3(cellSize * 1.2f, cellSize * 0.6f, cellSize * 1.2f);
            if (rockMaterial != null)
            {
                var mr = plug.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = rockMaterial;
            }
            // BoxCollider comes with the primitive — that's the wall back up.

            lref.Sealed = true;
            return true;
        }

        /// <summary>
        /// Grid cell the player occupies within a level, from a world position.
        /// Levels are not translated in X/Z, so world X/Z map straight onto grid
        /// coordinates via cellSize.
        /// </summary>
        public Vector2Int WorldToCell(Vector3 worldPos)
        {
            int cx = Mathf.FloorToInt(worldPos.x / cellSize);
            int cy = Mathf.FloorToInt(worldPos.z / cellSize);
            return new Vector2Int(cx, cy);
        }

        /// <summary>
        /// Nearest walkable cell to <paramref name="cell"/> within a level's floor
        /// plan (searched in growing rings, up to 2 cells out). Returns a cell with
        /// x == int.MinValue if none is close — so the trail never logs a cell that
        /// can't be collapsed. Cheap: at most a 5x5 scan.
        /// </summary>
        public Vector2Int NearestWalkable(int levelIndex, Vector2Int cell)
        {
            if (levelIndex < 0 || levelIndex >= Levels.Count)
                return new Vector2Int(int.MinValue, int.MinValue);
            var map = Levels[levelIndex].Result.Map;
            if (map.IsWalkable(cell.x, cell.y)) return cell;
            for (int r = 1; r <= 2; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int x = cell.x + dx, y = cell.y + dy;
                if (map.IsWalkable(x, y)) return new Vector2Int(x, y);
            }
            return new Vector2Int(int.MinValue, int.MinValue);
        }

        /// <summary>
        /// Collapse one walkable cell of a level: drops a stone block (with
        /// collider) that fills the cell from floor to ceiling and marks the cell
        /// solid in the floor plan. Used to cave in the tunnel behind the player
        /// so the path they walked can't be retraced. Returns true if it collapsed
        /// a previously-walkable cell.
        /// </summary>
        public bool CollapseCell(int levelIndex, Vector2Int cell)
        {
            if (levelIndex < 0 || levelIndex >= Levels.Count) return false;
            var lref = Levels[levelIndex];
            if (lref == null || lref.Go == null) return false;
            var map = lref.Result.Map;
            if (!map.InBounds(cell.x, cell.y)) return false;

            Cell c = map[cell.x, cell.y];
            // Only collapse actual tunnel; never seal the entrance/exit cells (so
            // the descent stays traversable) and skip already-solid rock.
            if (c == Cell.Rock || c == Cell.Entrance || c == Cell.Exit) return false;
            if (lref.Protected.Contains(cell)) return false;

            // Block spanning the whole cell, floor to ceiling, so it reads as a
            // cave-in and physically walls the tunnel off.
            float top = lref.Ceil;
            float baseY = (c == Cell.Water) ? -floodDepth : 0f;
            float h = top - baseY + floorJitter + 0.2f;
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Collapse";
            block.transform.SetParent(lref.Go.transform, false);
            // Local position: cell centre in X/Z, mid-height in Y (level GO already
            // sits at TopY, so local Y is measured from the level floor).
            block.transform.localPosition = new Vector3(
                (cell.x + 0.5f) * cellSize,
                baseY + h * 0.5f,
                (cell.y + 0.5f) * cellSize);
            block.transform.localScale = new Vector3(cellSize * 1.05f, h, cellSize * 1.05f);
            if (rockMaterial != null)
            {
                var mr = block.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = rockMaterial;
            }
            // BoxCollider ships with the primitive — that's the wall.

            map[cell.x, cell.y] = Cell.Rock; // the plan now agrees: this is stone
            return true;
        }

        /// <summary>
        /// True if turning <paramref name="cell"/> to rock would leave the level
        /// exit unreachable from <paramref name="from"/>. Used to stop a cave-in
        /// from soft-locking the player (e.g. after walking into a dead end and
        /// turning back along the only route).
        /// </summary>
        public bool WouldCutOffExit(int levelIndex, Vector2Int cell, Vector2Int from)
        {
            if (levelIndex < 0 || levelIndex >= Levels.Count) return false;
            var res = Levels[levelIndex].Result;
            var map = res.Map;
            if (!map.InBounds(from.x, from.y) || !map.IsWalkable(from.x, from.y)) return false;
            if (from == cell) return true;

            var seen = new bool[map.Width * map.Height];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            seen[from.y * map.Width + from.x] = true;
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                if (p == res.Exit) return false;
                for (int d = 0; d < 4; d++)
                {
                    int nx = p.x + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int ny = p.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (!map.IsWalkable(nx, ny) || (nx == cell.x && ny == cell.y)) continue;
                    int i = ny * map.Width + nx;
                    if (seen[i]) continue;
                    seen[i] = true;
                    queue.Enqueue(new Vector2Int(nx, ny));
                }
            }
            return true;
        }

        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
        }

        Vector3 CellToWorld(Vector2Int cell, float topY)
            => new Vector3(cell.x * cellSize, topY, cell.y * cellSize);

        // Gather wall-adjacent walkable cells as candidate spots for ghost faces:
        // positioned just off the wall face, at roughly eye height, so a face
        // reads as peering out of the stone from down the tunnel.
        void CollectFaceSpots(LevelResult level, float topY, float levelCeil)
        {
            var map = level.Map;
            float eye = Mathf.Min(1.5f, levelCeil - 0.4f);
            var dirs = new (int dx, int dy)[] { (1, 0), (-1, 0), (0, 1), (0, -1) };

            for (int y = 1; y < map.Height - 1; y++)
            for (int x = 1; x < map.Width - 1; x++)
            {
                var c = map[x, y];
                if (!Generation.GridMap.IsWalkable(c) || c == Cell.Crawl) continue;

                foreach (var d in dirs)
                {
                    if (map.Get(x + d.dx, y + d.dy) != Cell.Rock) continue;
                    // One candidate per wall-adjacent cell is plenty; the runtime
                    // pool samples a subset. Keep the count sane on big maps.
                    if (((x * 7 + y * 13) % 5) != 0) break; // ~1 in 5 wall cells

                    float wx = (x + 0.5f) * cellSize + d.dx * (cellSize * 0.42f);
                    float wz = (y + 0.5f) * cellSize + d.dy * (cellSize * 0.42f);
                    FaceSpots.Add(new Vector3(wx, topY + eye, wz));
                    break;
                }
            }
        }

        // -------------------------------------------------------------------
        // Mesh building
        // -------------------------------------------------------------------
        void BuildLevelMesh(GameObject parent, LevelResult level, float levelCeil)
        {
            var map = level.Map;
            var floor = new MeshData();
            var ceil = new MeshData();
            var walls = new MeshData();
            var water = new MeshData();

            // Per-corner surface relief, keyed by grid corner so adjacent cells
            // share the same corner height (watertight between quads — the seams
            // that leaked light were wall-vs-ceiling, fixed by overlapping walls).
            float FloorH(int gx, int gz) => CornerNoise(gx, gz, 0) * floorJitter;
            float CeilH(int gx, int gz) => levelCeil + CornerNoise(gx, gz, 1) * ceilJitter;

            for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                Cell c = map[x, y];
                if (c == Cell.Rock) continue;

                // Crawl passages keep their forced-low ceiling; others use the
                // level ceiling with per-corner variation for an uneven roof.
                bool crawl = c == Cell.Crawl;
                float fx = x * cellSize, fz = y * cellSize;
                float baseFloor = (c == Cell.Water) ? -floodDepth : 0f;

                // Floor quad (facing up) — corners nudged for an uneven floor.
                floor.AddQuadV(
                    new Vector3(fx, baseFloor + FloorH(x, y), fz),
                    new Vector3(fx + cellSize, baseFloor + FloorH(x + 1, y), fz),
                    new Vector3(fx + cellSize, baseFloor + FloorH(x + 1, y + 1), fz + cellSize),
                    new Vector3(fx, baseFloor + FloorH(x, y + 1), fz + cellSize),
                    cellSize);

                // Flooded cell: a flat sheet of black water over the sunken floor.
                if (c == Cell.Water)
                {
                    float wy = baseFloor + waterLevel;
                    water.AddQuadV(
                        new Vector3(fx, wy, fz), new Vector3(fx + cellSize, wy, fz),
                        new Vector3(fx + cellSize, wy, fz + cellSize), new Vector3(fx, wy, fz + cellSize),
                        cellSize);
                }

                // Ceiling quad (facing down) — flat for crawl, uneven otherwise.
                float ch00 = crawl ? crawlHeight : CeilH(x, y);
                float ch10 = crawl ? crawlHeight : CeilH(x + 1, y);
                float ch11 = crawl ? crawlHeight : CeilH(x + 1, y + 1);
                float ch01 = crawl ? crawlHeight : CeilH(x, y + 1);
                ceil.AddQuadV(
                    new Vector3(fx, ch01, fz + cellSize),
                    new Vector3(fx + cellSize, ch11, fz + cellSize),
                    new Vector3(fx + cellSize, ch10, fz),
                    new Vector3(fx, ch00, fz),
                    cellSize);

                // Walls where a neighbour is solid Rock (or out of bounds).
                // Wall top rises above the HIGHEST the jittered ceiling can go
                // (levelCeil + ceilJitter) plus a margin, and the base starts
                // below the floor — so walls always overlap both planes and no
                // light leaks through a seam.
                float ceilMax = (crawl ? crawlHeight : levelCeil) + ceilJitter;
                float wallTop = ceilMax + 0.1f;
                float wallBase = baseFloor - floorJitter - 0.1f;
                float wh = wallTop - wallBase;
                if (map.Get(x, y - 1) == Cell.Rock) // south face
                    walls.AddWall(new Vector3(fx, wallBase, fz), new Vector3(fx + cellSize, wallBase, fz), wh);
                if (map.Get(x, y + 1) == Cell.Rock) // north face
                    walls.AddWall(new Vector3(fx + cellSize, wallBase, fz + cellSize), new Vector3(fx, wallBase, fz + cellSize), wh);
                if (map.Get(x - 1, y) == Cell.Rock) // west face
                    walls.AddWall(new Vector3(fx, wallBase, fz + cellSize), new Vector3(fx, wallBase, fz), wh);
                if (map.Get(x + 1, y) == Cell.Rock) // east face
                    walls.AddWall(new Vector3(fx + cellSize, wallBase, fz), new Vector3(fx + cellSize, wallBase, fz + cellSize), wh);
            }

            bool infernal = level.Zone == ZoneKind.InfernalLevels || level.Zone == ZoneKind.TheBottom;
            // The ossuary proper lines the upper tunnels and the bone passage.
            bool ossuary = ossuaryMaterial != null &&
                           (level.Zone == ZoneKind.UpperCatacombs || level.Zone == ZoneKind.NarrowPassage);
            CreatePiece(parent, "Floor", floor, floorMaterial, addCollider: true);
            CreatePiece(parent, "Walls", walls, infernal ? rockMaterial : ossuary ? ossuaryMaterial : wallMaterial, addCollider: true);
            CreatePiece(parent, "Ceiling", ceil, rockMaterial, addCollider: true); // crawl roofs must stop a standing player
            CreatePiece(parent, "Water", water, waterMaterial != null ? waterMaterial : floorMaterial, addCollider: false);
        }

        // Hashed value noise in [-1,1] at an integer grid corner. Shared corners
        // between neighbouring cells produce the same value, so the surface stays
        // watertight while still looking irregular.
        static float CornerNoise(int x, int y, int channel)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(channel * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h / (float)uint.MaxValue) * 2f - 1f;
            }
        }

        void CreatePiece(GameObject parent, string name, MeshData data, Material mat, bool addCollider)
        {
            if (data.Vertices.Count == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);

            var mesh = data.ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;

            if (addCollider)
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // A simple vertical shaft (open box) linking two levels.
        GameObject BuildShaft(Transform root, Vector3 topExit, Vector3 bottomEntrance, float bottomCeil)
        {
            var go = new GameObject("Shaft");
            go.transform.SetParent(root, false);
            var data = new MeshData();

            float r = cellSize * 0.5f;
            float x = bottomEntrance.x + r, z = bottomEntrance.z + r;
            // The shaft lives in the rock BETWEEN levels: it starts above the lower
            // level's ceiling, so its walls never box the player into the entrance cell.
            float top = topExit.y, bottom = bottomEntrance.y + bottomCeil + ceilJitter + 0.1f;

            // Four inward-facing walls of the shaft.
            data.AddWallVertical(new Vector3(x - r, bottom, z - r), new Vector3(x + r, bottom, z - r), top - bottom);
            data.AddWallVertical(new Vector3(x + r, bottom, z + r), new Vector3(x - r, bottom, z + r), top - bottom);
            data.AddWallVertical(new Vector3(x - r, bottom, z + r), new Vector3(x - r, bottom, z - r), top - bottom);
            data.AddWallVertical(new Vector3(x + r, bottom, z - r), new Vector3(x + r, bottom, z + r), top - bottom);

            CreatePiece(go, "ShaftWalls", data, rockMaterial, addCollider: true);
            return go;
        }

        // -------------------------------------------------------------------
        // Mesh accumulator
        // -------------------------------------------------------------------
        class MeshData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Vector3> Normals = new List<Vector3>();

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float uvScale)
            {
                int i = Vertices.Count;
                Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
                Normals.Add(normal); Normals.Add(normal); Normals.Add(normal); Normals.Add(normal);
                Uvs.Add(new Vector2(0, 0));
                Uvs.Add(new Vector2(uvScale, 0));
                Uvs.Add(new Vector2(uvScale, uvScale));
                Uvs.Add(new Vector2(0, uvScale));
                Triangles.Add(i); Triangles.Add(i + 2); Triangles.Add(i + 1);
                Triangles.Add(i); Triangles.Add(i + 3); Triangles.Add(i + 2);
            }

            // Quad whose corners may be displaced (uneven floor/ceiling). The
            // face normal is derived from the actual corner positions so lighting
            // reacts to the bumps instead of staying flat.
            public void AddQuadV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uvScale)
            {
                Vector3 n = Vector3.Cross(c - a, b - a).normalized;
                if (n == Vector3.zero) n = Vector3.up;
                int i = Vertices.Count;
                Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
                Normals.Add(n); Normals.Add(n); Normals.Add(n); Normals.Add(n);
                Uvs.Add(new Vector2(0, 0));
                Uvs.Add(new Vector2(uvScale, 0));
                Uvs.Add(new Vector2(uvScale, uvScale));
                Uvs.Add(new Vector2(0, uvScale));
                Triangles.Add(i); Triangles.Add(i + 2); Triangles.Add(i + 1);
                Triangles.Add(i); Triangles.Add(i + 3); Triangles.Add(i + 2);
            }

            // Wall from p0 to p1 rising by height. Double-sided so it never
            // appears see-through regardless of which way the face was wound.
            public void AddWall(Vector3 p0, Vector3 p1, float height)
            {
                AddWallInternal(p0, p1, height, 0f, null);
            }

            // Wall with a small random inward/outward push on its top edge, for
            // rough, non-flat stone faces. Uses the shared RNG so it's seed-stable.
            public void AddWall(Vector3 p0, Vector3 p1, float height, Generation.RngXorShift rng, float jitter)
            {
                AddWallInternal(p0, p1, height, jitter, rng);
            }

            void AddWallInternal(Vector3 p0, Vector3 p1, float height, float jitter, Generation.RngXorShift rng)
            {
                Vector3 up = Vector3.up * height;
                Vector3 dir = (p1 - p0);
                Vector3 normal = Vector3.Cross(Vector3.up, dir).normalized;
                float len = dir.magnitude;

                // Push the top edge along the wall normal a touch so the surface
                // isn't a perfect plane (subtle relief; floor edge stays put so
                // the wall never detaches from the floor).
                Vector3 topOffset = Vector3.zero;
                if (rng != null && jitter > 0f)
                    topOffset = normal * rng.Range(-jitter, jitter);

                Vector3 t0 = p0 + up + topOffset;
                Vector3 t1 = p1 + up + topOffset;

                int i = Vertices.Count;
                Vertices.Add(p0); Vertices.Add(p1); Vertices.Add(t1); Vertices.Add(t0);
                for (int n = 0; n < 4; n++) Normals.Add(normal);
                Uvs.Add(new Vector2(0, 0));
                Uvs.Add(new Vector2(len, 0));
                Uvs.Add(new Vector2(len, height));
                Uvs.Add(new Vector2(0, height));
                // Front face
                Triangles.Add(i); Triangles.Add(i + 2); Triangles.Add(i + 1);
                Triangles.Add(i); Triangles.Add(i + 3); Triangles.Add(i + 2);
                // Back face: its own vertices with the flipped normal, or the side
                // facing the player would be lit from behind and render black.
                int j = Vertices.Count;
                Vertices.Add(p0); Vertices.Add(p1); Vertices.Add(t1); Vertices.Add(t0);
                for (int n = 0; n < 4; n++) Normals.Add(-normal);
                Uvs.Add(new Vector2(0, 0));
                Uvs.Add(new Vector2(len, 0));
                Uvs.Add(new Vector2(len, height));
                Uvs.Add(new Vector2(0, height));
                Triangles.Add(j); Triangles.Add(j + 1); Triangles.Add(j + 2);
                Triangles.Add(j); Triangles.Add(j + 2); Triangles.Add(j + 3);
            }

            public void AddWallVertical(Vector3 p0, Vector3 p1, float height) => AddWall(p0, p1, height);

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
