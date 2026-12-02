using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// A safe zone in the middle of a level: a stone pedestal with a warm orb.
    /// Walking into its radius saves a checkpoint (<see cref="CheckpointSystem.SaveAt"/>);
    /// once used it glows brighter. Built by <see cref="CheckpointSystem"/>.
    /// </summary>
    public sealed class CheckpointMarker : MonoBehaviour
    {
        public CatacombsBuilder builder;
        public int levelIndex;
        public int markerIndex;
        public float spawnHeight = 1.25f;
        public float radius = 1.55f;
        public Light glow;
        public Renderer orb;
        public Renderer ring;
        public float baseGlowIntensity = 2.2f;

        Transform _player;
        bool _wasInside, _saved;
        float _nextSave;

        void Update()
        {
            if (builder == null || !GameManager.IsPlaying) return;
            if (_player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p == null) return;
                _player = p.transform;
            }

            Vector3 d = _player.position - transform.position;
            float dy = Mathf.Abs(d.y);
            d.y = 0f;
            bool inside = d.sqrMagnitude <= radius * radius && dy < 3f;

            if (glow != null)
                glow.intensity = baseGlowIntensity + Mathf.Sin(Time.time * 2.1f + markerIndex) * 0.24f + (_saved ? 0.35f : 0f);

            // Right after a restore the player stands on the marker: don't save again.
            if (Time.time < CheckpointSystem.SuppressUntil) { _wasInside = inside; return; }

            if (inside && !_wasInside && Time.time >= _nextSave)
            {
                _nextSave = Time.time + 6f;
                CheckpointSystem.SaveAt(this);
            }
            _wasInside = inside;
        }

        /// <summary>Brighter, paler light: this checkpoint has been used.</summary>
        public void MarkSaved()
        {
            _saved = true;
            if (glow != null)
            {
                glow.color = new Color(1f, 0.86f, 0.55f);
                glow.intensity = baseGlowIntensity + 0.7f;
            }
            Tint(orb, new Color(1f, 0.9f, 0.62f, 1f));
            Tint(ring, new Color(1f, 0.86f, 0.5f, 0.75f));
        }

        static void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            var m = r.material;
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }
    }
}
