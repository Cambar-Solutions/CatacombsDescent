using UnityEngine;
using UnityEngine.AI;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    public enum ZombieKind
    {
        Errante,  // wanders the corridors; drawn to light and noise
        Ahogado,  // lies under the black water; rises when you splash nearby
        Ardiente  // El Ardiente (GDD §12): cold fire, sees in the dark, eats your light
    }

    /// <summary>
    /// A hunting corpse on the level NavMesh. State machine from GDD §21:
    /// Patrol → Investigate (noise) → Chase (sight) → Search (lost you) → Patrol.
    /// Sight is a cone with line of sight; its range depends on the player's
    /// lamp (light gives you away) and posture. Players hiding in a niche
    /// (low ceiling, where corpses cannot follow) are invisible. Contact kills.
    /// Only the zombies of the player's current level think.
    /// </summary>
    public sealed class Zombie : MonoBehaviour
    {
        public enum State { Dormant, Patrol, Investigate, Chase, Search, Stunned }

        public ZombieKind kind;
        public int levelIndex;
        public CatacombsBuilder builder;

        [Header("Speeds (m/s)")]
        public float patrolSpeed = 0.8f, investigateSpeed = 1.4f, chaseSpeed = 2.7f;
        [Header("Senses")]
        public float sightLit = 14f, sightDark = 5f, sightHidden = 1.5f;
        [Range(10f, 180f)] public float halfFov = 70f;
        public float catchDistance = 1.25f;
        public float loseSightSeconds = 2.5f, searchSeconds = 7f;

        public State Current { get; private set; } = State.Patrol;

        NavMeshAgent _agent;
        ZombieAnimDriver _anim;
        Transform _model, _player;
        OilLamp _lamp;
        CrouchHide _crouch;
        Camera _cam;
        AudioSource _voice;
        AudioLowPassFilter _muffle;
        float _baseVolume = 0.5f;
        Vector3 _lastSeen;
        float _think, _stateTime, _lastSeenTime, _litTime, _rise;

        Vector3 Head => transform.position + Vector3.up * 1.55f;

        void Start()
        {
            _agent = GetComponent<NavMeshAgent>();
            _anim = GetComponentInChildren<ZombieAnimDriver>();
            _model = transform.childCount > 0 ? transform.GetChild(0) : null;
            var p = GameObject.FindWithTag("Player");
            if (p != null) { _player = p.transform; _crouch = p.GetComponent<CrouchHide>(); _cam = p.GetComponentInChildren<Camera>(); }
            _lamp = FindAnyObjectByType<OilLamp>();
            Noise.Emitted += OnNoise;

            _voice = gameObject.AddComponent<AudioSource>();
            _voice.spatialBlend = 1f;
            _voice.rolloffMode = AudioRolloffMode.Linear;
            _voice.minDistance = 1.5f;
            _voice.maxDistance = 20f;
            _voice.pitch = Random.Range(0.8f, 1.05f);
            _voice.volume = 0.5f;
            _muffle = gameObject.AddComponent<AudioLowPassFilter>();
            // Recorded groans come in bursts; without them, the synthesised growl loops.
            _recorded = SoundBank.Get(SoundBank.Zombie).Length > 0;
            if (!_recorded) { _voice.clip = GameAudio.GrowlClip; _voice.loop = true; }

            if (kind == ZombieKind.Ahogado) Enter(State.Dormant);
            else Enter(State.Patrol);
        }

        void OnDestroy() => Noise.Emitted -= OnNoise;

        bool _recorded;
        float _nextGroan;

        /// <summary>Groans now and then; more often, and louder, while hunting you.</summary>
        void Voice(bool on)
        {
            if (!_recorded)
            {
                if (on && _voice.clip != null && !_voice.isPlaying) _voice.Play();
                else if (!on && _voice.isPlaying) _voice.Stop();
                return;
            }
            if (!on || _voice.isPlaying || (_nextGroan -= Time.deltaTime) > 0f) return;
            bool hunting = Current == State.Chase;
            _nextGroan = hunting ? Random.Range(1.2f, 2.5f) : Random.Range(4f, 9f);
            var clip = SoundBank.Pick(hunting && Random.value < 0.4f ? SoundBank.Monster : SoundBank.Zombie);
            if (clip != null) _voice.PlayOneShot(clip, hunting ? 1f : 0.6f);
        }

        bool Active => GameManager.IsPlaying && !DeathSequence.Playing && Missions.CurrentLevel == levelIndex;

        void Update()
        {
            bool active = Active;
            if (_agent.isOnNavMesh) _agent.isStopped = !active || Current == State.Dormant || Current == State.Stunned;
            Voice(active && Current != State.Dormant);
            if (!active || _player == null) return;

            _stateTime += Time.deltaTime;
            if (_rise > 0f) Rise();
            if (kind == ZombieKind.Ardiente) TickLight();

            _think -= Time.deltaTime;
            if (_think > 0f) return;
            _think = 0.15f;

            bool sees = CanSeePlayer();
            Occlude();
            if (sees) { _lastSeen = _player.position; _lastSeenTime = Time.time; }

            switch (Current)
            {
                case State.Dormant:
                    if (sees && Vector3.Distance(transform.position, _player.position) < 3.5f) WakeUp();
                    break;
                case State.Patrol:
                    if (sees) { Enter(State.Chase); break; }
                    if (!_agent.pathPending && _agent.remainingDistance < 0.8f) Wander();
                    break;
                case State.Investigate:
                    if (sees) { Enter(State.Chase); break; }
                    if (!_agent.pathPending && _agent.remainingDistance < 0.8f) Enter(State.Search);
                    break;
                case State.Chase:
                    _agent.SetDestination(sees ? _player.position : _lastSeen);
                    if (sees && Vector3.Distance(transform.position, _player.position) <= catchDistance) Kill();
                    else if (!sees && Time.time - _lastSeenTime > loseSightSeconds) Enter(State.Search);
                    break;
                case State.Search:
                    if (sees) { Enter(State.Chase); break; }
                    // Linger where it lost you, turning its head: the worst seconds in a niche.
                    if (!_agent.pathPending && _agent.remainingDistance < 0.8f) transform.Rotate(0f, 70f * 0.15f, 0f);
                    if (_stateTime > searchSeconds) Enter(State.Patrol);
                    break;
                case State.Stunned:
                    if (_stateTime > 1.2f) Enter(State.Chase);
                    break;
            }
        }

        void Enter(State s)
        {
            if (Current == s && s != State.Patrol) return;
            var prev = Current;
            Current = s;
            _stateTime = 0f;
            if (!_agent.isOnNavMesh) return;
            switch (s)
            {
                case State.Patrol: _agent.speed = patrolSpeed; Wander(); break;
                case State.Investigate: _agent.speed = investigateSpeed; break;
                case State.Search: _agent.speed = investigateSpeed; _agent.SetDestination(_lastSeen); break;
                case State.Chase:
                    _agent.speed = chaseSpeed;
                    _baseVolume = 0.9f;
                    if (prev != State.Chase && prev != State.Stunned)
                    {
                        // Spotted: a stinger and a flinch of the camera, so you know it's coming.
                        GameAudio.Sting(0.6f);
                        CameraFeel.Shake(0.35f);
                    }
                    break;
            }
            if (s != State.Chase) _baseVolume = 0.5f;
        }

        void OnNoise(Vector3 pos, float radius)
        {
            if (!Active || Current == State.Chase || Current == State.Stunned) return;
            if ((pos - transform.position).sqrMagnitude > radius * radius) return;
            if (Current == State.Dormant) { WakeUp(); return; }
            _lastSeen = pos;
            Enter(State.Investigate);
            if (_agent.isOnNavMesh) _agent.SetDestination(pos);
        }

        /// <summary>
        /// Stone between you and it muffles the groan (low-pass, quieter), so a
        /// zombie behind a wall sounds behind a wall instead of beside you.
        /// </summary>
        void Occlude()
        {
            if (_cam == null) return;
            bool blocked = Physics.Linecast(Head, _cam.transform.position, out var hit, ~0, QueryTriggerInteraction.Ignore)
                           && !hit.transform.IsChildOf(_player);
            _muffle.cutoffFrequency = Mathf.Lerp(_muffle.cutoffFrequency, blocked ? 900f : 22000f, 0.5f);
            _voice.volume = Mathf.Lerp(_voice.volume, _baseVolume * (blocked ? 0.45f : 1f), 0.5f);
        }

        bool CanSeePlayer()
        {
            if (DeathSequence.Playing) return false;
            Vector3 to = _player.position + Vector3.up * 1f - Head;
            float dist = to.magnitude;

            bool lit = _lamp != null && _lamp.isLit && !_lamp.IsSnuffed && _lamp.Oil > 0f;
            float range = lit ? sightLit : sightDark;
            bool hiding = _crouch != null && _crouch.IsHiding;
            if (hiding) range = Mathf.Min(range, sightHidden);
            if (InNiche()) return false; // where the dead cannot reach, they cannot see you either
            if (dist > range) return false;
            if (dist > 2f && Vector3.Angle(transform.forward, to) > halfFov) return false;
            return !Physics.Linecast(Head, Head + to * 0.97f, out var hit, ~0, QueryTriggerInteraction.Ignore)
                   || hit.transform == _player || hit.transform.IsChildOf(_player);
        }

        bool InNiche()
        {
            if (builder == null || _crouch == null || !_crouch.IsHiding) return false;
            var res = builder.Levels[levelIndex].Result;
            var c = builder.WorldToCell(_player.position);
            return res.Map.InBounds(c.x, c.y) && res.Map[c.x, c.y] == Cell.Crawl;
        }

        void Wander()
        {
            var res = builder.Levels[levelIndex].Result;
            var lv = builder.Levels[levelIndex];
            for (int i = 0; i < 10; i++)
            {
                var c = new Vector2Int(Random.Range(0, res.Map.Width), Random.Range(0, res.Map.Height));
                var cell = res.Map.Get(c.x, c.y);
                if (cell == Cell.Rock || cell == Cell.Crawl) continue;
                var p = new Vector3((c.x + 0.5f) * builder.cellSize, lv.TopY, (c.y + 0.5f) * builder.cellSize);
                if (!NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) continue;
                var path = new NavMeshPath();
                if (_agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    _agent.SetPath(path);
                    return;
                }
            }
        }

        void Kill()
        {
            _anim?.Play(ZombieAnimDriver.Attack, 1.5f);
            string reason = kind switch
            {
                ZombieKind.Ardiente => "El Ardiente te abrazó con su fuego frío.",
                ZombieKind.Ahogado => "Unas manos empapadas te hundieron en el agua negra.",
                _ => "Los muertos de las catacumbas te alcanzaron.",
            };
            DeathSequence.Play(Head, reason);
        }

        // --------------------------------------------------------- Ahogado

        void WakeUp()
        {
            if (Current != State.Dormant) return;
            _rise = 1f;
            GameAudio.At(SoundBank.Splash, transform.position, 1f); // it bursts out of the black water
            GameAudio.Sting(0.8f);
            Noise.Emit(transform.position, 6f);
        }

        void Rise()
        {
            _rise -= Time.deltaTime / 1.3f;
            if (_model != null) _model.localPosition = Vector3.up * (-1.7f * Mathf.Max(0f, _rise));
            if (_rise <= 0f) { _rise = 0f; Enter(State.Chase); _lastSeen = _player.position; _lastSeenTime = Time.time; }
        }

        // --------------------------------------------------------- El Ardiente

        /// <summary>Lit in the face it flinches; held in the beam it devours the flame.</summary>
        void TickLight()
        {
            if (_lamp == null || _cam == null || !_lamp.isLit || _lamp.IsSnuffed || _lamp.Oil <= 0f) { _litTime = 0f; return; }
            Vector3 to = Head - _cam.transform.position;
            if (to.magnitude > 9f || Vector3.Angle(_cam.transform.forward, to) > 18f) { _litTime = Mathf.Max(0f, _litTime - Time.deltaTime); return; }
            if (Physics.Linecast(_cam.transform.position, Head - to.normalized * 0.4f, ~0, QueryTriggerInteraction.Ignore)) return;

            if (Current == State.Chase) { Enter(State.Stunned); _anim?.Play(ZombieAnimDriver.Twitch, 1.2f); }
            _litTime += Time.deltaTime;
            if (_litTime > 1.5f)
            {
                _litTime = 0f;
                _lamp.Snuff(5f);
                GameAudio.Sting(0.9f);
                CameraFeel.Shake(0.5f);
                HudMessage.Show("El fuego frío se traga tu llama.", 3f);
                Enter(State.Chase);
            }
        }

        // --------------------------------------------------------- spawning

        public static Zombie Create(CatacombsBuilder builder, CatacombsBuilder.LevelRef level, int levelIndex,
                                    Vector2Int cell, ZombieKind kind)
        {
            float cs = builder.cellSize;
            float floor = level.Result.Map[cell.x, cell.y] == Cell.Water ? -builder.floodDepth : 0f;
            var pos = new Vector3((cell.x + 0.5f) * cs, level.TopY + floor, (cell.y + 0.5f) * cs);
            if (!NavMesh.SamplePosition(pos, out var hit, 2f, NavMesh.AllAreas)) return null;

            var root = new GameObject($"Zombie_{kind}");
            root.transform.SetParent(level.Go.transform, true);
            root.transform.position = hit.position;
            root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            var lib = CharacterLibrary.Get();
            var prefab = lib == null ? null : kind == ZombieKind.Errante && Random.value < 0.4f ? lib.femaleZombie : lib.maleZombie;
            var holder = new GameObject("Model").transform;
            holder.SetParent(root.transform, false);
            var model = CharacterLibrary.Spawn(prefab, holder, kind == ZombieKind.Ardiente ? 1.9f : Random.Range(1.65f, 1.82f));
            if (model != null)
            {
                model.walkReference = 1.1f;
                if (kind == ZombieKind.Ardiente)
                {
                    CharacterLibrary.Tint(model.gameObject, new Color(0.22f, 0.24f, 0.3f), 0.55f);
                    ColdFire.Attach(model.gameObject);
                }
                else if (kind == ZombieKind.Ahogado)
                    CharacterLibrary.Tint(model.gameObject, new Color(0.45f, 0.5f, 0.48f), 0.85f); // pale, wet skin
            }
            else
            {
                // Fallback without the Asset Store packages: a dark hunched figure.
                RenderUtil.Part(PrimitiveType.Capsule, holder, new Vector3(0f, 0.85f, 0f), new Vector3(0.5f, 0.85f, 0.4f), builder.rockMaterial);
            }

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = NavMeshBaker.AgentRadius;
            agent.height = NavMeshBaker.AgentHeight;
            agent.angularSpeed = 220f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.5f;
            agent.autoBraking = true;

            var z = root.AddComponent<Zombie>();
            z.kind = kind;
            z.builder = builder;
            z.levelIndex = levelIndex;
            GameSettings.Multipliers(GameSettings.Current, out _, out _, out float speed, out _);
            z.patrolSpeed *= speed; z.investigateSpeed *= speed; z.chaseSpeed *= speed;
            if (kind == ZombieKind.Ardiente) { z.chaseSpeed = 3.1f * speed; z.sightDark = 9f; }
            if (kind == ZombieKind.Ahogado && holder != null) holder.localPosition = Vector3.down * 1.7f;
            return z;
        }
    }
}
