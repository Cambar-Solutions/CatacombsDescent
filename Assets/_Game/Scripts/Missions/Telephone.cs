using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// An old rotary phone that should not exist down here (Scarlett's guilt: the
    /// call she never answered). Only the active phone rings, in 3D, so the
    /// player follows the sound through the labyrinth. Answering (E) plays the
    /// memory and hands the ring over to the next phone.
    /// </summary>
    public sealed class Telephone : Interactable
    {
        [TextArea] public string memory;
        public LevelMissions missions;
        public Objective objective;
        public Telephone next;

        /// <summary>Raised when answered (the scare director plays a vision here).</summary>
        public static event System.Action<Telephone> Answered;

        AudioSource _ring;
        float _noise;
        bool _answered;
        static AudioClip _clip;

        public bool Ringing => _ring != null && _ring.isPlaying;
        public override string Prompt => "Contestar el teléfono";
        public override bool CanInteract => Ringing && !_answered;

        public void StartRinging() { if (!_answered && _ring != null) _ring.Play(); }

        public override void Interact(PlayerInteractor who)
        {
            _answered = true;
            _ring.Stop();
            HudMessage.Show(memory, 6f);
            Answered?.Invoke(this);
            missions?.Progress(objective);
            next?.StartRinging();
        }

        void Update()
        {
            // Rings only while the game runs (no ringing over the pause menu).
            if (_ring == null) return;
            _ring.mute = !GameManager.IsPlaying && GameManager.Instance != null;
            // The ringing draws the dead too: answer it before they get there.
            if (Ringing && !_ring.mute && (_noise -= Time.deltaTime) <= 0f) { _noise = 3f; Noise.Emit(transform.position, 12f); }
        }

        /// <summary>Old two-tone European ring: 0.4 s on, 0.2 s off, 0.4 s on, 2 s off.</summary>
        static AudioClip RingClip()
        {
            if (_clip != null) return _clip;
            const int rate = 44100;
            int n = (int)(rate * 3f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                bool on = t < 0.4f || (t > 0.6f && t < 1.0f);
                if (!on) continue;
                // A bell struck ~20 times a second, slightly detuned: an old mechanical ringer.
                float strike = Mathf.Repeat(t * 20f, 1f);
                float env = Mathf.Exp(-strike * 4f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 920f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1380f * t)) * env * 0.35f;
            }
            _clip = AudioClip.Create("PhoneRing", n, 1, rate, false);
            _clip.SetData(d, 0);
            return _clip;
        }

        public static Telephone Create(Transform parent, Vector3 localPos, string memory,
                                       LevelMissions missions, Objective objective, Material body)
        {
            var root = new GameObject("Telephone");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            // A small table with the phone on it.
            RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.4f, 0f), new Vector3(0.5f, 0.8f, 0.4f), body, keepCollider: true);
            RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.86f, 0f), new Vector3(0.22f, 0.1f, 0.18f), body);
            RenderUtil.Part(PrimitiveType.Capsule, root.transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.06f, 0.12f, 0.06f), body)
                .localRotation = Quaternion.Euler(0f, 0f, 90f);
            RenderUtil.Glow(root.transform, new Vector3(0f, 1.3f, 0f), new Color(0.6f, 0.7f, 1f), 2.5f, 0.6f);

            var phone = root.AddComponent<Telephone>();
            phone.memory = memory; phone.missions = missions; phone.objective = objective;
            phone._ring = root.AddComponent<AudioSource>();
            phone._ring.clip = RingClip();
            phone._ring.loop = true;
            phone._ring.spatialBlend = 1f;
            phone._ring.rolloffMode = AudioRolloffMode.Linear;
            phone._ring.minDistance = 2f;
            phone._ring.maxDistance = 45f; // heard through the walls, from far away
            phone._ring.volume = 0.8f;
            phone._ring.playOnAwake = false;
            return phone;
        }
    }
}
