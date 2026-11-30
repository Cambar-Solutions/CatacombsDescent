using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Watches the player's descent and declares victory once they reach the
    /// deepest level — the <see cref="ZoneKind.TheBottom"/> ritual chamber, the
    /// GDD goal. Rather than a physical trigger volume (which would need wiring in
    /// the generated scene), it polls on a cheap interval: every ~0.3s it finds
    /// the player by tag and the bottom level via the builder, and when the
    /// player's world Y has dropped to within <see cref="arrivalTolerance"/> of
    /// the bottom level's top Y it calls <see cref="GameManager.TriggerVictory"/>.
    ///
    /// Levels have LOWER world Y the deeper they are, and the builder's Levels
    /// registry is empty until <c>DescentDirector.Start()</c> rebuilds it — so
    /// this component tolerates an empty list and simply keeps waiting.
    ///
    /// Attach to any always-active object (the Player works well).
    /// </summary>
    public sealed class VictoryTrigger : MonoBehaviour
    {
        [Tooltip("The catacombs builder that owns the generated levels. Found " +
                 "automatically if left unset.")]
        public CatacombsBuilder builder;

        [Tooltip("Transform used as the player. Found by the 'Player' tag if unset.")]
        public Transform player;

        [Tooltip("How often (seconds) to check the player's depth.")]
        public float checkInterval = 0.3f;

        [Tooltip("How close (world units) the player's Y must get to the bottom " +
                 "level's top Y to count as having arrived.")]
        public float arrivalTolerance = 2f;

        float _timer;
        bool _fired;

        void Start()
        {
            if (builder == null) builder = FindObjectOfType<CatacombsBuilder>();
            if (player == null)
            {
                var tagged = GameObject.FindWithTag("Player");
                if (tagged != null) player = tagged.transform;
            }
        }

        void Update()
        {
            if (_fired) return;
            // With El Reflejo in the chamber, victory comes from the ritual, not arrival.
            if (ReflectionBoss.Exists) return;

            _timer += Time.deltaTime;
            if (_timer < checkInterval) return;
            _timer = 0f;

            // Re-acquire lazily in case the scene wasn't fully set up at Start.
            if (builder == null) builder = FindObjectOfType<CatacombsBuilder>();
            if (player == null)
            {
                var tagged = GameObject.FindWithTag("Player");
                if (tagged != null) player = tagged.transform;
            }
            if (builder == null || player == null) return;

            // Levels is rebuilt at runtime in DescentDirector.Start(); until then
            // it's empty. Just wait — a later tick will see the populated list.
            var levels = builder.Levels;
            if (levels == null || levels.Count == 0) return;

            // Find the bottom level (the ritual chamber). Normally it's the last
            // entry, but scan for the zone so a reordering can't break this.
            CatacombsBuilder.LevelRef bottom = null;
            for (int i = levels.Count - 1; i >= 0; i--)
            {
                if (levels[i] != null && levels[i].Zone == ZoneKind.TheBottom)
                {
                    bottom = levels[i];
                    break;
                }
            }
            if (bottom == null) bottom = levels[levels.Count - 1];
            if (bottom == null) return;

            // Deeper = lower Y. The player has arrived once their Y has descended
            // to within tolerance of (or below) the bottom level's top.
            if (player.position.y <= bottom.TopY + arrivalTolerance)
            {
                _fired = true;
                if (GameManager.Instance != null)
                    GameManager.Instance.TriggerVictory();
                else
                    Debug.LogWarning("[VictoryTrigger] Reached the bottom but no GameManager in scene.");
            }
        }
    }
}
