using System.Collections.Generic;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// "Pareidolia" horror: faint faces that seem to watch from the dark ends of
    /// the tunnels, but dissolve the moment you get close — like imagining a face
    /// in the dark, or feeling followed. Each face is a camera-facing billboard
    /// that only shows within a distance band: invisible when far, fading in at
    /// mid range, and fading back out (then relocating) as you approach.
    ///
    /// Purely atmospheric — no collision, no gameplay effect, no jump scare audio.
    /// Placement is seed-driven off walkable cells so it costs no manual work.
    /// </summary>
    public sealed class GhostFaces : MonoBehaviour
    {
        struct Face
        {
            public Transform T;
            public MeshRenderer R;
            public Material Mat;
            public float BaseAlpha;
            public float BobPhase;
            public Vector3 RestPos;   // world resting position (bob oscillates around it)
        }

        [Header("Visibility band (metres)")]
        public float showFar = 32f;    // beyond this: invisible (too far in the dark)
        public float showNear = 3f;    // closer than this: it "wasn't there"
        public float peakDist = 12f;   // most visible around here
        public float maxAlpha = 0.85f; // strong presence — you WILL notice them

        [Header("Behaviour")]
        public float relocateDist = 3f;     // when you get this close, it vanishes & moves
        public float bobSpeed = 0.6f;
        public float bobAmount = 0.12f;

        readonly List<Face> _faces = new List<Face>();
        readonly List<Vector3> _spots = new List<Vector3>();
        Transform _player;
        System.Random _rng;

        /// <summary>
        /// Build the face pool. Called by the scene generator with candidate
        /// world positions (typically wall-adjacent floor cells, at eye height).
        /// </summary>
        public void Initialize(IList<Vector3> candidateSpots, int count, int seed, Color faceColor)
        {
            _rng = new System.Random(seed);
            _spots.Clear();
            _spots.AddRange(candidateSpots);
            if (_spots.Count == 0) return;

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");

            var tex = BuildFaceTexture();

            count = Mathf.Min(count, _spots.Count);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("GhostFace");
                go.transform.SetParent(transform, false);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = Quad();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var mat = new Material(shader);
                SetTransparent(mat);
                if (tex) mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap") && tex) mat.SetTexture("_BaseMap", tex);
                mat.color = new Color(faceColor.r, faceColor.g, faceColor.b, 0f);
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", new Color(faceColor.r, faceColor.g, faceColor.b, 0f));
                mr.sharedMaterial = mat;

                var f = new Face
                {
                    T = go.transform,
                    R = mr,
                    Mat = mat,
                    BaseAlpha = maxAlpha * (0.6f + 0.4f * (float)_rng.NextDouble()),
                    BobPhase = (float)_rng.NextDouble() * 6.283f
                };
                Relocate(ref f);
                _faces.Add(f);
            }
        }

        // Fields the scene generator sets so we can re-initialize ourselves at
        // runtime with fresh materials (materials created via `new Material` in the
        // editor are NOT saved into the scene, so serialized faces are invisible).
        [SerializeField] int _count;
        [SerializeField] int _seed;
        [SerializeField] Color _faceColor = new Color(0.86f, 0.84f, 0.80f);

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            if (p) _player = p.transform;

            // If no live faces (fresh Play from a saved scene), rebuild from the
            // builder's spots with valid runtime materials. Kill any stale children
            // the editor serialized (their materials are dead).
            if (Application.isPlaying && _faces.Count == 0)
            {
                for (int i = transform.childCount - 1; i >= 0; i--)
                    Destroy(transform.GetChild(i).gameObject);

                var builder = FindAnyObjectByType<CatacombsBuilder>();
                if (builder != null)
                {
                    if (builder.FaceSpots.Count == 0)
                        try { builder.Build(); } catch (System.Exception e) { Debug.LogError("[GhostFaces] build failed: " + e); }

                    if (builder.FaceSpots.Count > 0)
                    {
                        int c = _count > 0 ? _count : Mathf.Clamp(builder.FaceSpots.Count / 20, 16, 60);
                        Initialize(builder.FaceSpots, c, _seed, _faceColor);
                    }
                }
            }
        }

        /// <summary>Store params so Start() can rebuild at runtime.</summary>
        public void Configure(int count, int seed, Color faceColor)
        {
            _count = count; _seed = seed; _faceColor = faceColor;
        }

        void LateUpdate()
        {
            if (_player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p) _player = p.transform; else return;
            }

            Vector3 eye = _player.position;
            for (int i = 0; i < _faces.Count; i++)
            {
                var f = _faces[i];
                if (f.T == null) continue;

                float dist = Vector3.Distance(eye, f.RestPos);

                // Get too close and the face "was never there": fade to nothing
                // and quietly relocate to a new dark spot around you.
                if (dist < relocateDist)
                {
                    SetAlpha(f, 0f);
                    Relocate(ref f);
                    _faces[i] = f;
                    continue;
                }

                // Distance-band alpha: 0 far away, peak mid, 0 up close.
                float a;
                if (dist >= showFar || dist <= showNear) a = 0f;
                else if (dist > peakDist)
                    a = Mathf.InverseLerp(showFar, peakDist, dist);
                else
                    a = Mathf.InverseLerp(showNear, peakDist, dist);

                a *= f.BaseAlpha;

                // Subtle vertical bob around the resting position.
                float bob = Mathf.Sin(Time.time * bobSpeed + f.BobPhase) * bobAmount;
                f.T.position = f.RestPos + Vector3.up * bob;

                // Billboard: always face the player, kept upright.
                Vector3 look = eye - f.T.position; look.y = 0f;
                if (look.sqrMagnitude > 0.001f)
                    f.T.rotation = Quaternion.LookRotation(-look.normalized, Vector3.up);

                SetAlpha(f, a);
                _faces[i] = f;
            }
        }

        void Relocate(ref Face f)
        {
            if (_spots.Count == 0) return;
            f.RestPos = _spots[_rng.Next(_spots.Count)];
            f.T.position = f.RestPos;
            SetAlpha(f, 0f);
        }

        void SetAlpha(Face f, float a)
        {
            if (f.Mat == null) return;
            var c = f.Mat.color; c.a = a; f.Mat.color = c;
            if (f.Mat.HasProperty("_BaseColor"))
            {
                var bc = f.Mat.GetColor("_BaseColor"); bc.a = a; f.Mat.SetColor("_BaseColor", bc);
            }
        }

        // ---- assets ----
        static Mesh _quad;
        static Mesh Quad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "FaceQuad" };
            float w = 0.6f, h = 0.8f; // a head-sized billboard
            _quad.vertices = new[]
            {
                new Vector3(-w, -h, 0), new Vector3(w, -h, 0),
                new Vector3(w, h, 0),   new Vector3(-w, h, 0)
            };
            _quad.uv = new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quad.RecalculateNormals();
            _quad.RecalculateBounds();
            return _quad;
        }

        // A soft, pale face: two dark eye sockets and a shadowed mouth on a faint
        // oval — enough for the brain to read "face" in the dark, nothing sharp.
        static Texture2D _faceTex;
        static Texture2D BuildFaceTexture()
        {
            if (_faceTex != null) return _faceTex;
            int s = 128;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "GhostFaceTex" };
            var px = new Color[s * s];
            Vector2 c = new Vector2(s * 0.5f, s * 0.5f);
            Vector2 eyeL = new Vector2(s * 0.36f, s * 0.60f);
            Vector2 eyeR = new Vector2(s * 0.64f, s * 0.60f);
            Vector2 mouth = new Vector2(s * 0.5f, s * 0.30f);

            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                var p = new Vector2(x, y);
                // Oval face falloff.
                float ox = (x - c.x) / (s * 0.34f);
                float oy = (y - c.y) / (s * 0.46f);
                float oval = 1f - Mathf.Clamp01(ox * ox + oy * oy);
                float face = Mathf.SmoothStep(0f, 1f, oval) * 0.7f;

                // Dark features subtract from the pale face.
                float eL = Blob(p, eyeL, s * 0.07f);
                float eR = Blob(p, eyeR, s * 0.07f);
                float m = Blob(p, mouth, s * 0.10f);
                float dark = Mathf.Clamp01(eL + eR + m);

                float lum = Mathf.Clamp01(face - dark * 0.9f);
                float alpha = Mathf.Clamp01(face * 1.1f);
                px[y * s + x] = new Color(lum, lum, lum, alpha);
            }
            t.SetPixels(px);
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply();
            _faceTex = t;
            return t;
        }

        static float Blob(Vector2 p, Vector2 center, float radius)
        {
            float d = Vector2.Distance(p, center) / radius;
            return Mathf.Clamp01(1f - d);
        }

        static void SetTransparent(Material m)
        {
            // URP/Unlit transparent setup (falls back gracefully on other shaders).
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // transparent
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);     // alpha
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
