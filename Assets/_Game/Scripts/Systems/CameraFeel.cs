using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// First-person camera feel from the GDD §15: head-bob while walking and
    /// running, and shake on scares and cave-ins (<see cref="Shake"/>). Both are
    /// applied as an offset on top of whatever CrouchHide and CreativePlayer set:
    /// the previous frame's offset is removed early in Update and the new one is
    /// added in LateUpdate, so the posture easing never accumulates drift.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class CameraFeel : MonoBehaviour
    {
        static CameraFeel _instance;

        [Header("Head-bob")]
        public float walkBobAmount = 0.035f;
        public float runBobAmount = 0.07f;
        public float walkBobFrequency = 1.8f; // steps per second
        public float runBobFrequency = 2.8f;

        [Header("Shake")]
        public float maxShake = 0.25f;

        CreativePlayer _player;
        CrouchHide _crouch;
        Transform _cam;
        Camera _camera;
        float _baseFov, _punch;
        Vector3 _applied;
        Quaternion _appliedRot = Quaternion.identity;
        float _phase, _bobWeight;
        float _trauma;

        /// <summary>Snap the view narrower (a jolt of focus on a scare); springs back in ~0.6 s.</summary>
        public static void Punch(float degrees)
        {
            if (_instance != null) _instance._punch = Mathf.Max(_instance._punch, degrees);
        }

        /// <summary>Add camera shake (0..1 trauma, decays over time). Safe without an instance.</summary>
        public static void Shake(float amount)
        {
            if (_instance != null) _instance._trauma = Mathf.Clamp01(_instance._trauma + amount);
        }

        void Awake()
        {
            _instance = this;
            _player = GetComponent<CreativePlayer>();
            _crouch = GetComponent<CrouchHide>();
            var cam = GetComponentInChildren<Camera>();
            if (cam != null) { _cam = cam.transform; _camera = cam; _baseFov = cam.fieldOfView; }
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Update()
        {
            // Undo last frame's offset before anyone else touches the camera.
            if (_cam != null)
            {
                _cam.localPosition -= _applied;
                _cam.localRotation *= Quaternion.Inverse(_appliedRot);
            }
            _applied = Vector3.zero;
            _appliedRot = Quaternion.identity;
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            if (_camera != null && !DeathSequence.Playing)
            {
                _punch = Mathf.MoveTowards(_punch, 0f, Time.unscaledDeltaTime * 30f);
                _camera.fieldOfView = _baseFov - _punch;
            }
            bool playing = GameManager.IsPlaying || GameManager.Instance == null;

            bool walking = playing && _player != null && _player.IsWalking;
            bool running = walking && _player.IsSprinting;
            bool low = _crouch != null && (_crouch.IsCrawling || _crouch.IsCrouching);

            float amount = running ? runBobAmount : walkBobAmount;
            if (low) amount *= 0.5f;
            float freq = running ? runBobFrequency : walkBobFrequency;

            _bobWeight = Mathf.MoveTowards(_bobWeight, walking ? 1f : 0f, Time.deltaTime * 4f);
            if (walking) _phase += Time.deltaTime * freq * Mathf.PI;

            // Figure-eight: vertical at step rate, lateral sway at half rate.
            var bob = new Vector3(Mathf.Cos(_phase) * amount * 0.5f,
                                  -Mathf.Abs(Mathf.Sin(_phase)) * amount, 0f) * _bobWeight;

            Vector3 shake = Vector3.zero;
            if (_trauma > 0f && playing)
            {
                float s = _trauma * _trauma * maxShake;
                float t = Time.time * 25f;
                shake = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * 2f * s;
                _appliedRot = Quaternion.Euler(shake.y * 12f, shake.x * 12f, (Mathf.PerlinNoise(t, t) - 0.5f) * s * 20f);
                _cam.localRotation *= _appliedRot;
                _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 1.2f);
            }

            _applied = bob + shake;
            _cam.localPosition += _applied;
        }
    }
}
