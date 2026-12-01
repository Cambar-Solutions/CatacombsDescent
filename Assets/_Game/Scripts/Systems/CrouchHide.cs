using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Adds crouch and crawl to the first-person player without touching
    /// <see cref="CreativePlayer"/>. It shrinks the <see cref="CharacterController"/>
    /// and lowers the camera, and throttles movement by writing the player's
    /// public speed fields (restoring them when standing). While crawling it also
    /// pins jump height to zero so the player cannot jump from the floor.
    ///
    /// The enemy reads <see cref="IsHiding"/> to break pursuit: the player counts
    /// as hiding whenever they are crouched or crawling. <see cref="IsCrouching"/>
    /// and <see cref="IsCrawling"/> expose the posture for anything else.
    ///
    /// Controls:
    ///   C      hold to crouch   (lower profile, slower)
    ///   Ctrl   hold to crawl    (lowest profile, slowest, no jump)
    ///
    /// Only active in walk mode — ignored while the creative player is flying, so
    /// it never fights the fly controls that also use Ctrl.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class CrouchHide : MonoBehaviour
    {
        [Header("Posture heights")]
        [Tooltip("Fraction of the standing controller height while crouched.")]
        [Range(0.2f, 0.95f)] public float crouchHeightFactor = 0.55f;
        [Tooltip("Fraction of the standing controller height while crawling.")]
        [Range(0.1f, 0.9f)] public float crawlHeightFactor = 0.32f;
        [Tooltip("How fast the controller/camera ease between postures.")]
        public float transitionSpeed = 10f;

        [Header("Speed multipliers")]
        [Range(0.1f, 1f)] public float crouchSpeedFactor = 0.5f;
        [Range(0.1f, 1f)] public float crawlSpeedFactor = 0.28f;

        [Tooltip("Max look up/down (degrees) while crawling: a cramped passage.")]
        [Range(10f, 89f)] public float crawlPitchLimit = 35f;

        [Header("Input")]
        public KeyCode crouchKey = KeyCode.C;
        public KeyCode crawlKey = KeyCode.LeftControl;

        /// <summary>True while crouched OR crawling. The enemy uses this to break chase.</summary>
        public bool IsHiding => _posture != Posture.Standing;
        /// <summary>True while in the crouch posture.</summary>
        public bool IsCrouching => _posture == Posture.Crouching;
        /// <summary>True while in the crawl posture.</summary>
        public bool IsCrawling => _posture == Posture.Crawling;

        enum Posture { Standing, Crouching, Crawling }
        Posture _posture = Posture.Standing;

        CharacterController _cc;
        CreativePlayer _player;
        Transform _cam;

        // Captured standing baselines so we always restore the real values.
        float _standHeight;
        Vector3 _standCenter;
        float _standCamY;
        float _baseWalk;
        float _baseSprint;
        float _baseJump;
        bool _captured;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _player = GetComponent<CreativePlayer>();

            var cam = GetComponentInChildren<Camera>();
            if (cam != null) _cam = cam.transform;
        }

        void Start()
        {
            CaptureBaseline();
        }

        void CaptureBaseline()
        {
            _standHeight = _cc.height;
            _standCenter = _cc.center;
            if (_cam != null) _standCamY = _cam.localPosition.y;
            if (_player != null)
            {
                _baseWalk = _player.walkSpeed;
                _baseSprint = _player.sprintSpeed;
                _baseJump = _player.jumpHeight;
            }
            _captured = true;
        }

        void Update()
        {
            if (!_captured) return;

            // Don't read posture input outside active play.
            if (!GameManager.IsPlaying && GameManager.Instance != null) return;

            // Never interfere while flying (Ctrl is also "descend" in fly mode).
            bool flying = _player != null && _player.flying;

            if (flying)
            {
                _posture = Posture.Standing;
            }
            else if (Input.GetKey(crawlKey) || LowCeiling())
            {
                // GDD §5: crawling is automatic under a low roof, or on Ctrl.
                _posture = Posture.Crawling;
            }
            else if (Input.GetKey(crouchKey))
            {
                _posture = Posture.Crouching;
            }
            else
            {
                _posture = Posture.Standing;
            }

            ApplyPosture();
            ApplyMovementLimits();
        }

        /// <summary>Stone overhead (or just ahead) lower than a standing player.</summary>
        bool LowCeiling()
        {
            float reach = _standHeight - 0.25f;
            Vector3 feet = transform.position + Vector3.up * 0.25f;
            if (Physics.Raycast(feet, Vector3.up, reach, ~0, QueryTriggerInteraction.Ignore)) return true;
            // Look half a metre ahead so the player drops before hitting the lip.
            Vector3 ahead = feet + transform.forward * (_cc.radius + 0.3f);
            return Physics.Raycast(ahead, Vector3.up, reach, ~0, QueryTriggerInteraction.Ignore);
        }

        void ApplyPosture()
        {
            float factor = _posture switch
            {
                Posture.Crawling => crawlHeightFactor,
                Posture.Crouching => crouchHeightFactor,
                _ => 1f,
            };

            float targetHeight = _standHeight * factor;
            float t = Time.deltaTime * transitionSpeed;

            float newHeight = Mathf.Lerp(_cc.height, targetHeight, t);
            _cc.height = newHeight;

            // Keep the capsule's feet planted: center tracks half the height.
            Vector3 center = _standCenter;
            center.y = _standCenter.y - (_standHeight - newHeight) * 0.5f;
            _cc.center = center;

            if (_cam != null)
            {
                // Camera drops proportionally with the controller height loss.
                float targetCamY = _standCamY - (_standHeight - targetHeight);
                Vector3 lp = _cam.localPosition;
                lp.y = Mathf.Lerp(lp.y, targetCamY, t);
                _cam.localPosition = lp;
            }
        }

        void ApplyMovementLimits()
        {
            if (_player == null) return;
            _player.pitchLimit = _posture == Posture.Crawling ? crawlPitchLimit : 89f;

            switch (_posture)
            {
                case Posture.Crawling:
                    _player.walkSpeed = _baseWalk * crawlSpeedFactor;
                    _player.sprintSpeed = _baseSprint * crawlSpeedFactor;
                    _player.jumpHeight = 0f;   // cannot jump while crawling
                    break;

                case Posture.Crouching:
                    _player.walkSpeed = _baseWalk * crouchSpeedFactor;
                    _player.sprintSpeed = _baseSprint * crouchSpeedFactor;
                    _player.jumpHeight = _baseJump;
                    break;

                default: // Standing — restore the real baselines.
                    _player.walkSpeed = _baseWalk;
                    _player.sprintSpeed = _baseSprint;
                    _player.jumpHeight = _baseJump;
                    break;
            }
        }

        void OnDisable()
        {
            // Leave the player in a clean standing state if this gets disabled.
            if (!_captured || _player == null) return;
            _player.walkSpeed = _baseWalk;
            _player.sprintSpeed = _baseSprint;
            _player.jumpHeight = _baseJump;
        }
    }
}
