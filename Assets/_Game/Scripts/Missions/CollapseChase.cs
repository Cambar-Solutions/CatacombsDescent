using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// The narrow passage caving in (GDD §9 "túnel de huesos, colapsable"): after
    /// Benji's camera is taken, the roof collapses cell by cell along the route
    /// from the camera to the exit. It starts close to crawling speed and keeps
    /// accelerating, so the last stretch has to be crawled at full pace (Shift);
    /// stones rain down a few cells ahead as a warning. Difficulty scales it.
    /// If the player is buried, or cut off from the exit, the run ends.
    /// </summary>
    public sealed class CollapseChase : MonoBehaviour
    {
        public CatacombsBuilder builder;
        public int levelIndex;
        public float startDelay = 2f;
        [Tooltip("Cells per second when it starts (crawling is about 0.56).")]
        public float startCellsPerSecond = 0.45f;
        [Tooltip("Each collapsed cell makes the next one come this much sooner.")]
        public float accelPerCell = 0.012f;
        [Tooltip("Top speed. Crawling is 0.56 cells/s; crawl-sprinting with stamina averages about 0.8, so only a player who keeps sprinting gets out.")]
        public float maxCellsPerSecond = 0.72f;
        public int debrisAhead = 2;

        public static float DifficultyFactor => GameSettings.Current switch
        {
            Difficulty.Explorador => 0.85f,
            Difficulty.Descenso => 1.1f,
            _ => 1f,
        };

        /// <summary>Seconds until cell <paramref name="i"/> of the path falls after the previous one.</summary>
        public float IntervalFor(int i) =>
            1f / (Mathf.Min(maxCellsPerSecond, startCellsPerSecond + accelPerCell * i) * DifficultyFactor);

        List<Vector2Int> _path;
        Transform _player;
        bool _running;

        public void Begin(Vector2Int from)
        {
            if (_running) return;
            var res = builder.Levels[levelIndex].Result;
            _path = ShortestPath(res.Map, from, res.Exit);
            if (_path == null) return;
            _player = GameObject.FindWithTag("Player")?.transform;
            _running = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            CameraFeel.Shake(0.8f);
            GameAudio.Rumble(1f);
            HudMessage.Show("El techo cruje sobre ti... ¡Se viene abajo! ¡Sal de aquí!", 4f);
            yield return new WaitForSeconds(startDelay);

            var res = builder.Levels[levelIndex].Result;
            // Leave the last cells (the exit and its approach) standing.
            for (int i = 0; i < _path.Count - 2; i++)
            {
                if (builder.CollapseCell(levelIndex, _path[i]))
                {
                    CameraFeel.Shake(0.25f + Mathf.Min(0.25f, i * 0.01f));
                    if (i % 3 == 0) GameAudio.Rumble(0.6f);
                }
                int ahead = i + debrisAhead;
                if (ahead < _path.Count - 2) StartCoroutine(Debris(_path[ahead]));
                if (_player != null && GameManager.IsPlaying)
                {
                    var here = builder.WorldToCell(_player.position);
                    if (here == _path[i] || !Reachable(res.Map, here, res.Exit))
                    {
                        GameManager.Instance?.TriggerGameOver("El pasaje se derrumbó sobre ti.");
                        yield break;
                    }
                }
                yield return new WaitForSeconds(IntervalFor(i));
            }
        }

        /// <summary>A few stones falling from the roof onto <paramref name="cell"/>: visual only, no collider.</summary>
        IEnumerator Debris(Vector2Int cell)
        {
            var level = builder.Levels[levelIndex];
            if (level?.Go == null) yield break;
            var prefab = Resources.Load<GameObject>("Props/rock_07");
            float cs = builder.cellSize;
            var stones = new List<(Transform t, float speed)>();
            for (int k = 0; k < 3; k++)
            {
                var local = new Vector3((cell.x + Random.Range(0.25f, 0.75f)) * cs, builder.crawlHeight - 0.1f,
                                        (cell.y + Random.Range(0.25f, 0.75f)) * cs);
                Transform s = prefab != null
                    ? Instantiate(prefab, level.Go.transform, false).transform
                    : RenderUtil.Part(PrimitiveType.Cube, level.Go.transform, local, Vector3.one * 0.18f, builder.rockMaterial);
                s.localPosition = local;
                s.localRotation = Random.rotation;
                if (prefab != null) s.localScale = Vector3.one * Random.Range(0.25f, 0.45f);
                stones.Add((s, 0f));
            }
            GameAudio.At(SoundBank.BoneCrack, level.Go.transform.TransformPoint(stones[0].t.localPosition), 0.5f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                for (int k = 0; k < stones.Count; k++)
                {
                    var (s, v) = stones[k];
                    if (s == null) continue;
                    v += 9.8f * Time.deltaTime;
                    var p = s.localPosition;
                    p.y = Mathf.Max(0.05f, p.y - v * Time.deltaTime);
                    s.localPosition = p;
                    stones[k] = (s, p.y <= 0.05f ? 0f : v);
                }
                yield return null;
            }
        }

        static bool Reachable(Generation.GridMap map, Vector2Int a, Vector2Int b) => ShortestPath(map, a, b) != null;

        static List<Vector2Int> ShortestPath(Generation.GridMap map, Vector2Int from, Vector2Int to)
        {
            if (!map.IsWalkable(from.x, from.y)) return null;
            var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                if (p == to)
                {
                    var path = new List<Vector2Int>();
                    for (var c = to; c != from; c = prev[c]) path.Add(c);
                    path.Add(from);
                    path.Reverse();
                    return path;
                }
                foreach (var n in new[] { new Vector2Int(p.x + 1, p.y), new Vector2Int(p.x - 1, p.y), new Vector2Int(p.x, p.y + 1), new Vector2Int(p.x, p.y - 1) })
                    if (map.IsWalkable(n.x, n.y) && !prev.ContainsKey(n)) { prev[n] = p; q.Enqueue(n); }
            }
            return null;
        }
    }
}
