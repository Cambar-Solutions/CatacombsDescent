using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// The game's sound design (GDD §23). Recorded clips from <see cref="SoundBank"/>
    /// where available, synthesised ones as fallback:
    ///   - Footsteps on stone (softer when crouching or crawling), splashes in water.
    ///   - Frightened breathing that grows with exhaustion and low sanity.
    ///   - Drips around the player in 3D, a cave ambience per depth, and distant
    ///     lamentos: moans from somewhere in the labyrinth.
    ///   - Stingers and screams for terror peaks, a rumble for cave-ins.
    ///   - Music only where the GDD asks: a low drone on the menu and a
    ///     restrained choir on the ending. Gameplay itself stays near-silent.
    /// Others call the static <see cref="Sting"/>, <see cref="Rumble"/>.
    /// </summary>
    [DefaultExecutionOrder(1200)]
    public sealed class GameAudio : MonoBehaviour
    {
        static GameAudio _instance;
        const int Rate = 44100;

        [Range(0f, 1f)] public float stepVolume = 0.35f;
        [Range(0f, 1f)] public float breathVolume = 0.45f;
        [Range(0f, 1f)] public float dripVolume = 0.5f;
        [Range(0f, 1f)] public float stingVolume = 0.8f;
        [Range(0f, 1f)] public float musicVolume = 0.5f;

        AudioClip[] _stepStone, _stepWater, _drips;
        AudioClip _breath, _sting, _rumble, _menuDrone, _choir;
        AudioSource _steps, _breathSrc, _oneShot2D, _drip3D, _music;
        CreativePlayer _player;
        CrouchHide _crouch;
        Stamina _stamina;
        SanitySystem _sanity;
        CatacombsBuilder _builder;
        System.Random _rng;
        float _stepTimer, _nextDrip, _nextBreath, _nextLament = 20f;
        AudioSource _ambience;
        int _ambienceLevel = -1;
        GameState _lastState = (GameState)(-1);

        /// <summary>Looping zombie growl (shared by every corpse; each varies the pitch).</summary>
        public static AudioClip GrowlClip { get; private set; }
        /// <summary>Looping heartbeat (lub-dub), driven by TensionFx.</summary>
        public static AudioClip HeartbeatClip { get; private set; }

        /// <summary>A single footstep played in 3D at <paramref name="pos"/> (something walking behind you).</summary>
        public static void StepAt(Vector3 pos, float volume = 0.6f)
        {
            if (_instance == null) return;
            if (!SoundBank.PlayAt(SoundBank.StepsStone, pos, volume))
                AudioSource.PlayClipAtPoint(_instance._stepStone[_instance._rng.Next(_instance._stepStone.Length)], pos, volume);
        }

        /// <summary>A breathy whisper right next to <paramref name="pos"/>.</summary>
        public static void WhisperAt(Vector3 pos, float volume = 0.9f)
        {
            if (_instance == null) return;
            if (!SoundBank.PlayAt(SoundBank.Breath, pos, volume)) AudioSource.PlayClipAtPoint(_instance._breath, pos, volume);
        }

        /// <summary>A monstrous scream right in your face (jump scares, being caught).</summary>
        public static void Scream(float volume = 1f)
        {
            var clip = SoundBank.Pick(SoundBank.Monster);
            if (_instance != null && clip != null) _instance._oneShot2D.PlayOneShot(clip, volume);
            else Sting(volume);
        }

        /// <summary>A recorded one-shot of <paramref name="group"/> at a world point.</summary>
        public static void At(string group, Vector3 pos, float volume = 1f) => SoundBank.PlayAt(group, pos, volume);

        /// <summary>A terror stinger (scares, grabs, boss beats).</summary>
        public static void Sting(float volume = 1f)
        {
            if (_instance != null && _instance._sting != null)
                _instance._oneShot2D.PlayOneShot(_instance._sting, _instance.stingVolume * volume);
        }

        /// <summary>Rock collapsing somewhere close.</summary>
        public static void Rumble(float volume = 1f)
        {
            if (_instance != null && _instance._rumble != null)
                _instance._oneShot2D.PlayOneShot(_instance._rumble, 0.7f * volume);
        }

        void Awake()
        {
            _instance = this;
            _rng = new System.Random(unchecked(System.Environment.TickCount * 17));
            _player = GetComponent<CreativePlayer>();
            _crouch = GetComponent<CrouchHide>();
            _stamina = GetComponent<Stamina>();
            _sanity = GetComponent<SanitySystem>();

            _stepStone = new AudioClip[4];
            for (int i = 0; i < _stepStone.Length; i++) _stepStone[i] = StepStone(i);
            _stepWater = new AudioClip[3];
            for (int i = 0; i < _stepWater.Length; i++) _stepWater[i] = StepWater(i);
            _drips = new AudioClip[3];
            for (int i = 0; i < _drips.Length; i++) _drips[i] = Drip(i);
            _breath = Breath();
            _sting = StingClip();
            _rumble = RumbleClip();
            _menuDrone = MenuDrone();
            _choir = Choir();
            GrowlClip = Growl();
            HeartbeatClip = Heartbeat();

            _steps = Source2D("Steps");
            _breathSrc = Source2D("Breath");
            _breathSrc.clip = _breath;
            _breathSrc.loop = true;
            _breathSrc.volume = 0f;
            _oneShot2D = Source2D("Stingers");
            _music = Source2D("Music");
            _music.loop = true;
            _music.ignoreListenerPause = true;
            _ambience = Source2D("Ambience");
            _ambience.loop = true;

            var dripGo = new GameObject("Drip3D");
            dripGo.transform.SetParent(transform, false);
            _drip3D = dripGo.AddComponent<AudioSource>();
            _drip3D.spatialBlend = 1f;
            _drip3D.rolloffMode = AudioRolloffMode.Linear;
            _drip3D.minDistance = 1f;
            _drip3D.maxDistance = 18f;
            _drip3D.playOnAwake = false;
            _nextDrip = 3f;
        }

        void OnDestroy() { if (_instance == this) _instance = null; }

        AudioSource Source2D(string name)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            return src;
        }

        void Update()
        {
            var state = GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing;
            if (state != _lastState) OnState(state);
            _lastState = state;
            if (state != GameState.Playing)
            {
                _breathSrc.volume = Mathf.MoveTowards(_breathSrc.volume, 0f, Time.unscaledDeltaTime);
                return;
            }

            if (_builder == null) _builder = FindAnyObjectByType<CatacombsBuilder>();
            Footsteps();
            Breathing();
            Drips();
            Ambience();
            Laments();
        }

        void OnState(GameState s)
        {
            switch (s)
            {
                case GameState.MainMenu:
                    PlayMusic(_menuDrone, true);
                    break;
                case GameState.Victory:
                    _ambience.Stop();
                    PlayMusic(_choir, false);
                    break;
                case GameState.GameOver:
                    _music.Stop();
                    _ambience.Stop();
                    Sting(0.8f);
                    break;
                case GameState.Playing:
                    _music.Stop(); // gameplay is mostly silence (GDD §23)
                    break;
            }
        }

        void PlayMusic(AudioClip clip, bool loop)
        {
            _music.clip = clip;
            _music.loop = loop;
            _music.volume = musicVolume;
            _music.Play();
        }

        void Footsteps()
        {
            if (_player == null || !_player.IsWalking) { _stepTimer = 0.25f; return; }
            bool crawl = _crouch != null && _crouch.IsCrawling;
            bool crouch = _crouch != null && _crouch.IsCrouching;
            float interval = _player.IsSprinting ? 0.32f : crawl ? 0.85f : crouch ? 0.65f : 0.5f;
            float vol = stepVolume * (_player.IsSprinting ? 1.3f : crawl ? 0.35f : crouch ? 0.55f : 1f);

            _stepTimer -= Time.deltaTime;
            if (_stepTimer > 0f) return;
            _stepTimer = interval;

            bool water = InWater();
            var recorded = SoundBank.Pick(crawl || crouch ? SoundBank.StepsDust : SoundBank.StepsStone);
            AudioClip clip;
            float gain = 1f;
            if (water)
            {
                // Wading: a recorded step, and when running a heavier splash on top.
                var wade = SoundBank.Pick(SoundBank.StepsWater);
                clip = wade != null ? wade : _stepWater[_rng.Next(_stepWater.Length)];
                gain = wade != null ? 1.4f : 1f;
                if (_player.IsSprinting && _rng.NextDouble() < 0.5)
                {
                    var splash = SoundBank.Pick(SoundBank.Splash);
                    if (splash != null) _steps.PlayOneShot(splash, vol * 0.7f);
                }
            }
            else
            {
                clip = recorded != null ? recorded : _stepStone[_rng.Next(_stepStone.Length)];
                gain = recorded != null ? 1.6f : 1f;
            }
            _steps.pitch = 0.9f + (float)_rng.NextDouble() * 0.2f;
            _steps.PlayOneShot(clip, vol * gain);
            // What the dead hear: running and splashing carry far, crawling barely at all.
            float heard = _player.IsSprinting ? 11f : crawl ? 1f : crouch ? 2f : 5f;
            Noise.Emit(transform.position, water ? heard * 1.6f : heard);
        }

        bool InWater()
        {
            if (_builder == null || _builder.Levels.Count == 0) return false;
            float y = transform.position.y;
            int level = _builder.Levels.Count - 1;
            for (int i = 0; i < _builder.Levels.Count; i++)
                if (y >= _builder.Levels[i].TopY - 1.5f) { level = i; break; }
            var map = _builder.Levels[level].Result?.Map;
            if (map == null) return false;
            var c = _builder.WorldToCell(transform.position);
            return map.Get(c.x, c.y) == Cell.Water;
        }

        void Breathing()
        {
            float tired = _stamina != null ? 1f - _stamina.Value : 0f;
            float scared = _sanity != null ? Mathf.Clamp01(1f - _sanity.Sanity / 0.5f) : 0f;
            float k = Mathf.Max(tired, scared);
            // Recorded frightened breaths, closer together the worse it gets.
            if (SoundBank.Get(SoundBank.Breath).Length > 0)
            {
                if (k > 0.25f && (_nextBreath -= Time.deltaTime) <= 0f)
                {
                    _nextBreath = Mathf.Lerp(3.2f, 1.3f, k);
                    _oneShot2D.PlayOneShot(SoundBank.Pick(SoundBank.Breath), breathVolume * k * 1.4f);
                }
                return;
            }
            float target = k > 0.25f ? breathVolume * k : 0f;
            _breathSrc.volume = Mathf.MoveTowards(_breathSrc.volume, target, Time.deltaTime * 0.6f);
            _breathSrc.pitch = 1f + 0.35f * k;
            if (_breathSrc.volume > 0.01f && !_breathSrc.isPlaying) _breathSrc.Play();
            else if (_breathSrc.volume <= 0.01f && _breathSrc.isPlaying) _breathSrc.Stop();
        }

        void Drips()
        {
            _nextDrip -= Time.deltaTime;
            if (_nextDrip > 0f) return;
            _nextDrip = 3f + (float)_rng.NextDouble() * 7f;
            float a = (float)(_rng.NextDouble() * Mathf.PI * 2f);
            _drip3D.transform.position = transform.position + new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * (2f + (float)_rng.NextDouble() * 6f);
            _drip3D.pitch = 0.85f + (float)_rng.NextDouble() * 0.3f;
            var drip = SoundBank.Pick(SoundBank.Drip);
            _drip3D.PlayOneShot(drip != null ? drip : _drips[_rng.Next(_drips.Length)], dripVolume);
        }

        /// <summary>A bed of sound under the silence: dripping caves above, a breathing hell below.</summary>
        void Ambience()
        {
            int level = Missions.CurrentLevel;
            if (level == _ambienceLevel && _ambience.isPlaying) return;
            _ambienceLevel = level;
            bool flooded = _builder != null && level >= 0 && level < _builder.Levels.Count
                           && _builder.Levels[level].Zone == ZoneKind.FloodedGallery;
            var clip = flooded ? SoundBank.Pick(SoundBank.AmbienceWater) : null;
            if (clip == null) clip = SoundBank.Pick(level >= 4 ? SoundBank.AmbienceHell : SoundBank.AmbienceCave);
            if (clip == null) return;
            _ambience.clip = clip;
            _ambience.volume = level >= 4 ? 0.35f : 0.22f;
            _ambience.Play();
        }

        /// <summary>Lamentos: a moan from somewhere in the labyrinth, low and far, now and then.</summary>
        void Laments()
        {
            if ((_nextLament -= Time.deltaTime) > 0f) return;
            _nextLament = 14f + (float)_rng.NextDouble() * 18f;
            var clip = SoundBank.Pick(Missions.CurrentLevel >= 4 && _rng.NextDouble() < 0.3 ? SoundBank.Laugh : SoundBank.Zombie);
            if (clip == null) return;
            float a = (float)(_rng.NextDouble() * Mathf.PI * 2f);
            var go = new GameObject("Lament");
            go.transform.position = transform.position + new Vector3(Mathf.Cos(a), 0.5f, Mathf.Sin(a)) * (12f + (float)_rng.NextDouble() * 8f);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 30f;
            src.pitch = 0.6f + (float)_rng.NextDouble() * 0.2f; // slowed down: a voice that isn't quite human
            src.volume = 0.55f;
            src.Play();
            Destroy(go, clip.length / src.pitch + 0.2f);
        }

        // ------------------------------------------------------------- synthesis

        float Rnd() => (float)(_rng.NextDouble() * 2.0 - 1.0);

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Dry crunch: a low thump plus brittle, quickly decaying clicks (bone underfoot).
        AudioClip StepStone(int v)
        {
            int n = (int)(Rate * 0.18f);
            var d = new float[n];
            float lp = 0f, cut = 0.12f + v * 0.03f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                lp += (Rnd() - lp) * cut;
                float thump = Mathf.Sin(2f * Mathf.PI * (70f + v * 8f) * t) * Mathf.Exp(-t * 40f);
                float crunch = lp * Mathf.Exp(-t * 22f) * (_rng.NextDouble() < 0.02 ? 2.5f : 1f);
                d[i] = (thump * 0.6f + crunch * 0.9f) * 0.8f;
            }
            return Make("StepStone" + v, d);
        }

        // Splash: noise burst with a falling resonant tone and a short tail.
        AudioClip StepWater(int v)
        {
            int n = (int)(Rate * 0.35f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                lp += (Rnd() - lp) * 0.3f;
                float slosh = Mathf.Sin(2f * Mathf.PI * (380f - 600f * t + v * 40f) * t) * Mathf.Exp(-t * 14f);
                d[i] = (lp * Mathf.Exp(-t * 9f) * 0.8f + slosh * 0.25f) * 0.8f;
            }
            return Make("StepWater" + v, d);
        }

        // Drip: a short rising "plink" with a faint echo.
        AudioClip Drip(int v)
        {
            int n = (int)(Rate * 0.6f);
            var d = new float[n];
            float f0 = 900f + v * 260f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float s = Mathf.Sin(2f * Mathf.PI * (f0 + 1800f * t) * t) * Mathf.Exp(-t * 35f);
                float te = t - 0.18f;
                if (te > 0f) s += 0.3f * Mathf.Sin(2f * Mathf.PI * (f0 + 1800f * te) * te) * Mathf.Exp(-te * 30f);
                d[i] = s * 0.7f;
            }
            return Make("Drip" + v, d);
        }

        // One breathing cycle (in + out) of band-limited noise; loops.
        AudioClip Breath()
        {
            int n = (int)(Rate * 2.4f);
            var d = new float[n];
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float w = Rnd();
                lp1 += (w - lp1) * 0.18f;
                lp2 += (w - lp2) * 0.03f;
                float band = lp1 - lp2;
                float env = t < 0.9f ? Mathf.Sin(Mathf.PI * t / 0.9f)                    // inhale
                          : t < 1.1f ? 0f
                          : Mathf.Sin(Mathf.PI * (t - 1.1f) / 1.2f) * 0.8f;              // exhale
                d[i] = band * env * env * 2.2f;
            }
            return Make("Breath", d);
        }

        // Stinger: a dissonant cluster that swells, hits, and decays with noise.
        AudioClip StingClip()
        {
            int n = (int)(Rate * 2.6f);
            var d = new float[n];
            float[] f = { 220f, 233.1f, 246.9f, 329.6f, 349.2f };
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int k = 0; k < f.Length; k++)
                    s += Mathf.Sin(2f * Mathf.PI * f[k] * t * (1f + 0.002f * Mathf.Sin(t * 6f + k)));
                s /= f.Length;
                float env = t < 0.12f ? t / 0.12f : Mathf.Exp(-(t - 0.12f) * 1.6f);
                lp += (Rnd() - lp) * 0.2f;
                float hit = lp * Mathf.Exp(-t * 6f);
                d[i] = Mathf.Clamp(s * env * 0.9f + hit * 0.5f, -1f, 1f);
            }
            return Make("Sting", d);
        }

        // Cave-in: deep low-passed noise with a heavy decay and a few rock knocks.
        AudioClip RumbleClip()
        {
            int n = (int)(Rate * 2.5f);
            var d = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                lp += (Rnd() - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.05f;
                float knock = (i % (Rate / 7) < 300) ? Rnd() * Mathf.Exp(-t * 3f) * 0.4f : 0f;
                d[i] = Mathf.Clamp(lp2 * 9f * Mathf.Exp(-t * 1.3f) + knock, -1f, 1f);
            }
            return Make("Rumble", d);
        }

        // Menu: a tense low drone (detuned saws, slowly filtered), loopable.
        AudioClip MenuDrone()
        {
            int n = Rate * 8;
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float a = Saw(55f * t) + Saw(55.4f * t) + 0.5f * Saw(82.4f * t);
                float cut = 0.01f + 0.01f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t / 8f));
                lp += (a - lp) * cut;
                d[i] = lp * 0.35f;
            }
            return Make("MenuDrone", Crossfade(d, Rate));
        }

        // Ending: a restrained choir, "ah" chords (D - Bm - G - D) with slow swells.
        AudioClip Choir()
        {
            int n = Rate * 16;
            var d = new float[n];
            float[][] chords =
            {
                new[] { 146.8f, 220f, 293.7f, 370f },
                new[] { 123.5f, 246.9f, 293.7f, 370f },
                new[] { 98f, 196f, 246.9f, 293.7f },
                new[] { 146.8f, 220f, 293.7f, 370f },
            };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                int c = Mathf.Min(3, (int)(t / 4f));
                float lt = t - c * 4f;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(lt / 4f));
                float s = 0f;
                foreach (var f in chords[c])
                {
                    float vib = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 5f * t + f);
                    // Fundamental + a few weighted harmonics approximates a sung vowel.
                    s += Mathf.Sin(2f * Mathf.PI * f * vib * t)
                       + 0.5f * Mathf.Sin(4f * Mathf.PI * f * vib * t)
                       + 0.25f * Mathf.Sin(6f * Mathf.PI * f * vib * t);
                }
                float fadeOut = t > 14f ? 1f - (t - 14f) / 2f : 1f;
                d[i] = s / 7f * env * fadeOut * 0.6f;
            }
            return Make("Choir", d);
        }

        // Zombie: a wet, irregular groan (low formant noise with throat rattle), loopable.
        AudioClip Growl()
        {
            int n = Rate * 4;
            var d = new float[n];
            float lp = 0f, bp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float breath = Mathf.Abs(Mathf.Sin(Mathf.PI * t / 2f)); // two groans per loop
                float f0 = 70f + 25f * Mathf.Sin(t * 1.7f) + 10f * Mathf.Sin(t * 5.3f);
                float voice = Saw(f0 * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 9f * t)); // rattle
                lp += (Rnd() - lp) * 0.05f;
                bp += (voice + lp * 0.8f - bp) * 0.08f;
                d[i] = bp * breath * breath * 1.4f;
            }
            return Make("Growl", Crossfade(d, Rate / 4));
        }

        // Heartbeat: two low thumps (lub-dub) per second, loopable.
        AudioClip Heartbeat()
        {
            int n = Rate;
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float lub = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 28f);
                float t2 = t - 0.28f;
                float dub = t2 > 0f ? 0.7f * Mathf.Sin(2f * Mathf.PI * 46f * t2) * Mathf.Exp(-t2 * 30f) : 0f;
                d[i] = (lub + dub) * 0.9f;
            }
            return Make("Heartbeat", d);
        }

        static float Saw(float phase) => 2f * (phase - Mathf.Floor(phase + 0.5f));

        /// <summary>Blend the tail into the head and drop the tail: a click-free loop.</summary>
        static float[] Crossfade(float[] d, int fade)
        {
            var o = new float[d.Length - fade];
            System.Array.Copy(d, o, o.Length);
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                o[i] = d[i] * k + d[o.Length + i] * (1f - k);
            }
            return o;
        }
    }
}
