using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Enforces the GDD's core pillar — "the only way out is down" — at runtime,
    /// on two scales:
    ///
    ///   Within a level (the tunnel behind you): the director leaves a breadcrumb
    ///   trail of the grid cells the player walks. Once a cell falls far enough
    ///   behind (beyond <see cref="trailLength"/> cells of travelled path), it
    ///   caves in — a stone block with a collider fills it — so you cannot retrace
    ///   your steps back to where you started.
    ///
    ///   Between levels (dropping deeper): when the player descends into a level
    ///   deeper than any reached before, the shaft they fell through is sealed
    ///   (A) and a level left behind is regenerated with a fresh floor plan (B),
    ///   so even a bypassed seal never leads back to the same tunnels.
    ///
    /// Attach to the player (or any always-active object) and assign the builder.
    /// </summary>
    public sealed class DescentDirector : MonoBehaviour
    {

        [Tooltip("The catacombs builder that owns the generated levels.")]
        public CatacombsBuilder builder;

        [Tooltip("Transform whose position locates the player. Defaults to this transform.")]
        public Transform player;

        [Header("Collapse behind (within a level)")]
        [Tooltip("Cave in the tunnel behind the player so it can't be retraced.")]
        public bool collapseBehind = true;

        [Tooltip("How many of the most recent trail cells stay open behind the " +
                 "player. Cells older than this cave in. Higher = a longer safe " +
                 "tail before the walls close.")]
        [Min(1)] public int trailLength = 8;

        [Header("Between levels")]
        [Tooltip("Seal the shaft behind the player when they descend a level.")]
        public bool sealBehind = true;

        [Tooltip("Regenerate tunnels the player has left behind.")]
        public bool mutateBehind = true;

        [Tooltip("How many levels above the player's current level to regenerate.")]
        [Min(1)] public int regenerateGap = 1;

        [Tooltip("How often (seconds) to sample the player's position.")]
        public float checkInterval = 0.2f;

        int _currentLevel = -1;   // level the player is in right now
        int _deepestReached = -1; // deepest level the player has ever reached
        float _timer;

        // Breadcrumb of grid cells the player has walked in the CURRENT level, in
        // order. Reset whenever the player changes level. The last cell is where
        // they are now; older cells at the front collapse once the trail is long.
        readonly List<Vector2Int> _trail = new List<Vector2Int>();
        Vector2Int _lastCell = new Vector2Int(int.MinValue, int.MinValue);

        void Reset()
        {
            player = transform;
            builder = FindAnyObjectByType<CatacombsBuilder>();
        }

        void Start()
        {
            if (player == null) player = transform;
            if (builder == null) builder = FindAnyObjectByType<CatacombsBuilder>();

            // The Levels registry isn't serialized, so it's empty in Play. Build it
            // here directly (don't rely on the builder's own Awake ordering).
            if (builder != null && builder.Levels.Count == 0)
            {
                try { builder.Build(); }
                catch (System.Exception e) { Debug.LogError("[DescentDirector] builder.Build() failed: " + e); }
            }

            _currentLevel = LevelAtY(player != null ? player.position.y : 0f);
            _deepestReached = Mathf.Max(_deepestReached, _currentLevel);
        }

        void Update()
        {
            if (builder == null || builder.Levels.Count == 0 || player == null)
                return;

            _timer += Time.deltaTime;
            if (_timer < checkInterval) return;
            _timer = 0f;

            int level = LevelAtY(player.position.y);
            if (level < 0) return;

            if (level != _currentLevel)
            {
                // Moved to a new level: react to genuine descent, then reset the
                // trail so we start breadcrumbing the new tunnel from scratch.
                if (level > _deepestReached)
                {
                    OnDescendedTo(level);
                    _deepestReached = level;
                }
                _currentLevel = level;
                _trail.Clear();
                _lastCell = new Vector2Int(int.MinValue, int.MinValue);
            }

            if (collapseBehind)
                UpdateTrail(level);
        }

        /// <summary>
        /// Record the player's current cell and, once the trail is long enough,
        /// cave in the oldest cells so the path behind closes.
        /// </summary>
        void UpdateTrail(int level)
        {
            Vector2Int cell = builder.WorldToCell(player.position);

            // In 1-cell-wide tunnels the player can straddle a boundary and sample
            // the solid neighbour for a frame. Snap to the nearest walkable cell so
            // the trail follows the actual tunnel and every logged cell can cave in.
            cell = builder.NearestWalkable(level, cell);
            if (cell.x == int.MinValue) return; // no walkable cell nearby

            if (cell == _lastCell) return; // still in the same cell — nothing new
            _lastCell = cell;

            if (_trail.Count == 0 || _trail[_trail.Count - 1] != cell)
                _trail.Add(cell);

            // Collapse everything older than the safe tail. Keep the last
            // `trailLength` cells open and cave in the rest, once each.
            while (_trail.Count > trailLength)
            {
                Vector2Int old = _trail[0];
                _trail.RemoveAt(0);
                // Don't wall in the player: skip the cell they're in or adjacent to.
                if (Mathf.Abs(old.x - cell.x) + Mathf.Abs(old.y - cell.y) <= 1) continue;
                // Never cave in the only route to the exit.
                if (builder.WouldCutOffExit(level, old, cell)) continue;
                if (builder.CollapseCell(level, old)) { CameraFeel.Shake(0.3f); GameAudio.Rumble(0.6f); }
            }
        }

        /// <summary>The player just arrived, for the first time, at <paramref name="level"/>.</summary>
        void OnDescendedTo(int level)
        {
            if (sealBehind)
                builder.SealShaftInto(level);

            if (mutateBehind)
            {
                int target = level - regenerateGap;
                int bottom = builder.Levels.Count - 1;
                if (target >= 1 && target < bottom && target != level)
                    builder.RegenerateLevel(target);
            }
        }

        /// <summary>
        /// Which level index owns world height <paramref name="y"/>. Levels are
        /// stacked downward: level i spans from its TopY down to level i+1's TopY
        /// (the last level extends to -infinity).
        /// </summary>
        int LevelAtY(float y)
        {
            var levels = builder.Levels;
            if (levels.Count == 0) return -1;

            // Levels are stacked downward (TopY decreasing). The player belongs to
            // the first level whose floor is at or below them. The margin covers
            // a crawling player in flooded cells (floor sits below TopY) so they
            // are never mistaken for being in the level underneath; the gap
            // between levels (levelDrop) is far larger than this margin.
            const float floorMargin = 1.5f;
            for (int i = 0; i < levels.Count; i++)
                if (y >= levels[i].TopY - floorMargin) return i;
            return levels.Count - 1;
        }
    }
}
