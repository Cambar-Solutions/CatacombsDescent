using UnityEngine;

namespace CatacombsDescent
{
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
}
