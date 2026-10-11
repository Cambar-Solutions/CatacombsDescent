using System.Reflection;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Tracks the player's grip on their mind in the dark. Sanity is a 0..1 value
    /// that starts full. It bleeds away whenever the player is standing in
    /// darkness — that is, when the torch's <see cref="OilLamp"/> is not lit or its
    /// oil has fallen below a low threshold — and recovers, more slowly, whenever
    /// the lamp is throwing real light. If sanity ever hits zero the run ends.
    ///
    /// This component is fully decoupled: it finds the lamp via
    /// <see cref="Object.FindObjectOfType"/> and triggers game over through an
    /// optional <c>GameManager.Instance.TriggerGameOver(string)</c> resolved by
    /// reflection, so it compiles and runs whether or not a GameManager exists yet.
    /// </summary>
    public sealed class SanitySystem : MonoBehaviour
    {
        [Header("Sanity (0..1)")]
        [Range(0f, 1f)] public float sanity = 1f;

        [Header("Rates (per second)")]
        [Tooltip("How fast sanity drains while standing in darkness.")]
        public float drainPerSecond = 1f / 45f;   // ~45s of total dark to break
        [Tooltip("How fast sanity recovers while in light. Deliberately slower.")]
        public float recoverPerSecond = 1f / 120f;

        [Header("Darkness detection")]
        [Tooltip("Oil below this counts as darkness even if the lamp is still lit.")]
        [Range(0f, 1f)] public float lowOilThreshold = 0.08f;

        [Tooltip("Message passed to GameManager.TriggerGameOver when sanity breaks.")]
        public string gameOverMessage = "Tu cordura se rompio en la oscuridad";

        OilLamp _lamp;
        bool _broken;

        /// <summary>Current sanity, clamped to 0..1.</summary>
        public float Sanity => sanity;

        /// <summary>True while the player is currently in darkness.</summary>
        public bool InDarkness { get; private set; }

        void Awake()
        {
            sanity = Mathf.Clamp01(sanity);
        }

        void Update()
        {
            if (_broken) return;

            // Only tick while a run is actually being played.
            if (!GameManager.IsPlaying && GameManager.Instance != null) return;

            if (_lamp == null)
                _lamp = FindObjectOfType<OilLamp>();

            InDarkness = IsInDarkness();

            float delta = InDarkness
                ? -drainPerSecond * Time.deltaTime
                : recoverPerSecond * Time.deltaTime;

            sanity = Mathf.Clamp01(sanity + delta);

            if (sanity <= 0f)
                Break();
        }

        /// <summary>
        /// Dark when there is no lamp, the lamp is off, or its oil is critically
        /// low. Mirrors the lamp's own "goes dark" behaviour.
        /// </summary>
        bool IsInDarkness()
        {
            if (_lamp == null) return true;
            if (!_lamp.isLit) return true;
            if (_lamp.Oil <= lowOilThreshold) return true;
            return false;
        }

        void Break()
        {
            _broken = true;
            sanity = 0f;
            TriggerGameOver(gameOverMessage);
        }

        /// <summary>
        /// Calls <c>GameManager.Instance.TriggerGameOver(message)</c> if a
        /// GameManager type with that shape exists in the loaded assemblies.
        /// Resolved by reflection so this file compiles without the type present.
        /// </summary>
        static void TriggerGameOver(string message)
        {
            var gmType = System.Type.GetType("CatacombsDescent.GameManager")
                         ?? System.Type.GetType("GameManager");
            if (gmType == null) return;

            var instanceProp = gmType.GetProperty(
                "Instance", BindingFlags.Public | BindingFlags.Static);
            object instance = instanceProp != null ? instanceProp.GetValue(null) : null;
            if (instance == null) return;

            var method = gmType.GetMethod(
                "TriggerGameOver", BindingFlags.Public | BindingFlags.Instance,
                null, new[] { typeof(string) }, null);
            if (method == null) return;

            method.Invoke(instance, new object[] { message });
        }
    }
}
