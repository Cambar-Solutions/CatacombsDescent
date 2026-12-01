using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// "El Reflejo" (GDD §13): the final confrontation in the ritual chamber.
    /// It is never killed; it is resolved by completing the acceptance sequence.
    ///
    ///   Phase 1 Memories  - three fragments of the night the father died must be
    ///                       recalled in chronological order (memory puzzle). A
    ///                       wrong one distorts the room, snuffs the lamp and
    ///                       resets. Meanwhile the Reflection appears in visions
    ///                       and drains sanity on contact.
    ///   Phase 2 Chase     - the room turns infernal (cold blue fire). The
    ///                       Reflection hunts; contact is lethal. It snuffs the
    ///                       lamp periodically. Confessing at three mirrors (E)
    ///                       banishes it for a moment each time.
    ///   Phase 3 Acceptance- it stops. At the Philosopher's Stone altar the player
    ///                       accepts the guilt; the run ends in victory.
    /// </summary>
    public sealed class ReflectionBoss : MonoBehaviour
    {
        public enum Phase { Waiting, Memories, Chase, Acceptance, Resolved }

        /// <summary>True while a boss exists in the scene; VictoryTrigger defers to it.</summary>
        public static bool Exists => _instance != null;
        static ReflectionBoss _instance;

        [Header("Phase 1")]
        public float visionSpeed = 1.4f;
        public float visionInterval = 7f;
        [Range(0f, 1f)] public float visionSanityLoss = 0.12f;
        [Range(0f, 1f)] public float wrongMemorySanityLoss = 0.15f;

        [Header("Phase 2")]
        public float chaseSpeed = 3.3f;
        public float catchDistance = 1.1f;
        public float snuffInterval = 11f;
        public float snuffSeconds = 2.5f;
        public float banishStun = 3.5f;

        public Phase CurrentPhase { get; private set; } = Phase.Waiting;
        public readonly List<MemoryShard> Shards = new List<MemoryShard>();
        public readonly List<ConfessionMirror> Mirrors = new List<ConfessionMirror>();
        public StoneAltar Altar { get; private set; }

        CatacombsBuilder.LevelRef _level;
        float _cellSize;
        Transform _player;
        Transform _figure;
        readonly List<Light> _fires = new List<Light>();
        int _nextMemory;
        int _mirrorsDone;
        float _timer, _snuffTimer, _stunUntil;
        bool _figureVisible;

        void Awake() => _instance = this;
        void OnDestroy() { if (_instance == this) _instance = null; }

        void Update()
        {
            if (!GameManager.IsPlaying && GameManager.Instance != null) return;
            if (_player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p == null) return;
                _player = p.transform;
            }

            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    // Begin once the player stands in the ritual chamber.
                    if (Mathf.Abs(_player.position.y - _level.TopY) < 3f) BeginMemories();
                    break;
                case Phase.Memories:   TickVisions(); break;
                case Phase.Chase:      TickChase(); break;
                case Phase.Acceptance: FacePlayer(); break;
            }
            FlickerFires();
        }

        // ------------------------------------------------------------- phase 1

        void BeginMemories()
        {
            CurrentPhase = Phase.Memories;
            // The regular threats step aside: this confrontation is personal.
            var pursuer = FindAnyObjectByType<Pursuer>();
            if (pursuer != null) pursuer.gameObject.SetActive(false);
            var stalker = FindAnyObjectByType<StalkerShadow>();
            if (stalker != null) stalker.gameObject.SetActive(false);

            foreach (var s in Shards) s.gameObject.SetActive(true);
            GameAudio.Sting(0.7f);
            HudMessage.Show("En el centro de la cámara hay alguien. Tiene tu cara.\nTres recuerdos flotan en la oscuridad: ordénalos.", 6f);
            _timer = visionInterval * 0.5f;
        }

        void TickVisions()
        {
            _timer += Time.deltaTime;
            if (!_figureVisible && _timer >= visionInterval)
            {
                // A vision: it appears a few metres away and walks at you.
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                PlaceFigure(_player.position + dir * 7f);
                _timer = 0f;
            }
            if (!_figureVisible) return;

            MoveFigureToward(_player.position, visionSpeed);
            if (FlatDistance(_figure.position, _player.position) < 1.3f)
            {
                LoseSanity(visionSanityLoss);
                CameraFeel.Shake(0.5f);
                ShowFigure(false);
                _timer = 0f;
            }
            else if (_timer > 9f) { ShowFigure(false); _timer = 0f; }
        }

        /// <summary>A shard was recalled. Correct order advances; a wrong one resets.</summary>
        public void Recall(MemoryShard shard)
        {
            if (CurrentPhase != Phase.Memories || shard.Recalled) return;

            if (shard.order == _nextMemory)
            {
                shard.SetRecalled(true);
                _nextMemory++;
                HudMessage.Show(shard.memory, 5f);
                if (_nextMemory >= Shards.Count) StartCoroutine(BeginChase());
                return;
            }

            // Wrong order: the memory twists, the light dies, start over.
            HudMessage.Show(shard.memory + "\n<size=16>...no. No fue así. El recuerdo se deforma.</size>", 5f);
            foreach (var s in Shards) s.SetRecalled(false);
            _nextMemory = 0;
            LoseSanity(wrongMemorySanityLoss);
            SnuffLamp(snuffSeconds);
            CameraFeel.Shake(0.6f);
            GameAudio.Sting(0.6f);
            PlaceFigure(_player.position + _player.forward * 4f);
        }

        // ------------------------------------------------------------- phase 2

        IEnumerator BeginChase()
        {
            CurrentPhase = Phase.Chase;
            // Clear any lingering vision so the hunt can't start on top of the player.
            ShowFigure(false);
            _stunUntil = float.MaxValue;
            foreach (var s in Shards) s.gameObject.SetActive(false);
            yield return new WaitForSeconds(1.5f);

            // The chamber turns infernal: cold blue fire along the walls.
            foreach (var f in _fires) f.enabled = true;
            foreach (var m in Mirrors) m.gameObject.SetActive(true);
            CameraFeel.Shake(0.9f);
            GameAudio.Sting();
            HudMessage.Show("Lo recuerdas todo. Y él también.\nCorre. Confiésate ante los espejos.", 5f);
            PlaceFigure(Center() + Vector3.forward * 4f);
            _snuffTimer = 0f;
            _stunUntil = Time.time + 2f;
        }

        void TickChase()
        {
            if (!_figureVisible) return;
            _snuffTimer += Time.deltaTime;
            if (_snuffTimer >= snuffInterval)
            {
                _snuffTimer = 0f;
                SnuffLamp(snuffSeconds);
                HudMessage.Show("Tu luz se apaga.", 2f);
            }

            if (Time.time < _stunUntil) return;
            MoveFigureToward(_player.position, chaseSpeed);
            if (FlatDistance(_figure.position, _player.position) < catchDistance
                && GameManager.Instance != null)
                GameManager.Instance.TriggerGameOver("Tu reflejo te alcanzó. No pudiste mirarte.");
        }

        /// <summary>A confession at a mirror: banishes the Reflection briefly; three end the chase.</summary>
        public void Confess(ConfessionMirror mirror)
        {
            if (CurrentPhase != Phase.Chase || mirror.Used) return;
            mirror.MarkUsed();
            _mirrorsDone++;
            HudMessage.Show(mirror.confession, 5f);
            CameraFeel.Shake(0.4f);

            // Send it to the far side of the room and stun it.
            Vector3 away = Center() + (Center() - _player.position).normalized * 12f;
            PlaceFigure(away);
            _stunUntil = Time.time + banishStun;

            if (_mirrorsDone >= Mirrors.Count) BeginAcceptance();
        }

        // ------------------------------------------------------------- phase 3

        void BeginAcceptance()
        {
            CurrentPhase = Phase.Acceptance;
            foreach (var f in _fires) { f.color = new Color(1f, 0.75f, 0.45f); f.intensity = 0.8f; }
            PlaceFigure(Altar.transform.position + Vector3.back * 2.2f);
            Altar.gameObject.SetActive(true);
            HudMessage.Show("Deja de perseguirte. Te espera junto a la Piedra.", 5f);
        }

        /// <summary>Accept the guilt at the altar: the narrative resolution, then victory.</summary>
        public void Accept()
        {
            if (CurrentPhase != Phase.Acceptance) return;
            CurrentPhase = Phase.Resolved;
            StartCoroutine(Resolution());
        }

        IEnumerator Resolution()
        {
            string[] lines =
            {
                "\"Me llamaste y no contesté.\"",
                "\"Pensé que habría otra llamada. Siempre la hay.\"",
                "\"No fue mi culpa que murieras. Pero sí fue mía no estar.\"",
                "\"Lo acepto.\"\n<size=16>El reflejo baja la mirada... y desaparece en ti.</size>",
            };
            foreach (var l in lines)
            {
                HudMessage.Show(l, 3.2f);
                yield return new WaitForSeconds(3f);
            }
            ShowFigure(false);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.5f) { HudMessage.Fade = t; yield return null; }
            if (GameManager.Instance != null) GameManager.Instance.TriggerVictory();
            HudMessage.Fade = 0f;
        }

        // ------------------------------------------------------------- figure

        void PlaceFigure(Vector3 world)
        {
            var c = Center();
            // Keep it inside the chamber.
            var half = (_level.Result.Rooms.Count > 0 ? _level.Result.Rooms[0].W : 20) * _cellSize * 0.5f - 2f;
            world.x = Mathf.Clamp(world.x, c.x - half, c.x + half);
            world.z = Mathf.Clamp(world.z, c.z - half, c.z + half);
            world.y = _level.TopY;
            _figure.position = world;
            ShowFigure(true);
        }

        void ShowFigure(bool on)
        {
            _figureVisible = on;
            _figure.gameObject.SetActive(on);
        }

        void MoveFigureToward(Vector3 target, float speed)
        {
            target.y = _figure.position.y;
            _figure.position = Vector3.MoveTowards(_figure.position, target, speed * Time.deltaTime);
            FacePlayer();
        }

        void FacePlayer()
        {
            if (!_figureVisible || _player == null) return;
            var d = _player.position - _figure.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) _figure.rotation = Quaternion.LookRotation(d);
        }

        void FlickerFires()
        {
            if (CurrentPhase != Phase.Chase) return;
            for (int i = 0; i < _fires.Count; i++)
                _fires[i].intensity = 1.2f + 0.6f * Mathf.PerlinNoise(Time.time * 3f, i * 1.7f);
        }

        Vector3 Center()
        {
            var r = _level.Result.Rooms.Count > 0 ? _level.Result.Rooms[0] : new RectInt2(0, 0, 1, 1);
            return new Vector3((r.X + r.W * 0.5f) * _cellSize, _level.TopY, (r.Y + r.H * 0.5f) * _cellSize);
        }

        static float FlatDistance(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        void LoseSanity(float amount)
        {
            var s = _player != null ? _player.GetComponent<SanitySystem>() : null;
            if (s != null) s.sanity = Mathf.Max(0f, s.sanity - amount);
        }

        static void SnuffLamp(float seconds)
        {
            var lamp = FindAnyObjectByType<OilLamp>();
            if (lamp != null) lamp.Snuff(seconds);
        }

        // ------------------------------------------------------------- build

        /// <summary>Set up the confrontation inside the ritual chamber level.</summary>
        public static ReflectionBoss Create(CatacombsBuilder builder, CatacombsBuilder.LevelRef level)
        {
            var root = new GameObject("ReflectionBoss");
            root.transform.SetParent(level.Go.transform, false);
            var boss = root.AddComponent<ReflectionBoss>();
            boss._level = level;
            boss._cellSize = builder.cellSize;

            var room = level.Result.Rooms.Count > 0 ? level.Result.Rooms[0]
                : new RectInt2(level.Result.Entrance.x - 8, level.Result.Entrance.y, 16, 16);
            float cs = builder.cellSize;
            Vector3 Local(float cx, float cy) => new Vector3((cx + 0.5f) * cs, 0f, (cy + 0.5f) * cs);

            boss._figure = BuildFigure(root.transform).transform;
            boss.ShowFigure(false);

            // Memory fragments (chronological order 0..2), shuffled around the room.
            string[] memories =
            {
                "21:40 — Su nombre en la pantalla. \"Papá\". Lo dejo sonar.",
                "23:05 — Un mensaje de voz. No lo escucho. Mañana, pienso.",
                "03:12 — Su reloj se detiene. El hospital llama. Esta vez sí contesto.",
            };
            var spots = new List<Vector3>
            {
                Local(room.X + 3, room.CenterY), Local(room.X + room.W - 4, room.CenterY), Local(room.CenterX, room.Y + room.H - 7)
            };
            var rng = new System.Random(builder.seed * 7 + level.Index);
            for (int i = 0; i < spots.Count; i++)
            {
                int j = rng.Next(i, spots.Count);
                (spots[i], spots[j]) = (spots[j], spots[i]);
            }
            for (int i = 0; i < memories.Length; i++)
            {
                var shard = MemoryShard.Create(root.transform, spots[i], boss, i, memories[i], builder.candleMaterial);
                shard.gameObject.SetActive(false);
                boss.Shards.Add(shard);
            }

            // Confession mirrors in three corners.
            string[] confessions =
            {
                "\"Estaba cansada de sus teorías. De él.\"",
                "\"Vine a terminar su obra para no tener que pedirle perdón.\"",
                "\"La Piedra era una excusa. Quería que alguien me dijera que no fue mi culpa.\"",
            };
            Vector3[] mirrorSpots =
            {
                Local(room.X + 2, room.Y + room.H - 3), Local(room.X + room.W - 3, room.Y + room.H - 3), Local(room.X + 2, room.Y + 4)
            };
            for (int i = 0; i < confessions.Length; i++)
            {
                var m = ConfessionMirror.Create(root.transform, mirrorSpots[i], boss, confessions[i], builder.rockMaterial);
                m.gameObject.SetActive(false);
                boss.Mirrors.Add(m);
            }

            // Cold fire around the walls (off until phase 2).
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var pos = Local(room.CenterX + Mathf.Cos(a) * (room.W * 0.5f - 1.5f), room.CenterY + Mathf.Sin(a) * (room.H * 0.5f - 1.5f));
                var l = new GameObject("ColdFire").AddComponent<Light>();
                l.transform.SetParent(root.transform, false);
                l.transform.localPosition = pos + Vector3.up * 0.6f;
                l.type = LightType.Point;
                l.range = 7f;
                l.color = new Color(0.35f, 0.55f, 1f);
                l.shadows = LightShadows.None;
                l.enabled = false;
                boss._fires.Add(l);
            }

            // The Philosopher's Stone altar on the level's exit cell.
            var exit = level.Result.Exit;
            boss.Altar = StoneAltar.Create(root.transform, Local(exit.x, exit.y), boss, builder.rockMaterial, builder.candleMaterial);
            boss.Altar.gameObject.SetActive(false);
            return boss;
        }

        static GameObject BuildFigure(Transform parent)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var fig = new GameObject("ElReflejo");
            fig.transform.SetParent(parent, false);

            // Realistic woman (Asset Store) dyed a wet, glossy black: Scarlett's
            // silhouette made of shadow, with only her pale eyes catching the lamp.
            var lib = CharacterLibrary.Get();
            var woman = CharacterLibrary.Spawn(lib != null ? lib.femaleZombie : null, fig.transform, 1.72f);
            if (woman != null)
            {
                woman.walkReference = 1.3f;
                CharacterLibrary.Tint(woman.gameObject, new Color(0.02f, 0.02f, 0.03f), 0.9f);
                var head = woman.Animator != null && woman.Animator.isHuman ? woman.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                if (head != null)
                {
                    var eyeMat = shader != null ? new Material(shader) : null;
                    if (eyeMat != null) { eyeMat.color = new Color(0.85f, 0.9f, 1f); if (eyeMat.HasProperty("_BaseColor")) eyeMat.SetColor("_BaseColor", eyeMat.color); }
                    // Eye offsets in the figure's space, converted into the head bone's.
                    foreach (float side in new[] { -0.032f, 0.032f })
                    {
                        Vector3 world = head.position + fig.transform.TransformVector(new Vector3(side, 0.04f, 0.09f));
                        var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.Destroy(eye.GetComponent<Collider>());
                        eye.transform.SetParent(head, true);
                        eye.transform.position = world;
                        eye.transform.localScale = Vector3.one * (0.022f / Mathf.Max(0.0001f, head.lossyScale.x));
                        if (eyeMat != null) eye.GetComponent<MeshRenderer>().sharedMaterial = eyeMat;
                    }
                }
                return fig;
            }

            var mat = shader != null ? new Material(shader) : null;
            var black = new Color(0.015f, 0.015f, 0.025f);
            if (mat != null) { mat.color = black; if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", black); }
            Part(PrimitiveType.Capsule, fig.transform, new Vector3(0f, 1.0f, 0f), new Vector3(0.45f, 0.6f, 0.3f), mat);
            Part(PrimitiveType.Sphere, fig.transform, new Vector3(0f, 1.72f, 0f), new Vector3(0.26f, 0.3f, 0.26f), mat);
            Part(PrimitiveType.Capsule, fig.transform, new Vector3(-0.3f, 1.0f, 0f), new Vector3(0.1f, 0.42f, 0.1f), mat);
            Part(PrimitiveType.Capsule, fig.transform, new Vector3(0.3f, 1.0f, 0f), new Vector3(0.1f, 0.42f, 0.1f), mat);
            // Faint pale eyes: the only thing that catches your lamp.
            var eyeShader = shader != null ? new Material(shader) : null;
            if (eyeShader != null) { eyeShader.color = new Color(0.8f, 0.85f, 0.95f); if (eyeShader.HasProperty("_BaseColor")) eyeShader.SetColor("_BaseColor", eyeShader.color); }
            Part(PrimitiveType.Sphere, fig.transform, new Vector3(-0.07f, 1.75f, 0.12f), Vector3.one * 0.035f, eyeShader);
            Part(PrimitiveType.Sphere, fig.transform, new Vector3(0.07f, 1.75f, 0.12f), Vector3.one * 0.035f, eyeShader);
            return fig;
        }

        internal static void Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(t);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mat != null) mr.sharedMaterial = mat;
        }
    }

    /// <summary>A floating fragment of the past (phase 1). E recalls it.</summary>
    public sealed class MemoryShard : Interactable
    {
        public ReflectionBoss boss;
        public int order;
        [TextArea] public string memory;
        public bool Recalled { get; private set; }
        Light _light;

        public override string Prompt => "Recordar";
        public override bool CanInteract => !Recalled;
        public override void Interact(PlayerInteractor who) => boss.Recall(this);

        public void SetRecalled(bool on)
        {
            Recalled = on;
            if (_light != null) _light.color = on ? new Color(1f, 0.8f, 0.4f) : new Color(0.6f, 0.7f, 1f);
        }

        void Update() => transform.Rotate(15f * Time.deltaTime, 35f * Time.deltaTime, 0f, Space.Self);

        public static MemoryShard Create(Transform parent, Vector3 localPos, ReflectionBoss boss, int order, string memory, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "MemoryShard_" + order;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos + Vector3.up * 1.3f;
            go.transform.localScale = new Vector3(0.25f, 0.45f, 0.05f);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.type = LightType.Point; l.range = 3f; l.intensity = 1.2f; l.shadows = LightShadows.None;

            var s = go.AddComponent<MemoryShard>();
            s.boss = boss; s.order = order; s.memory = memory; s._light = l;
            s.SetRecalled(false);
            return s;
        }
    }

    /// <summary>A mirror of black water standing upright (phase 2). E confesses.</summary>
    public sealed class ConfessionMirror : Interactable
    {
        public ReflectionBoss boss;
        [TextArea] public string confession;
        public bool Used { get; private set; }
        Light _light;

        public override string Prompt => "Mirarte en el espejo y confesar";
        public override bool CanInteract => !Used;
        public override void Interact(PlayerInteractor who) => boss.Confess(this);

        public void MarkUsed()
        {
            Used = true;
            if (_light != null) _light.enabled = false;
        }

        public static ConfessionMirror Create(Transform parent, Vector3 localPos, ReflectionBoss boss, string confession, Material frameMat)
        {
            var root = new GameObject("ConfessionMirror");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            ReflectionBoss.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(1.1f, 2.0f, 0.12f), frameMat, keepCollider: true);
            var l = new GameObject("Shimmer").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0f, 1.3f, 0.6f);
            l.type = LightType.Point; l.range = 3.5f; l.intensity = 1.4f; l.color = new Color(0.5f, 0.7f, 1f); l.shadows = LightShadows.None;

            var m = root.AddComponent<ConfessionMirror>();
            m.boss = boss; m.confession = confession; m._light = l;
            return m;
        }
    }

    /// <summary>The Philosopher's Stone on its altar (phase 3). E accepts the guilt.</summary>
    public sealed class StoneAltar : Interactable
    {
        public ReflectionBoss boss;
        public override string Prompt => "Tomar la Piedra Filosofal y aceptar";
        public override bool CanInteract => boss != null && boss.CurrentPhase == ReflectionBoss.Phase.Acceptance;
        public override void Interact(PlayerInteractor who) => boss.Accept();

        public static StoneAltar Create(Transform parent, Vector3 localPos, ReflectionBoss boss, Material stoneMat, Material glowMat)
        {
            var root = new GameObject("StoneAltar");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            ReflectionBoss.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.2f), stoneMat, keepCollider: true);
            ReflectionBoss.Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 1.2f, 0f), Vector3.one * 0.3f, glowMat, keepCollider: true);
            var l = new GameObject("StoneGlow").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            l.type = LightType.Point; l.range = 6f; l.intensity = 2f; l.color = new Color(1f, 0.25f, 0.15f); l.shadows = LightShadows.None;
            var a = root.AddComponent<StoneAltar>();
            a.boss = boss;
            return a;
        }
    }
}
