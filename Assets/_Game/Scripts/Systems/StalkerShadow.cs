using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// A dark stalking figure that only shows itself "out of the corner of your
    /// eye". Every so often it appears — at the far end of a tunnel or just at the
    /// edge of view — as a black humanoid silhouette. If you look straight at it,
    /// it slips away: it either strides across and vanishes, or simply fades out,
    /// then relocates to another dark spot to wait. You never get to confront it,
    /// which is exactly the "something is following me" dread.
    ///
    /// Purely atmospheric: no collision, no damage. A billboard silhouette with a
    /// procedurally drawn figure texture (no assets). Placement is seeded off the
    /// builder's wall-adjacent spots, same pool the ghost faces use.
    /// </summary>
    public sealed class StalkerShadow : MonoBehaviour
    {
        [Header("Appearance schedule (seconds)")]
        public float minHidden = 3f;    // dormant time between sightings
        public float maxHidden = 8f;
        public float lingerMax = 6f;    // longest it stays if you don't look

        [Header("Visibility")]
        [Range(0f, 1f)] public float maxAlpha = 0.92f;
        public float fadeInTime = 0.5f;
        public float fadeOutTime = 0.35f;
        public float minSpawnDist = 6f;   // never materialise on top of you
        public float maxSpawnDist = 28f;

        [Header("Reacts to your gaze")]
        [Tooltip("If the camera's view direction is within this angle of the " +
                 "shadow, it counts as 'being looked at' and it flees/fades.")]
        public float lookAngle = 22f;
        [Tooltip("Chance it strides sideways and vanishes (vs. just fading) when spotted.")]
        [Range(0f, 1f)] public float crossChance = 0.5f;
        public float crossSpeed = 3.2f;

        enum St { Hidden, Showing, Fleeing }
        St _state = St.Hidden;

        Transform _player;
        Camera _cam;
        Transform _t;
        MeshRenderer _mr;
        Material _mat;

        readonly List<Vector3> _spots = new List<Vector3>();
        System.Random _rng;
        float _timer;       // generic per-state timer
        float _alpha;
        Vector3 _crossDir;  // horizontal stride direction while fleeing

        public void Initialize(IList<Vector3> candidateSpots, int seed, Color shadowColor)
        {
            _rng = new System.Random(seed);
            _spots.Clear();
            if (candidateSpots != null) _spots.AddRange(candidateSpots);

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");

            var go = new GameObject("StalkerShadow");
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
            var col = new Color(shadowColor.r, shadowColor.g, shadowColor.b, 0f);
            _mat.color = col;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", col);
            _mr.sharedMaterial = _mat;

            _mr.enabled = false;
            _timer = Mathf.Lerp(minHidden, maxHidden, (float)_rng.NextDouble());
        }

        [SerializeField] int _seed;
        [SerializeField] Color _shadowColor = new Color(0.02f, 0.02f, 0.03f);

        /// <summary>Store params so Start() can rebuild at runtime.</summary>
        public void Configure(int seed, Color shadowColor)
        {
            _seed = seed; _shadowColor = shadowColor;
        }

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            if (p) _player = p.transform;
            var c = Camera.main;
            if (c) _cam = c;

            // Rebuild at runtime with a fresh material (editor-created materials
            // aren't serialized). Kill stale serialized children first.
            if (Application.isPlaying && _t == null)
            {
                for (int i = transform.childCount - 1; i >= 0; i--)
                    Destroy(transform.GetChild(i).gameObject);

                var builder = FindAnyObjectByType<CatacombsBuilder>();
                if (builder != null)
                {
                    if (builder.FaceSpots.Count == 0)
                        try { builder.Build(); } catch (System.Exception e) { Debug.LogError("[Stalker] build failed: " + e); }
                    Initialize(builder.FaceSpots, _seed, _shadowColor);
                }
            }
        }

        void LateUpdate()
        {
            if (_player == null) { var p = GameObject.FindWithTag("Player"); if (p) _player = p.transform; else return; }
            if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }

            switch (_state)
            {
                case St.Hidden:   TickHidden();   break;
                case St.Showing:  TickShowing();  break;
                case St.Fleeing:  TickFleeing();  break;
            }
        }

        void TickHidden()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            if (!TrySpawn()) { _timer = 0.5f; return; } // no valid spot yet, retry soon
            _state = St.Showing;
            _timer = lingerMax;
            _alpha = 0f;
            _mr.enabled = true;
        }

        void TickShowing()
        {
            // Fade in to a partial presence.
            _alpha = Mathf.MoveTowards(_alpha, maxAlpha, Time.deltaTime / Mathf.Max(0.01f, fadeInTime));
            Billboard();
            SetAlpha(_alpha);

            _timer -= Time.deltaTime;

            // Spotted? (camera looking roughly at it) → it flees.
            if (IsLookedAt() || _timer <= 0f)
            {
                _state = St.Fleeing;
                if (_rng.NextDouble() < crossChance)
                {
                    // Stride sideways relative to the player's view.
                    Vector3 right = _cam.transform.right; right.y = 0f; right.Normalize();
                    _crossDir = (_rng.NextDouble() < 0.5) ? right : -right;
                }
                else _crossDir = Vector3.zero; // just fade where it stands
            }
        }

        void TickFleeing()
        {
            if (_crossDir != Vector3.zero)
                _t.position += _crossDir * crossSpeed * Time.deltaTime;

            Billboard();
            _alpha = Mathf.MoveTowards(_alpha, 0f, Time.deltaTime / Mathf.Max(0.01f, fadeOutTime));
            SetAlpha(_alpha);

            if (_alpha <= 0.001f)
            {
                _mr.enabled = false;
                _state = St.Hidden;
                _timer = Mathf.Lerp(minHidden, maxHidden, (float)_rng.NextDouble());
            }
        }

        // Pick a dark spot within the distance band that's roughly in front of the
        // player (so it's at the end of a tunnel / edge of view, not behind them).
        bool TrySpawn()
        {
            if (_spots.Count == 0) return false;
            for (int tries = 0; tries < 12; tries++)
            {
                Vector3 spot = _spots[_rng.Next(_spots.Count)];
                float d = Vector3.Distance(spot, _player.position);
                if (d < minSpawnDist || d > maxSpawnDist) continue;

                Vector3 to = (spot - _player.position); to.y = 0f;
                Vector3 fwd = _cam.transform.forward; fwd.y = 0f;
                if (to.sqrMagnitude < 0.01f || fwd.sqrMagnitude < 0.01f) continue;
                // In front-ish (within ~70° of view) but not dead-centre — the
                // edge of vision is where it belongs.
                float ang = Vector3.Angle(fwd.normalized, to.normalized);
                if (ang > 70f || ang < lookAngle) continue;

                // Stand it on the floor of that spot (spots are at eye height).
                _t.position = new Vector3(spot.x, spot.y - 0.6f, spot.z);
                return true;
            }
            return false;
        }

        bool IsLookedAt()
        {
            Vector3 to = (_t.position - _cam.transform.position);
            if (to.sqrMagnitude < 0.01f) return true;
            return Vector3.Angle(_cam.transform.forward, to.normalized) < lookAngle;
        }

        void Billboard()
        {
            Vector3 look = _player.position - _t.position; look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                _t.rotation = Quaternion.LookRotation(-look.normalized, Vector3.up);
        }

        void SetAlpha(float a)
        {
            var c = _mat.color; c.a = a; _mat.color = c;
            if (_mat.HasProperty("_BaseColor"))
            {
                var bc = _mat.GetColor("_BaseColor"); bc.a = a; _mat.SetColor("_BaseColor", bc);
            }
        }

        // ---- assets ----
        static Mesh _quad;
        static Mesh FigureQuad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "StalkerQuad" };
            float w = 0.55f, h = 1.9f; // a tall, person-sized billboard
            _quad.vertices = new[]
            {
                new Vector3(-w, 0f, 0), new Vector3(w, 0f, 0),
                new Vector3(w, h, 0),   new Vector3(-w, h, 0)
            };
            _quad.uv = new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quad.RecalculateNormals();
            _quad.RecalculateBounds();
            return _quad;
        }

        // A near-black humanoid silhouette: head + shoulders + tapering body, soft
        // edges. Alpha is the shape; colour stays dark so it reads as a shadow.
        static Texture2D _figTex;
        static Texture2D BuildFigureTexture()
        {
            if (_figTex != null) return _figTex;
            int w = 96, h = 192;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "StalkerTex" };
            var px = new Color[w * h];
            float cx = w * 0.5f;

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float ny = (float)y / h;       // 0 feet → 1 head
                float dx = Mathf.Abs(x - cx);

                // Body half-width profile down the figure.
                float halfW;
                if (ny > 0.82f)                       // head
                    halfW = Mathf.Lerp(w * 0.16f, 0f, Mathf.InverseLerp(0.82f, 1f, ny));
                else if (ny > 0.72f)                  // neck
                    halfW = w * 0.10f;
                else if (ny > 0.60f)                  // shoulders (widest)
                    halfW = w * 0.34f;
                else                                   // torso → legs, tapering
                    halfW = Mathf.Lerp(w * 0.30f, w * 0.14f, Mathf.InverseLerp(0f, 0.60f, ny));

                float inside = Mathf.Clamp01(1f - dx / Mathf.Max(1f, halfW));
                // Soft edge.
                float a = Mathf.SmoothStep(0f, 1f, inside);
                // Fade the very bottom so feet dissolve into the dark floor.
                a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.08f, ny));
                px[y * w + x] = new Color(0.02f, 0.02f, 0.03f, a);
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
