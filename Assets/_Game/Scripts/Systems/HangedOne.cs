using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// "Los Colgados" (GDD §12): an elite, environmental, non-combat threat. A
    /// body hangs from the ceiling, still until the player comes near. Once
    /// aware it cycles between Dormant and Restless (swaying, a faint cold red
    /// glow). Passing within <see cref="grabRadius"/> while Restless means it
    /// grabs you: you are held in place, sanity drops and the camera shakes.
    /// Weakness: timing (cross while it is Dormant) and alternative routes.
    /// It has no collider, so it can never physically block the only way on.
    /// </summary>
    public sealed class HangedOne : MonoBehaviour
    {
        public enum Phase { Idle, Dormant, Restless, Holding, Spent }

        public float awareRadius = 6f;
        public float grabRadius = 1.4f;
        public float dormantSeconds = 3.5f;
        public float restlessSeconds = 2.2f;
        public float holdSeconds = 2.5f;
        public float spentSeconds = 6f;
        [Range(0f, 1f)] public float sanityLoss = 0.3f;

        public Phase State { get; private set; } = Phase.Idle;
        /// <summary>True once it has grabbed the player at least once.</summary>
        public bool HasGrabbed { get; private set; }

        Transform _player;
        CreativePlayer _mover;
        SanitySystem _sanity;
        Transform _body;
        HangedPose _corpse;
        Light _glow;
        float _timer;
        float _swayPhase;

        void Start()
        {
            var go = GameObject.FindWithTag("Player");
            if (go != null)
            {
                _player = go.transform;
                _mover = go.GetComponent<CreativePlayer>();
                _sanity = go.GetComponent<SanitySystem>();
            }
            _body = transform.Find("Body");
            _corpse = GetComponentInChildren<HangedPose>();
            _glow = GetComponentInChildren<Light>();
            if (_glow != null) _glow.intensity = 0f;
            _swayPhase = Random.value * 10f;
        }

        void Update()
        {
            if (_player == null) return;
            if (!GameManager.IsPlaying && GameManager.Instance != null) { Release(); return; }

            Vector3 d = _player.position - transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            bool sameLevel = Mathf.Abs(_player.position.y - transform.position.y) < 3f;
            _timer += Time.deltaTime;

            switch (State)
            {
                case Phase.Idle:
                    if (sameLevel && dist < awareRadius) Enter(Phase.Dormant);
                    break;

                case Phase.Dormant:
                    if (!sameLevel || dist > awareRadius * 1.5f) Enter(Phase.Idle);
                    else if (_timer >= dormantSeconds) Enter(Phase.Restless);
                    break;

                case Phase.Restless:
                    if (sameLevel && dist < grabRadius) Grab();
                    else if (_timer >= restlessSeconds) Enter(Phase.Dormant);
                    break;

                case Phase.Holding:
                    if (_timer >= holdSeconds) { Release(); Enter(Phase.Spent); }
                    break;

                case Phase.Spent:
                    if (_timer >= spentSeconds) Enter(Phase.Idle);
                    break;
            }

            Animate(d);
        }

        void Enter(Phase p)
        {
            State = p;
            _timer = 0f;
            if (_corpse == null) return;
            // Dead still while asleep; spasms when restless; arms up when it holds you.
            _corpse.agitation = p == Phase.Restless ? 1f : p == Phase.Holding ? 0.35f : 0f;
            _corpse.reach = p == Phase.Holding ? 1f : 0f;
        }

        void Grab()
        {
            Enter(Phase.Holding);
            HasGrabbed = true;
            if (_mover != null) _mover.frozen = true;
            if (_sanity != null) _sanity.sanity = Mathf.Max(0f, _sanity.sanity - sanityLoss);
            CameraFeel.Shake(0.8f);
            GameAudio.Sting(0.9f);
            HudMessage.Show("Unas manos frías te sujetan desde arriba...", 3f);
        }

        void Release()
        {
            if (State == Phase.Holding && _mover != null) _mover.frozen = false;
        }

        void OnDisable() => Release();

        void Animate(Vector3 toPlayer)
        {
            float sway, glow;
            switch (State)
            {
                case Phase.Restless: sway = 9f;  glow = 0.9f + 0.4f * Mathf.Sin(Time.time * 9f); break;
                case Phase.Holding:  sway = 2f;  glow = 1.6f; break;
                case Phase.Dormant:  sway = 2.5f; glow = 0f; break;
                default:             sway = 1f;  glow = 0f; break;
            }

            if (_glow != null) _glow.intensity = Mathf.MoveTowards(_glow.intensity, glow, Time.deltaTime * 4f);
            if (_body == null) return;

            // Aware bodies slowly turn to face the player; all of them sway on the rope.
            if (State != Phase.Idle && toPlayer.sqrMagnitude > 0.01f)
            {
                var face = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, face, 25f * Time.deltaTime);
            }
            float s = Mathf.Sin(Time.time * 1.7f + _swayPhase) * sway;
            float s2 = Mathf.Sin(Time.time * 1.1f + _swayPhase * 0.5f) * sway * 0.5f;
            _body.localRotation = Quaternion.Euler(s, 0f, s2);
        }

        /// <summary>Build a hanged body under the ceiling at <paramref name="localPos"/> (floor level).</summary>
        public static HangedOne Create(Transform parent, Vector3 localPos, float ceil, Material bodyMat, Material ropeMat)
        {
            var root = new GameObject("HangedOne");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            // Pivot at the ceiling so the body swings from the rope.
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, ceil, 0f);

            float ropeLen = Mathf.Max(0.2f, ceil - 1.95f);
            Prim(PrimitiveType.Cylinder, body.transform, new Vector3(0f, -ropeLen * 0.5f, 0f),
                 new Vector3(0.035f, ropeLen * 0.5f, 0.035f), ropeMat);
            float neck = -ropeLen - 0.12f;
            // Noose knot.
            Prim(PrimitiveType.Sphere, body.transform, new Vector3(-0.04f, neck + 0.13f, 0f), Vector3.one * 0.09f, ropeMat);

            // Realistic corpse from the Asset Store if imported: feet dangling
            // ~0.3 m off the floor, head lolling, barely moving until it wakes.
            var lib = CharacterLibrary.Get();
            var corpse = CharacterLibrary.Spawn(lib != null ? lib.maleZombie : null, body.transform, 1.8f);
            if (corpse != null)
            {
                corpse.transform.localPosition = new Vector3(0f, neck + 0.22f - 1.8f, 0f);
                corpse.autoLocomotion = false;
                corpse.enabled = false;
                corpse.gameObject.AddComponent<HangedPose>().neckAnchorLocal = new Vector3(0f, neck + 0.05f, 0f);
            }
            else BuildPrimitiveBody(body.transform, neck, bodyMat);

            var glowGo = new GameObject("ColdGlow");
            glowGo.transform.SetParent(body.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, -ropeLen - 0.15f, 0.3f);
            var l = glowGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 3.5f;
            l.color = new Color(0.8f, 0.12f, 0.1f);
            l.shadows = LightShadows.None;
            l.intensity = 0f;

            return root.AddComponent<HangedOne>();
        }

        /// <summary>Fallback figure (no Asset Store packages): hooded burlap body from primitives.</summary>
        static void BuildPrimitiveBody(Transform body, float neck, Material mat)
        {
            Prim(PrimitiveType.Sphere, body, new Vector3(0.06f, neck - 0.02f, 0.04f), new Vector3(0.27f, 0.32f, 0.27f), mat)
                .localRotation = Quaternion.Euler(0f, 0f, 28f);
            Prim(PrimitiveType.Capsule, body, new Vector3(0f, neck - 0.6f, 0f), new Vector3(0.36f, 0.48f, 0.24f), mat)
                .localRotation = Quaternion.Euler(4f, 0f, -3f);
            Limb(body, new Vector3(-0.24f, neck - 0.55f, 0.02f), 0.46f, 6f, mat);
            Limb(body, new Vector3(0.24f, neck - 0.6f, 0.02f), 0.46f, -4f, mat);
            Limb(body, new Vector3(-0.09f, neck - 1.25f, 0f), 0.42f, 2f, mat);
            Limb(body, new Vector3(0.1f, neck - 1.22f, 0.03f), 0.42f, -6f, mat);
        }

        static Transform Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Object.Destroy(go.GetComponent<Collider>()); // never blocks the tunnel
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        static void Limb(Transform parent, Vector3 pos, float length, float tilt, Material mat)
            => Prim(PrimitiveType.Capsule, parent, pos, new Vector3(0.09f, length * 0.5f, 0.09f), mat)
               .localRotation = Quaternion.Euler(0f, 0f, tilt);
    }
}
