using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// The narrow passage caving in (GDD §9 "túnel de huesos, colapsable"): after
    /// Benji's camera is taken, the roof collapses cell by cell along the route
    /// from the camera to the exit, a little slower than a crawling player. If
    /// the player is buried, or cut off from the exit, the run ends.
    /// </summary>
    public sealed class CollapseChase : MonoBehaviour
    {
        public CatacombsBuilder builder;
        public int levelIndex;
        public float startDelay = 3f;
        public float cellsPerSecond = 0.42f;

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
                    CameraFeel.Shake(0.25f);
                    if (i % 3 == 0) GameAudio.Rumble(0.6f);
                }
                if (_player != null && GameManager.IsPlaying)
                {
                    var here = builder.WorldToCell(_player.position);
                    if (here == _path[i] || !Reachable(res.Map, here, res.Exit))
                    {
                        GameManager.Instance?.TriggerGameOver("El pasaje se derrumbó sobre ti.");
                        yield break;
                    }
                }
                yield return new WaitForSeconds(1f / cellsPerSecond);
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
