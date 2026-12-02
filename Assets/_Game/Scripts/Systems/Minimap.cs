using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Small round map in the top-right corner, like a compass: it turns with
    /// the player (your heading always points up) and only shows a few metres
    /// around you, and only the tunnels you have already walked. The rest of
    /// the level stays black. M hides it.
    ///
    /// Drawn into a small Texture2D a few times per second (no extra camera or
    /// RenderTexture): each pixel is rotated into the world and looks up the
    /// cell of the current level's grid.
    /// </summary>
    public sealed class Minimap : MonoBehaviour
    {
        public float viewRadius = 9f;   // metres shown from the centre to the rim
        public int revealRadius = 1;    // cells around you marked as explored
        public KeyCode toggleKey = KeyCode.M;

        const int Res = 128;
        static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        static readonly Color Unknown = new Color(0.02f, 0.02f, 0.02f, 0.6f);
        static readonly Color RockC = new Color(0.07f, 0.06f, 0.05f, 0.75f);
        static readonly Color FloorC = new Color(0.62f, 0.54f, 0.40f, 0.85f);
        static readonly Color WaterC = new Color(0.18f, 0.26f, 0.30f, 0.85f);
        static readonly Color CrawlC = new Color(0.38f, 0.32f, 0.24f, 0.85f);
        static readonly Color RimC = new Color(0.55f, 0.42f, 0.22f, 1f);
        static readonly Color PlayerC = new Color(1f, 0.78f, 0.35f, 1f);

        CatacombsBuilder _builder;
        Transform _player, _cam;
        Texture2D _tex;
        Color[] _px;
        bool[] _seen;
        GridMap _seenMap;
        float _next;
        bool _visible = true;
        GUIStyle _north;
        Vector2 _northDir;

        void Start()
        {
            _builder = FindAnyObjectByType<CatacombsBuilder>();
            var p = GameObject.FindWithTag("Player");
            if (p != null) { _player = p.transform; var c = p.GetComponentInChildren<Camera>(); _cam = c != null ? c.transform : _player; }
            _tex = new Texture2D(Res, Res, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _px = new Color[Res * Res];
        }

        void OnDestroy() { if (_tex != null) Destroy(_tex); }

        GridMap CurrentMap()
        {
            if (_builder == null || _builder.Levels.Count == 0) return null;
            int i = Mathf.Clamp(Missions.CurrentLevel, 0, _builder.Levels.Count - 1);
            return _builder.Levels[i]?.Result?.Map;
        }

        void Update()
        {
            if (Input.GetKeyDown(toggleKey)) _visible = !_visible;
            if (_player == null || !GameManager.IsPlaying) return;
            var map = CurrentMap();
            if (map == null) return;

            if (map != _seenMap) { _seenMap = map; _seen = new bool[map.Width * map.Height]; }
            var here = _builder.WorldToCell(_player.position);
            for (int dy = -revealRadius; dy <= revealRadius; dy++)
            for (int dx = -revealRadius; dx <= revealRadius; dx++)
                if (map.InBounds(here.x + dx, here.y + dy)) _seen[(here.y + dy) * map.Width + here.x + dx] = true;

            if (_visible && Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.08f; Redraw(map); }
        }

        void Redraw(GridMap map)
        {
            Vector3 f3 = _cam.forward; f3.y = 0f;
            if (f3.sqrMagnitude < 1e-4f) f3 = _player.forward;
            var f = new Vector2(f3.x, f3.z).normalized;
            var right = new Vector2(f.y, -f.x);
            var origin = new Vector2(_player.position.x, _player.position.z);
            float cs = _builder.cellSize;
            // World north in map space, for the "N" on the rim.
            _northDir = new Vector2(-f.x, f.y);

            for (int y = 0; y < Res; y++)
            for (int x = 0; x < Res; x++)
            {
                float u = (x + 0.5f) / Res * 2f - 1f, v = (y + 0.5f) / Res * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                Color c;
                if (r > 1f) c = Clear;
                else if (r > 0.93f) c = RimC;
                else
                {
                    var w = origin + (right * u + f * v) * viewRadius;
                    int cx = Mathf.FloorToInt(w.x / cs), cy = Mathf.FloorToInt(w.y / cs);
                    c = !map.InBounds(cx, cy) || !_seen[cy * map.Width + cx] ? Unknown : Tint(map[cx, cy]);
                    c.a *= Mathf.Clamp01((0.93f - r) * 6f) * 0.7f + 0.3f; // fades toward the rim
                }
                _px[y * Res + x] = c;
            }
            DrawPlayer();
            _tex.SetPixels(_px);
            _tex.Apply(false);
        }

        static Color Tint(Cell cell) => cell switch
        {
            Cell.Rock => RockC,
            Cell.Water => WaterC,
            Cell.Crawl => CrawlC,
            _ => FloorC,
        };

        /// <summary>A small arrow at the centre, always pointing up (your heading).</summary>
        void DrawPlayer()
        {
            int c = Res / 2;
            for (int row = 0; row < 9; row++)
            {
                int half = row / 2;
                for (int dx = -half; dx <= half; dx++)
                    _px[(c + 4 - row) * Res + c + dx] = PlayerC;
            }
        }

        void OnGUI()
        {
            if (!_visible || _tex == null || !GameManager.IsPlaying || DeathSequence.Playing || CurrentMap() == null) return;
            float k = Screen.height / 1080f;
            float size = 190f * k, margin = 24f * k;
            var rect = new Rect(Screen.width - size - margin, margin, size, size);
            GUI.DrawTexture(rect, _tex);

            if (_north == null)
                _north = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _north.fontSize = Mathf.RoundToInt(16 * k);
            _north.normal.textColor = new Color(0.95f, 0.85f, 0.6f);
            var n = rect.center + new Vector2(_northDir.x, -_northDir.y) * (size * 0.5f - 12f * k);
            GUI.Label(new Rect(n.x - 12f * k, n.y - 12f * k, 24f * k, 24f * k), "N", _north);
        }
    }
}
