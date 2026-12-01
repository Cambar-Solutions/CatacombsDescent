using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Links to the realistic characters imported from the Unity Asset Store
    /// (zombies + zombie animations). Built by Editor/CharacterLibraryBuilder
    /// into Resources/Store/CharacterLibrary.asset. Store assets are not in git
    /// (their licence forbids publishing them), so <see cref="Get"/> may return
    /// null and every caller keeps its primitive figure as a fallback.
    /// </summary>
    public sealed class CharacterLibrary : ScriptableObject
    {
        public GameObject maleZombie;
        public GameObject femaleZombie;
        public RuntimeAnimatorController zombieAnimator;

        static CharacterLibrary _cached;
        static bool _looked;

        public static CharacterLibrary Get()
        {
            if (!_looked) { _cached = Resources.Load<CharacterLibrary>("Store/CharacterLibrary"); _looked = true; }
            return _cached;
        }

        /// <summary>
        /// Instantiate <paramref name="prefab"/> under <paramref name="parent"/>,
        /// scaled to <paramref name="height"/> metres, with no colliders and the
        /// shared zombie animator. Returns null if there is nothing to spawn.
        /// </summary>
        public static ZombieAnimDriver Spawn(GameObject prefab, Transform parent, float height)
        {
            var lib = Get();
            if (prefab == null || lib == null) return null;

            var go = Instantiate(prefab, parent, false);
            go.name = prefab.name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = lib.zombieAnimator;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Normalise height from the bind-pose bounds.
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (any && b.size.y > 0.01f) go.transform.localScale *= height / b.size.y;

            return go.AddComponent<ZombieAnimDriver>();
        }

        /// <summary>Tint every renderer (e.g. El Reflejo: a wet black shadow of a person).</summary>
        public static void Tint(GameObject go, Color color, float smoothness)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", color);
                mpb.SetColor("_Color", color);
                mpb.SetFloat("_Smoothness", smoothness);
                r.SetPropertyBlock(mpb);
            }
        }
    }

    /// <summary>
    /// Hanged-body pose written straight into the humanoid muscles (no clip):
    /// limp arms, straight legs, toes pointing down, head dropped to one side.
    /// <see cref="agitation"/> adds jerky spasms (a corpse waking up),
    /// <see cref="reach"/> lifts the arms to grab whoever passes below.
    /// </summary>
    public sealed class HangedPose : MonoBehaviour
    {
        [Range(0f, 1f)] public float agitation;
        [Range(0f, 1f)] public float reach;

        HumanPoseHandler _handler;
        HumanPose _pose;
        Vector3 _bodyPos;
        Quaternion _bodyRot;
        float _seed;
        int[] _idx;

        // Muscle name -> resting value (-1..1).
        static readonly (string name, float rest)[] Rest =
        {
            ("Left Arm Down-Up", -0.85f), ("Right Arm Down-Up", -0.8f),
            ("Left Arm Front-Back", 0.1f), ("Right Arm Front-Back", 0.05f),
            ("Left Forearm Stretch", 0.85f), ("Right Forearm Stretch", 0.8f),
            ("Left Upper Leg Front-Back", 0.05f), ("Right Upper Leg Front-Back", -0.02f),
            ("Left Lower Leg Stretch", 0.95f), ("Right Lower Leg Stretch", 0.9f),
            ("Left Foot Up-Down", -0.9f), ("Right Foot Up-Down", -0.85f),
            ("Head Tilt Left-Right", 0.8f), ("Neck Tilt Left-Right", 0.6f),
            ("Head Nod Down-Up", -0.5f), ("Neck Nod Down-Up", -0.3f),
            ("Spine Front-Back", -0.1f),
        };

        void Start()
        {
            var anim = GetComponentInChildren<Animator>();
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) { enabled = false; return; }
            anim.enabled = false; // the pose is ours, not a clip's
            _neck = anim.GetBoneTransform(HumanBodyBones.Neck) ?? anim.GetBoneTransform(HumanBodyBones.Head);
            _handler = new HumanPoseHandler(anim.avatar, anim.transform);
            _handler.GetHumanPose(ref _pose);
            _bodyPos = _pose.bodyPosition;
            _bodyRot = _pose.bodyRotation;
            _seed = Random.value * 50f;
            var names = HumanTrait.MuscleName;
            _idx = new int[Rest.Length];
            for (int i = 0; i < Rest.Length; i++) _idx[i] = System.Array.IndexOf(names, Rest[i].name);
        }

        void LateUpdate()
        {
            if (_handler == null) return;
            float t = Time.time;
            for (int i = 0; i < Rest.Length; i++)
            {
                int m = _idx[i];
                if (m < 0) continue;
                float v = Rest[i].rest;
                bool arm = Rest[i].name.Contains("Arm");
                if (arm && Rest[i].name.EndsWith("Down-Up")) v = Mathf.Lerp(v, 0.55f, reach);
                if (arm && Rest[i].name.Contains("Front-Back")) v = Mathf.Lerp(v, 0.9f, reach);
                // Spasms: sharp, uneven twitches (stepped noise reads as jerky, not smooth).
                float step = Mathf.Floor(t * 9f) + i * 13.7f + _seed;
                float jerk = (Mathf.PerlinNoise(step, _seed) - 0.5f) * 2f;
                v += jerk * agitation * (arm ? 0.5f : 0.3f);
                v += Mathf.Sin(t * 0.7f + i) * 0.02f; // the faintest drift
                _pose.muscles[m] = Mathf.Clamp(v, -1f, 1f);
            }
            _pose.bodyPosition = _bodyPos;
            _pose.bodyRotation = _bodyRot;
            _handler.SetHumanPose(ref _pose);

            // Hang from the neck: move the whole body so the neck sits at the noose.
            if (_neck != null && transform.parent != null)
            {
                Vector3 anchor = transform.parent.TransformPoint(neckAnchorLocal);
                transform.position += anchor - _neck.position;
            }
        }

        /// <summary>Where the neck must be, in the parent's (rope pivot's) space.</summary>
        public Vector3 neckAnchorLocal;
        Transform _neck;

        void OnDestroy() => _handler?.Dispose();
    }

    /// <summary>
    /// Drives the zombie animator: walks when its transform moves, idles when
    /// still, and plays one-shots (twitch, attack) on request. Optional head roll
    /// is applied after animation for a broken-neck look.
    /// </summary>
    public sealed class ZombieAnimDriver : MonoBehaviour
    {
        public const string Idle = "Idle", Walk = "Walk", Twitch = "Twitch", Attack = "Attack";

        [Tooltip("Pick Walk/Idle from how fast the character moves.")]
        public bool autoLocomotion = true;
        [Tooltip("Ground speed (m/s) at which the walk clip plays at normal speed.")]
        public float walkReference = 1.2f;
        [Tooltip("Degrees to roll the head sideways after animation.")]
        public float headRoll;
        [Tooltip("Animator speed while idling (low = limp, barely breathing).")]
        public float idleSpeed = 1f;

        Animator _anim;
        Transform _head;
        Vector3 _lastPos;
        string _state;
        float _lockUntil;

        public Animator Animator => _anim;

        void Awake()
        {
            _anim = GetComponentInChildren<Animator>();
            if (_anim != null && _anim.isHuman) _head = _anim.GetBoneTransform(HumanBodyBones.Head);
            _lastPos = transform.position;
        }

        /// <summary>World position of the head bone (bind pose until animated).</summary>
        public Vector3 HeadPosition => _head != null ? _head.position : transform.position + Vector3.up * 1.6f;

        public void Play(string state, float seconds = 0f, float speed = 1f)
        {
            if (_anim == null || _anim.runtimeAnimatorController == null) return;
            if (_state != state) _anim.CrossFadeInFixedTime(state, 0.2f);
            _anim.speed = speed;
            _state = state;
            _lockUntil = seconds > 0f ? Time.time + seconds : 0f;
        }

        void Update()
        {
            Vector3 p = transform.position;
            Vector3 d = p - _lastPos; d.y = 0f;
            _lastPos = p;
            if (!autoLocomotion || Time.time < _lockUntil || Time.deltaTime <= 0f) return;

            float v = d.magnitude / Time.deltaTime;
            if (v > 0.2f) Play(Walk, 0f, Mathf.Clamp(v / walkReference, 0.6f, 2.2f));
            else Play(Idle, 0f, idleSpeed);
        }

        void LateUpdate()
        {
            if (_head != null && Mathf.Abs(headRoll) > 0.01f)
                _head.localRotation *= Quaternion.Euler(0f, 0f, headRoll);
        }
    }
}
