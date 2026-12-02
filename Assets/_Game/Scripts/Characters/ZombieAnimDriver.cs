using UnityEngine;

namespace CatacombsDescent
{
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
