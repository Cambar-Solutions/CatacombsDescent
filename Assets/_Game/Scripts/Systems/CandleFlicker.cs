using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>A candle flame that breathes: light and flame mesh flicker together.</summary>
    public sealed class CandleFlicker : MonoBehaviour
    {
        public Light flameLight;
        public Transform flame;

        float _baseIntensity, _seed;
        Vector3 _baseScale;

        void Start()
        {
            _seed = Random.value * 100f;
            if (flameLight != null) _baseIntensity = flameLight.intensity;
            if (flame != null) _baseScale = flame.localScale;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(Time.time * 7f + _seed, _seed);
            float gust = Mathf.PerlinNoise(Time.time * 0.6f, _seed) < 0.15f ? 0.5f : 1f; // rare draught
            float k = Mathf.Lerp(0.7f, 1.15f, n) * gust;
            if (flameLight != null) flameLight.intensity = _baseIntensity * k;
            if (flame != null) flame.localScale = new Vector3(_baseScale.x, _baseScale.y * k, _baseScale.z);
        }
    }
}
