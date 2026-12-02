using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Fear you can feel before you see it: the closer a hunting corpse is, the
    /// louder and faster the heartbeat and the more the view closes in. A zombie
    /// chasing you counts double. Feeds <see cref="SanityEffects.Tension"/>.
    /// </summary>
    public sealed class TensionFx : MonoBehaviour
    {
        public float range = 12f;
        public float Tension { get; private set; }

        AudioSource _heart;
        float _poll, _target;
        Zombie[] _zombies = new Zombie[0];
        float _refresh;

        void Start()
        {
            _heart = gameObject.AddComponent<AudioSource>();
            _heart.clip = GameAudio.HeartbeatClip;
            _heart.loop = true;
            _heart.spatialBlend = 0f;
            _heart.volume = 0f;
            _heart.playOnAwake = false;
        }

        void Update()
        {
            if (!GameManager.IsPlaying) { if (_heart.isPlaying) _heart.Pause(); return; }

            if ((_refresh -= Time.deltaTime) <= 0f) { _refresh = 2f; _zombies = FindObjectsByType<Zombie>(FindObjectsSortMode.None); }
            if ((_poll -= Time.deltaTime) <= 0f)
            {
                _poll = 0.2f;
                _target = 0f;
                int level = Missions.CurrentLevel;
                foreach (var z in _zombies)
                {
                    if (z == null || z.levelIndex != level || z.Current == Zombie.State.Dormant) continue;
                    float d = Vector3.Distance(z.transform.position, transform.position);
                    float k = Mathf.Clamp01(1f - d / range);
                    if (z.Current == Zombie.State.Chase) k = Mathf.Clamp01(k * 2f + 0.25f);
                    _target = Mathf.Max(_target, k);
                }
            }
            Tension = Mathf.MoveTowards(Tension, _target, Time.deltaTime * (_target > Tension ? 1.5f : 0.4f));
            SanityEffects.Tension = Tension;

            if (_heart.clip == null) _heart.clip = GameAudio.HeartbeatClip;
            _heart.volume = Tension * 0.9f;
            _heart.pitch = 0.85f + Tension * 0.75f; // 51 bpm calm -> 96 bpm panic
            if (Tension > 0.02f && !_heart.isPlaying) _heart.Play();
            else if (Tension <= 0.02f && _heart.isPlaying) _heart.Stop();
        }

        void OnDisable() => SanityEffects.Tension = 0f;
    }
}
