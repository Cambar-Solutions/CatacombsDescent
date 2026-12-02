using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>Blinks a light on and off (a camcorder's REC lamp).</summary>
    public sealed class BlinkLight : MonoBehaviour
    {
        public float period = 1f;
        Light _l;
        void Awake() => _l = GetComponent<Light>();
        void Update() { if (_l != null) _l.enabled = Mathf.Repeat(Time.time, period) < period * 0.5f; }
    }
}
