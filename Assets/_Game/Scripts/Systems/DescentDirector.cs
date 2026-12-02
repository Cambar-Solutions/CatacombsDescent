using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Enforces the GDD's core pillar, "the only way out is down", between
    /// levels: when the player reaches a level deeper than any before, the shaft
    /// they came down is sealed and a level left behind is regenerated with a
    /// fresh floor plan, so even a bypassed seal never leads back to the same
    /// tunnels. Inside a level, irreversibility is handled by <see cref="IronGate"/>
    /// (gates slam shut behind the player).
    ///
    /// It also rebuilds the level registry at startup (it isn't serialized).
    /// Attach to the player.
    /// </summary>
    public sealed class DescentDirector : MonoBehaviour
    {
        [Tooltip("The catacombs builder that owns the generated levels.")]
        public CatacombsBuilder builder;

        [Tooltip("Transform whose position locates the player. Defaults to this transform.")]
        public Transform player;

        [Tooltip("Seal the shaft behind the player when they descend a level.")]
        public bool sealBehind = true;

        [Tooltip("Regenerate tunnels the player has left behind.")]
        public bool mutateBehind = true;

        [Tooltip("How many levels above the player's current level to regenerate.")]
        [Min(1)] public int regenerateGap = 1;

        [Tooltip("How often (seconds) to sample the player's position.")]
        public float checkInterval = 0.2f;

        int _deepestReached = -1;
        float _timer;

        /// <summary>Level the player is in right now (-1 before the levels exist).</summary>
        public int CurrentLevel { get; private set; } = -1;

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

            CurrentLevel = LevelAtY(player != null ? player.position.y : 0f);
            _deepestReached = Mathf.Max(_deepestReached, CurrentLevel);
        }

        void Update()
        {
            if (builder == null || builder.Levels.Count == 0 || player == null) return;

            _timer += Time.deltaTime;
            if (_timer < checkInterval) return;
            _timer = 0f;

            int level = LevelAtY(player.position.y);
            if (level < 0) return;
            if (level > _deepestReached)
            {
                OnDescendedTo(level);
                _deepestReached = level;
            }
            CurrentLevel = level;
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
        /// stacked downward (TopY decreasing): the player belongs to the first
        /// level whose floor is at or below them. The margin covers a player in
        /// a flooded cell (its floor sits below TopY).
        /// </summary>
        public int LevelAtY(float y)
        {
            var levels = builder.Levels;
            if (levels.Count == 0) return -1;
            const float floorMargin = 1.5f;
            for (int i = 0; i < levels.Count; i++)
                if (y >= levels[i].TopY - floorMargin) return i;
            return levels.Count - 1;
        }
    }
}
