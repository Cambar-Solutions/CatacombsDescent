using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Keeps the black water alive: the scum layer drifts slowly one way and the
    /// ripple normals the other, so the lamp's reflection wobbles on it. Works on
    /// a material instance (never the shared asset). Added to each level's
    /// "Water" piece by <see cref="CatacombsBuilder"/>.
    /// </summary>
    public sealed class WaterSurface : MonoBehaviour
    {
        public Vector2 scumDrift = new Vector2(0.006f, 0.003f);   // UV per second
        public Vector2 rippleDrift = new Vector2(-0.025f, 0.018f);

        Material _mat;
        Vector2 _scum0, _ripple0;

        void Start()
        {
            var r = GetComponent<MeshRenderer>();
            if (r == null) { enabled = false; return; }
            _mat = r.material;
            _scum0 = _mat.HasProperty("_BaseMap") ? _mat.GetTextureOffset("_BaseMap") : Vector2.zero;
            _ripple0 = _mat.HasProperty("_DetailAlbedoMap") ? _mat.GetTextureOffset("_DetailAlbedoMap") : Vector2.zero;
        }

        void Update()
        {
            if (_mat == null) return;
            float t = Time.time;
            if (_mat.HasProperty("_BaseMap")) _mat.SetTextureOffset("_BaseMap", _scum0 + scumDrift * t);
            if (_mat.HasProperty("_DetailAlbedoMap")) _mat.SetTextureOffset("_DetailAlbedoMap", _ripple0 + rippleDrift * t);
        }

        void OnDestroy() { if (_mat != null) Destroy(_mat); }
    }
}
