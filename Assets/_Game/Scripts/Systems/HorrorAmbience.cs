using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Faint, occasional horror sounds — no audio assets, everything is generated
    /// procedurally into AudioClips at startup: a low sub drone, breathy whispers,
    /// and dry stone creaks. They fire at random intervals, quietly, and are often
    /// placed just BEHIND the player through a 3D AudioSource — so it feels like
    /// something is following down the tunnel.
    ///
    /// Attach to the player. A steady, near-inaudible sub drone loops the whole
    /// time; whispers/creaks are one-shots on a random timer.
    /// </summary>
    public sealed class HorrorAmbience : MonoBehaviour
    {
        [Header("Timing (seconds between scares)")]
        public float minGap = 5f;
        public float maxGap = 13f;

        [Header("Volume (kept low — it's a suggestion, not a jumpscare)")]
        [Range(0f, 1f)] public float whisperVolume = 0.7f;
        [Range(0f, 1f)] public float creakVolume = 0.75f;
        [Range(0f, 1f)] public float droneVolume = 0.2f;

        [Header("Spatial")]
        [Tooltip("How far behind/around the player one-shots are placed.")]
        public float sourceDistance = 4.5f;
        [Tooltip("Chance a one-shot is placed behind the player (vs. a random direction).")]
        [Range(0f, 1f)] public float behindChance = 0.6f;

        [Header("Sample rate")]
        public int sampleRate = 44100;

        AudioSource _drone;    // looping sub-bass bed
        AudioSource _oneShot;  // repositioned 3D source for whispers/creaks
        AudioClip _droneClip;
        AudioClip[] _whispers;
        AudioClip[] _creaks;
        float _nextAt;
        System.Random _rng;

        void Start()
        {
            _rng = new System.Random(unchecked(System.Environment.TickCount * 31));

            // Looping low drone, 2D-ish (spatialBlend 0.2 so it sits under everything).
            _droneClip = BuildDrone(6f);
            _drone = gameObject.AddComponent<AudioSource>();
            _drone.clip = _droneClip;
            _drone.loop = true;
            _drone.volume = droneVolume;
            _drone.spatialBlend = 0.2f;
            _drone.priority = 200;
            _drone.Play();

            // 3D one-shot source, moved around the player before each scare.
            var go = new GameObject("HorrorOneShot");
            go.transform.SetParent(transform, false);
            _oneShot = go.AddComponent<AudioSource>();
            _oneShot.spatialBlend = 1f;      // fully 3D → directional (you hear where)
            _oneShot.rolloffMode = AudioRolloffMode.Linear;
            _oneShot.minDistance = 1f;
            _oneShot.maxDistance = 18f;
            _oneShot.playOnAwake = false;

            // Pre-bake a few variations so repeats don't sound identical.
            _whispers = new[] { BuildWhisper(1.6f), BuildWhisper(2.1f), BuildWhisper(1.3f) };
            _creaks = new[] { BuildCreak(0.9f), BuildCreak(1.3f), BuildCreak(0.7f) };

            ScheduleNext();
        }

        void Update()
        {
            if (Time.time < _nextAt) return;
            PlayScare();
            ScheduleNext();
        }

        void ScheduleNext() => _nextAt = Time.time + Mathf.Lerp(minGap, maxGap, (float)_rng.NextDouble());

        void PlayScare()
        {
            // Position the source behind the player (following feeling) or in a
            // random horizontal direction for variety.
            Vector3 dir;
            if (_rng.NextDouble() < behindChance)
                dir = -transform.forward;
            else
            {
                float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            }
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = -transform.forward;
            dir.Normalize();

            _oneShot.transform.position = transform.position + dir * sourceDistance + Vector3.up * 1.4f;

            // Mostly whispers (the "being followed" voice), sometimes a creak.
            bool whisper = _rng.NextDouble() < 0.65;
            var clip = whisper
                ? _whispers[_rng.Next(_whispers.Length)]
                : _creaks[_rng.Next(_creaks.Length)];
            float vol = whisper ? whisperVolume : creakVolume;
            // Slight random pitch so it never sounds canned.
            _oneShot.pitch = 0.9f + (float)_rng.NextDouble() * 0.2f;
            _oneShot.PlayOneShot(clip, vol);
        }

        // -------------------------------------------------------------------
        // Procedural clip synthesis
        // -------------------------------------------------------------------

        // Deep, slow-beating sub drone (two detuned low sines + slow tremolo).
        AudioClip BuildDrone(float seconds)
        {
            int n = Mathf.CeilToInt(sampleRate * seconds);
            var data = new float[n];
            double f1 = 42.0, f2 = 42.6; // slight detune → slow beating
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / sampleRate;
                double s = System.Math.Sin(2 * System.Math.PI * f1 * t)
                         + System.Math.Sin(2 * System.Math.PI * f2 * t);
                double trem = 0.75 + 0.25 * System.Math.Sin(2 * System.Math.PI * 0.1 * t);
                data[i] = (float)(s * 0.5 * trem);
            }
            LoopFade(data, sampleRate / 4);
            var clip = AudioClip.Create("Drone", n, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Breathy whisper: filtered noise shaped by a soft attack/decay envelope,
        // with a faint wavering formant so it reads as a voice, not static.
        AudioClip BuildWhisper(float seconds)
        {
            int n = Mathf.CeilToInt(sampleRate * seconds);
            var data = new float[n];
            float last = 0f;
            double formant = 3.0 + _rng.NextDouble() * 2.0; // slow syllable-like wobble
            double growl = 55.0 + _rng.NextDouble() * 25.0;  // low guttural undertone
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / sampleRate;
                float white = (float)(_rng.NextDouble() * 2.0 - 1.0);
                // Low-pass to turn hiss into breath.
                last = Mathf.Lerp(last, white, 0.08f);
                double env = System.Math.Sin(System.Math.PI * (t / seconds)); // 0→1→0
                double syllable = 0.6 + 0.4 * System.Math.Sin(2 * System.Math.PI * formant * t);
                // A low guttural voice hiding under the breath — the unsettling bit.
                double undertone = System.Math.Sin(2 * System.Math.PI * growl * t)
                                 * (0.5 + 0.5 * System.Math.Sin(2 * System.Math.PI * (formant * 0.5) * t));
                double breath = last * syllable;
                data[i] = (float)((breath * 0.7 + undertone * 0.3) * env * env);
            }
            var clip = AudioClip.Create("Whisper", n, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Dry stone creak: a low, pitch-sliding tone with grit, sharp-ish attack.
        AudioClip BuildCreak(float seconds)
        {
            int n = Mathf.CeilToInt(sampleRate * seconds);
            var data = new float[n];
            double f0 = 70 + _rng.NextDouble() * 40;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / sampleRate;
                double f = f0 * (1.0 - 0.3 * (t / seconds));           // slow downward slide
                double tone = System.Math.Sin(2 * System.Math.PI * f * t);
                double grit = (_rng.NextDouble() * 2.0 - 1.0) * 0.3;   // creak roughness
                double env = System.Math.Exp(-3.0 * t / seconds);      // quick decay
                data[i] = (float)((tone + grit) * env * 0.6);
            }
            var clip = AudioClip.Create("Creak", n, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Crossfade the clip ends so a looped drone has no click at the seam.
        static void LoopFade(float[] data, int fade)
        {
            fade = Mathf.Min(fade, data.Length / 2);
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                data[i] *= k;
                data[data.Length - 1 - i] *= k;
            }
        }
    }
}
