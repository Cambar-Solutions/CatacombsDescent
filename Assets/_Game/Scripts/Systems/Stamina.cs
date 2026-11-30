using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// "Correr (limitado por resistencia)" from the GDD §4. Sprinting drains
    /// stamina; at zero the player is winded and cannot sprint again until it
    /// recovers past <see cref="recoverThreshold"/>. The only HUD is a thin,
    /// faint bar that appears while stamina is not full (GDD §16: minimal HUD).
    /// </summary>
    [DefaultExecutionOrder(-10)] // before CreativePlayer reads canSprint
    public sealed class Stamina : MonoBehaviour
    {
        [Tooltip("Seconds of continuous sprint from full.")]
        public float sprintSeconds = 6f;
        [Tooltip("Seconds to refill from empty once regeneration starts.")]
        public float refillSeconds = 5f;
        [Tooltip("Pause after sprinting before stamina regenerates.")]
        public float regenDelay = 1f;
        [Range(0f, 1f)] public float recoverThreshold = 0.35f;

        [Range(0f, 1f)] public float stamina = 1f;
        public bool Exhausted { get; private set; }
        public float Value => stamina;

        CreativePlayer _player;
        float _sinceSprint;
        Texture2D _tex;

        void Awake() => _player = GetComponent<CreativePlayer>();

        void Update()
        {
            if (_player == null) return;
            if (!GameManager.IsPlaying && GameManager.Instance != null) return;

            // IsSprinting reflects last frame's movement, which is what drained.
            if (_player.IsSprinting)
            {
                stamina = Mathf.Max(0f, stamina - Time.deltaTime / Mathf.Max(0.1f, sprintSeconds));
                _sinceSprint = 0f;
                if (stamina <= 0f) Exhausted = true;
            }
            else
            {
                _sinceSprint += Time.deltaTime;
                if (_sinceSprint >= regenDelay)
                    stamina = Mathf.Min(1f, stamina + Time.deltaTime / Mathf.Max(0.1f, refillSeconds));
                if (Exhausted && stamina >= recoverThreshold) Exhausted = false;
            }

            _player.canSprint = !Exhausted;
        }

        void OnGUI()
        {
            if (stamina >= 0.999f || !GameManager.IsPlaying || Journal.IsOpen) return;
            if (_tex == null)
            {
                _tex = new Texture2D(1, 1);
                _tex.SetPixel(0, 0, Color.white);
                _tex.Apply();
            }
            float w = 220f, h = 4f;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height - 40f, w, h);
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.4f);
            GUI.DrawTexture(r, _tex);
            GUI.color = Exhausted ? new Color(0.7f, 0.2f, 0.15f, 0.7f) : new Color(0.86f, 0.74f, 0.42f, 0.45f);
            GUI.DrawTexture(new Rect(r.x, r.y, w * stamina, h), _tex);
            GUI.color = prev;
        }
    }
}
