using System.Reflection;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// The real threat of the catacombs. Unlike <see cref="StalkerShadow"/> (which
    /// is pure atmosphere), the Pursuer can actually catch you and end the run.
    ///
    /// It lurks in the dark. When the player is close AND in darkness — the oil
    /// lamp is off or nearly dry — it drops into a chase and walks straight toward
    /// the player's position via <see cref="Vector3.MoveTowards"/> on its own
    /// transform (no NavMesh, no physics; distance checks only). Reach the player
    /// (&lt; <see cref="catchDistance"/>) and it calls GameOver.
    ///
    /// Shining a lit torch at it from the front stalls/repels it: it backs away and
    /// drops into Search. If the player hides (a CrouchHide component reports
    /// IsHiding), it loses the trail, searches a moment, then returns to Idle.
    ///
    /// Visually it's the same trick as the stalker: a dark, tall billboard built
    /// from a procedural silhouette texture — no imported assets.
    ///
    /// State machine: Idle -&gt; Chase -&gt; Search -&gt; Idle.
    ///
    /// Coupling is deliberately loose. GameManager and CrouchHide belong to other
    /// systems, so they are reached by tag / reflection rather than hard type
    /// references, keeping this file independently compilable.
    /// </summary>
    public sealed class Pursuer : MonoBehaviour
    {
        [Header("Detection")]
        [Tooltip("Player must be within this distance (and in darkness) to be chased.")]
        public float detectRadius = 14f;
        [Tooltip("Below this distance the player is caught and the run ends.")]
        public float catchDistance = 1.2f;
        [Tooltip("Oil at or below this fraction counts as 'in darkness' even if lit.")]
        [Range(0f, 1f)] public float lowOilThreshold = 0.12f;

        [Header("Movement")]
        public float chaseSpeed = 2.4f;
        public float retreatSpeed = 4.5f;
        [Tooltip("Vertical offset kept below the player's eye line while chasing.")]
        public float floorDrop = 0f; // player pivot is at the feet

        [Header("Torch repel")]
        [Tooltip("If the lit torch points within this angle of the Pursuer, it is repelled.")]
        public float torchRepelAngle = 24f;
        [Tooltip("How far it backs off (world units) before switching to Search.")]
        public float repelDistance = 6f;

        [Header("Search")]
        [Tooltip("Seconds it searches for a lost target before giving up to Idle.")]
        public float searchDuration = 4f;

        [Header("Spawn / lurk")]
        [Tooltip("It only materialises once the player strays this close while in the dark.")]
        public float lurkAppearDist = 20f;
        public float fadeInTime = 0.6f;
        public float fadeOutTime = 0.4f;
        [Range(0f, 1f)] public float maxAlpha = 0.95f;

        enum St { Idle, Chase, Search, Repelled }
        St _state = St.Idle;

        Transform _player;
        Camera _cam;
        OilLamp _lamp;
        Component _crouchHide;        // optional, found by type name via reflection
        PropertyInfo _isHidingProp;   // CrouchHide.IsHiding getter, if present

        Transform _t;                 // the billboard's own transform
        MeshRenderer _mr;
        Material _mat;
        float _alpha;
        float _searchTimer;
        Vector3 _lastKnown;           // where the player was last seen while chasing

        [SerializeField] Color _shadowColor = new Color(0.015f, 0.015f, 0.02f);

        ZombieAnimDriver _model;
        Renderer[] _modelRenderers;

        /// <summary>Cold blue flames licking off the body surface (additive particles).</summary>
        static void AddColdFire(GameObject model)
        {
            var mat = Resources.Load<Material>("Mat_Dust");
            SkinnedMeshRenderer biggest = null;
            foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (biggest == null || s.bounds.size.sqrMagnitude > biggest.bounds.size.sqrMagnitude) biggest = s;
            if (mat == null || biggest == null) return;

            var go = new GameObject("ColdFire");
            go.transform.SetParent(model.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.3f, 0.55f, 1f), new Color(0.6f, 0.85f, 1f));
            main.gravityModifier = -0.25f; // flames rise
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var em = ps.emission;
            em.rateOverTime = 260f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = biggest;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();

            // The fire gives off a weak cold light: you see it coming in the dark.
            var light = new GameObject("ColdFireLight").AddComponent<Light>();
            light.transform.SetParent(model.transform, false);
            light.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            light.type = LightType.Point;
            light.color = new Color(0.35f, 0.55f, 1f);
            light.range = 4f;
            light.intensity = 0.9f;
            light.shadows = LightShadows.None;
        }

        void Start()
        {
            ResolveReferences();
            BuildVisual();
            SetVisible(false);
            _alpha = 0f;
        }

        void ResolveReferences()
        {
            var p = GameObject.FindWithTag("Player");
            if (p) _player = p.transform;
            _cam = Camera.main;
            _lamp = FindAnyObjectByType<OilLamp>();
            TryBindCrouchHide();
        }

        // CrouchHide is owned by another system and may not exist. Bind to it by
        // simple type name and cache its bool IsHiding property if it is present.
        void TryBindCrouchHide()
        {
            if (_player == null) return;
            var behaviours = _player.GetComponentsInParent<MonoBehaviour>();
            foreach (var b in behaviours)
            {
                if (b == null) continue;
                if (b.GetType().Name != "CrouchHide") continue;
                var prop = b.GetType().GetProperty("IsHiding",
                    BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.PropertyType == typeof(bool))
                {
                    _crouchHide = b;
                    _isHidingProp = prop;
                }
                return;
            }
        }

        void BuildVisual()
        {
            // El Ardiente (GDD §12): a charred corpse burning with cold blue fire,
            // when the Asset Store zombie is imported; otherwise a shadow billboard.
            var lib = CharacterLibrary.Get();
            var body = new GameObject("ElArdiente");
            body.transform.SetParent(transform, false);
            var model = CharacterLibrary.Spawn(lib != null ? lib.maleZombie : null, body.transform, 1.85f);
            if (model != null)
            {
                _t = body.transform;
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Billboard() faces -look
                model.walkReference = 1.1f;
                CharacterLibrary.Tint(model.gameObject, new Color(0.22f, 0.24f, 0.3f), 0.55f);
                _model = model;
                _modelRenderers = model.GetComponentsInChildren<Renderer>();
                AddColdFire(model.gameObject);
                return;
            }
            Destroy(body);

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");

            var go = new GameObject("PursuerBillboard");
            go.transform.SetParent(transform, false);
            _t = go.transform;

            go.AddComponent<MeshFilter>().sharedMesh = FigureQuad();
            _mr = go.AddComponent<MeshRenderer>();
            _mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mr.receiveShadows = false;

            _mat = new Material(shader);
            SetTransparent(_mat);
            var tex = BuildFigureTexture();
            _mat.mainTexture = tex;
            if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", tex);
            var col = new Color(_shadowColor.r, _shadowColor.g, _shadowColor.b, 0f);
            _mat.color = col;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", col);
            _mr.sharedMaterial = _mat;
        }

        void LateUpdate()
        {
            // Freeze the hunt outside active play (menu/pause/game-over/victory).
            if (!GameManager.IsPlaying && GameManager.Instance != null) return;

            if (_player == null) { ResolveReferences(); if (_player == null) return; }
            if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }

            switch (_state)
            {
                case St.Idle:     TickIdle();     break;
                case St.Chase:    TickChase();    break;
                case St.Search:   TickSearch();   break;
                case St.Repelled: TickRepelled(); break;
            }

            Billboard();
            FadeToward(_state == St.Idle ? 0f : maxAlpha);
        }

        // --- states ---

        void TickIdle()
        {
            // Lurk unseen until the player wanders near while in darkness, then
            // reveal and give chase.
            float d = PlayerDistance();
            if (!IsShown() && d <= lurkAppearDist && InDarkness())
            {
                _t.position = SpawnBehindOrNear();
                SetVisible(true);
            }

            if (CanChase(d))
            {
                _lastKnown = _player.position;
                _state = St.Chase;
                CameraFeel.Shake(0.45f); // scare spike: it has seen you
                GameAudio.Sting();
            }
        }

        void TickChase()
        {
            float d = PlayerDistance();

            if (IsHidden())           { EnterSearch(); return; }
            if (IsBeingLit())         { _state = St.Repelled; return; }
            if (!InDarkness() || d > detectRadius) { EnterSearch(); return; }

            _lastKnown = _player.position;

            Vector3 target = new Vector3(_player.position.x,
                                         _player.position.y - floorDrop,
                                         _player.position.z);
            _t.position = Vector3.MoveTowards(_t.position, target, chaseSpeed * Time.deltaTime);

            if (d <= catchDistance) Catch();
        }

        void TickSearch()
        {
            _searchTimer -= Time.deltaTime;

            // Creep toward the last place the player was seen, slowly.
            _t.position = Vector3.MoveTowards(_t.position, _lastKnown, chaseSpeed * 0.5f * Time.deltaTime);

            float d = PlayerDistance();
            if (!IsHidden() && InDarkness() && !IsBeingLit() && d <= detectRadius)
            {
                _state = St.Chase; // picked the trail back up
                return;
            }

            if (_searchTimer <= 0f)
            {
                SetVisible(false);
                _state = St.Idle;
            }
        }

        void TickRepelled()
        {
            // Back away from the player along the ground, then search once it has
            // enough distance or the torch stops pointing at it.
            Vector3 away = _t.position - _player.position; away.y = 0f;
            if (away.sqrMagnitude > 0.001f)
                _t.position += away.normalized * retreatSpeed * Time.deltaTime;

            if (!IsBeingLit() || Vector3.Distance(_t.position, _player.position) >= repelDistance)
                EnterSearch();
        }

        void EnterSearch()
        {
            _searchTimer = searchDuration;
            _state = St.Search;
        }

        // --- threat decisions ---

        bool CanChase(float distance)
        {
            if (distance > detectRadius) return false;
            if (!InDarkness()) return false;
            if (IsHidden()) return false;
            if (IsBeingLit()) return false;
            return true;
        }

        /// <summary>Dark enough to hunt: lamp off, out of oil, or oil below threshold.</summary>
        bool InDarkness()
        {
            if (_lamp == null) return true; // no lamp found -> assume dark
            if (!_lamp.isLit) return true;
            return _lamp.Oil <= lowOilThreshold;
        }

        /// <summary>True when the player is actively hiding (CrouchHide.IsHiding).</summary>
        bool IsHidden()
        {
            if (_crouchHide == null || _isHidingProp == null) return false;
            try { return (bool)_isHidingProp.GetValue(_crouchHide); }
            catch { return false; }
        }

        /// <summary>The lit torch is pointed roughly at the Pursuer from the front.</summary>
        bool IsBeingLit()
        {
            if (_lamp == null || !_lamp.isLit || _lamp.Oil <= 0f) return false;
            Transform lampT = _lamp.transform;
            Vector3 to = _t.position - lampT.position;
            if (to.sqrMagnitude < 0.0001f) return true;
            return Vector3.Angle(lampT.forward, to.normalized) <= torchRepelAngle;
        }

        void Catch()
        {
            SetVisible(false);
            _state = St.Idle;
            TriggerGameOver("Algo te alcanzo en la oscuridad");
        }

        // GameManager belongs to another system. Reach it loosely so this file
        // compiles on its own: find a "GameManager" by type name, read its static
        // Instance, and invoke TriggerGameOver(string). Fall back to SendMessage.
        static void TriggerGameOver(string reason)
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (mb == null) continue;
                var type = mb.GetType();
                if (type.Name != "GameManager") continue;

                var method = type.GetMethod("TriggerGameOver",
                    BindingFlags.Public | BindingFlags.Instance,
                    null, new[] { typeof(string) }, null);
                if (method != null)
                {
                    method.Invoke(mb, new object[] { reason });
                    return;
                }
                mb.SendMessage("TriggerGameOver", reason, SendMessageOptions.DontRequireReceiver);
                return;
            }
            Debug.Log("[Pursuer] GameOver: " + reason);
        }

        // --- helpers ---

        float PlayerDistance() => Vector3.Distance(_t.position, _player.position);

        Vector3 SpawnBehindOrNear()
        {
            // Materialise just outside the catch zone, behind the player's view so
            // the first sight of it is unsettling.
            Vector3 back = -_cam.transform.forward; back.y = 0f;
            if (back.sqrMagnitude < 0.001f) back = -_player.forward;
            back.Normalize();
            Vector3 pos = _player.position + back * Mathf.Min(detectRadius * 0.8f, 8f);
            pos.y = _player.position.y - floorDrop;
            return pos;
        }

        void Billboard()
        {
            if (_t == null) return;
            Vector3 look = _player.position - _t.position; look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                _t.rotation = Quaternion.LookRotation(-look.normalized, Vector3.up);
        }

        bool IsShown() => _model != null ? _model.gameObject.activeSelf : _mr != null && _mr.enabled;

        void SetVisible(bool on)
        {
            if (_mr != null) _mr.enabled = on;
            if (_model != null) _model.gameObject.SetActive(on);
            if (!on) { _alpha = 0f; SetAlpha(0f); }
        }

        void FadeToward(float goal)
        {
            float rate = goal > _alpha ? fadeInTime : fadeOutTime;
            _alpha = Mathf.MoveTowards(_alpha, goal, Time.deltaTime / Mathf.Max(0.01f, rate));
            SetAlpha(_alpha);
            if (_alpha <= 0.001f && goal <= 0f && _state == St.Idle)
            {
                if (_mr != null) _mr.enabled = false;
                if (_model != null) _model.gameObject.SetActive(false);
            }
        }

        void SetAlpha(float a)
        {
            if (_modelRenderers != null)
            {
                // Opaque model: it materialises by flickering in and out, like a
                // failing light, until it is fully there.
                if (a > 0.001f && !_model.gameObject.activeSelf) _model.gameObject.SetActive(true);
                bool show = a >= maxAlpha - 0.01f || Random.value < a;
                foreach (var r in _modelRenderers) r.enabled = show;
                return;
            }
            if (_mat == null) return;
            var c = _mat.color; c.a = a; _mat.color = c;
            if (_mat.HasProperty("_BaseColor"))
            {
                var bc = _mat.GetColor("_BaseColor"); bc.a = a; _mat.SetColor("_BaseColor", bc);
            }
        }

        // ---- procedural assets (mirror of StalkerShadow's trick) ----

        static Mesh _quad;
        static Mesh FigureQuad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "PursuerQuad" };
            float w = 0.6f, h = 2.05f; // a shade taller/wider than the stalker
            _quad.vertices = new[]
            {
                new Vector3(-w, 0f, 0), new Vector3(w, 0f, 0),
                new Vector3(w, h, 0),   new Vector3(-w, h, 0)
            };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quad.RecalculateNormals();
            _quad.RecalculateBounds();
            return _quad;
        }

        static Texture2D _figTex;
        static Texture2D BuildFigureTexture()
        {
            if (_figTex != null) return _figTex;
            int w = 96, h = 192;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "PursuerTex" };
            var px = new Color[w * h];
            float cx = w * 0.5f;

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float ny = (float)y / h;   // 0 feet -> 1 head
                float dx = Mathf.Abs(x - cx);

                float halfW;
                if (ny > 0.82f)                       // head
                    halfW = Mathf.Lerp(w * 0.17f, 0f, Mathf.InverseLerp(0.82f, 1f, ny));
                else if (ny > 0.72f)                  // neck
                    halfW = w * 0.11f;
                else if (ny > 0.58f)                  // shoulders (widest)
                    halfW = w * 0.36f;
                else                                   // torso -> legs, tapering
                    halfW = Mathf.Lerp(w * 0.32f, w * 0.15f, Mathf.InverseLerp(0f, 0.58f, ny));

                float inside = Mathf.Clamp01(1f - dx / Mathf.Max(1f, halfW));
                float a = Mathf.SmoothStep(0f, 1f, inside);
                a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.07f, ny)); // dissolve feet
                px[y * w + x] = new Color(0.015f, 0.015f, 0.02f, a);
            }
            t.SetPixels(px);
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply();
            _figTex = t;
            return t;
        }

        static void SetTransparent(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
