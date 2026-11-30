using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// The player's oil lamp. Fuel drains over time while lit; picking up oil
    /// refills it. The spot light dims and flickers as the oil runs low.
    ///
    /// While <see cref="infiniteOil"/> is true (default for now, per request) the
    /// fuel never actually drops — you can explore without ever going dark. Flip
    /// it off later to enable real survival drain.
    /// </summary>
    public sealed class OilLamp : MonoBehaviour
    {
        [Header("Fuel")]
        [Range(0f, 1f)] public float oil = 1f;       // 0..1
        public float drainPerSecond = 1f / 300f;      // ~5 min per full tank
        public bool infiniteOil = false;              // real survival drain
        public bool isLit = true;

        [Header("Light response")]
        public float maxIntensity = 6f;
        public float flickerAmount = 0.35f;
        public float lowOilThreshold = 0.25f;

        Light _light;
        float _flickerSeed;

        public float Oil => oil;

        void Awake()
        {
            _light = GetComponent<Light>();
            _flickerSeed = Random.value * 100f;
        }

        void Update()
        {
            if (isLit && !infiniteOil && oil > 0f)
            {
                oil -= drainPerSecond * Time.deltaTime;
                if (oil <= 0f) { oil = 0f; isLit = false; }
            }

            if (_light == null) return;

            if (!isLit)
            {
                _light.intensity = 0f;
                return;
            }

            // Base intensity scales down smoothly across the WHOLE fuel range,
            // so the light fades gradually instead of collapsing in the last 25%.
            // At full oil -> 1.0, empty -> ~0.15. A gentle curve keeps it readable
            // for most of the tank and only gets dim near the end.
            float fuelFactor;
            if (infiniteOil)
            {
                fuelFactor = 1f;
            }
            else
            {
                // Smooth easing: brightness stays high early, tapers toward empty.
                float o = Mathf.Clamp01(oil);
                fuelFactor = Mathf.Lerp(0.15f, 1f, o * o * (3f - 2f * o)); // smoothstep
            }

            // Candle-like flicker, stronger when oil is low.
            float t = Time.time + _flickerSeed;
            float flick = 1f + (Mathf.PerlinNoise(t * 6f, 0f) - 0.5f) * flickerAmount
                            * (infiniteOil ? 0.5f : (2f - fuelFactor));

            _light.intensity = maxIntensity * fuelFactor * flick;
        }

        /// <summary>Add oil (from a pickup). Clamped to a full tank.</summary>
        public void AddOil(float amount)
        {
            oil = Mathf.Clamp01(oil + amount);
            if (oil > 0f) isLit = true;
        }

        public void ToggleLit()
        {
            if (!infiniteOil && oil <= 0f) return;
            isLit = !isLit;
        }

        float _snuffUntil = -1f;

        /// <summary>Force the flame out for <paramref name="seconds"/> (a boss attack); it relights by itself.</summary>
        public void Snuff(float seconds) => _snuffUntil = Mathf.Max(_snuffUntil, Time.time + seconds);

        /// <summary>True while a <see cref="Snuff"/> is in effect.</summary>
        public bool IsSnuffed => Time.time < _snuffUntil;

        void LateUpdate()
        {
            if (IsSnuffed && _light != null) _light.intensity = 0f;
        }
    }
}
