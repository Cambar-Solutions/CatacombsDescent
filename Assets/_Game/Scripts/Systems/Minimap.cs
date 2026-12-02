using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// Small round map in the top-right corner, like a compass: it turns with
    /// the player (your heading always points up) and only shows a few metres
    /// around you, and only the tunnels you have already walked. The rest of
    /// the level stays black. M opens the full map of the current level
    /// (north up, explored cells only, an arrow where you stand); M or Esc closes it.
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
        bool _fullOpen;
        Texture2D _fullTex;
        Color[] _fullPx;
        float _nextFull;

        /// <summary>True while the full map is open (for tests and the pause key).</summary>
        public bool FullOpen => _fullOpen;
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

        void OnDestroy() { if (_tex != null) Destroy(_tex); if (_fullTex != null) Destroy(_fullTex); }

        GridMap CurrentMap()
        {
            if (_builder == null || _builder.Levels.Count == 0) return null;
            int i = Mathf.Clamp(Missions.CurrentLevel, 0, _builder.Levels.Count - 1);
            return _builder.Levels[i]?.Result?.Map;
        }

        void Update()
        {
            if (_player == null || !GameManager.IsPlaying) { _fullOpen = false; return; }
            if (Input.GetKeyDown(toggleKey)) SetFullOpen(!_fullOpen);
            var map = CurrentMap();
            if (map == null) return;

            if (map != _seenMap) { _seenMap = map; _seen = new bool[map.Width * map.Height]; }
            var here = _builder.WorldToCell(_player.position);
            for (int dy = -revealRadius; dy <= revealRadius; dy++)
            for (int dx = -revealRadius; dx <= revealRadius; dx++)
                if (map.InBounds(here.x + dx, here.y + dy)) _seen[(here.y + dy) * map.Width + here.x + dx] = true;

            if (_fullOpen)
            {
                if (Time.unscaledTime >= _nextFull) { _nextFull = Time.unscaledTime + 0.25f; RedrawFull(map); }
            }
            else if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.08f; Redraw(map); }
        }

        public void SetFullOpen(bool open)
        {
            _fullOpen = open;
            _nextFull = 0f;
        }

        /// <summary>The whole level, one pixel per cell; unexplored cells stay black.</summary>
        void RedrawFull(GridMap map)
        {
            if (_fullTex == null || _fullTex.width != map.Width || _fullTex.height != map.Height)
            {
                if (_fullTex != null) Destroy(_fullTex);
                _fullTex = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                _fullPx = new Color[map.Width * map.Height];
            }
            for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                int i = y * map.Width + x;
                if (!_seen[i]) { _fullPx[i] = Unknown; continue; }
                var c = map[x, y] == Cell.Rock ? RockC : Tint(map[x, y]);
                c.a = 1f;
                _fullPx[i] = c;
            }
            _fullTex.SetPixels(_fullPx);
            _fullTex.Apply(false);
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
            if (_tex == null || !GameManager.IsPlaying || DeathSequence.Playing || CurrentMap() == null) return;
            float k = Screen.height / 1080f;
            if (_fullOpen) { DrawFull(k); return; }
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

        static Texture2D _veil;

        void DrawFull(float k)
        {
            if (_fullTex == null) return;
            if (_veil == null) { _veil = new Texture2D(1, 1); _veil.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.85f)); _veil.Apply(); }
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _veil);

            // Fit the level in the screen, square cells, north up.
            float maxW = Screen.width * 0.9f, maxH = Screen.height * 0.78f;
            float cell = Mathf.Floor(Mathf.Min(maxW / _fullTex.width, maxH / _fullTex.height));
            if (cell < 1f) cell = Mathf.Min(maxW / _fullTex.width, maxH / _fullTex.height);
            float w = _fullTex.width * cell, h = _fullTex.height * cell;
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + 20f * k, w, h);
            GUI.DrawTexture(rect, _fullTex);

            if (_north == null)
                _north = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _north.normal.textColor = new Color(0.95f, 0.85f, 0.6f);

            // Where you are: an arrow turned to your heading.
            var cs = _builder.cellSize;
            float px = rect.x + _player.position.x / cs * cell;
            float py = rect.yMax - _player.position.z / cs * cell;
            Vector3 f3 = _cam.forward; f3.y = 0f;
            float yaw = Mathf.Atan2(f3.x, f3.z) * Mathf.Rad2Deg;
            _north.fontSize = Mathf.RoundToInt(Mathf.Max(18f, cell * 1.6f));
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(yaw, new Vector2(px, py));
            var prev = GUI.color;
            GUI.color = PlayerC;
            GUI.Label(new Rect(px - 20f, py - 20f, 40f, 40f), "▲", _north);
            GUI.color = prev;
            GUI.matrix = keep;

            int level = Mathf.Clamp(Missions.CurrentLevel, 0, _builder.Levels.Count - 1);
            _north.fontSize = Mathf.RoundToInt(26 * k);
            GUI.Label(new Rect(0f, rect.y - 60f * k, Screen.width, 40f * k),
                      $"Nivel {level + 1}: {LevelNames.Get(_builder.Levels[level].Zone)}", _north);
            _north.fontSize = Mathf.RoundToInt(16 * k);
            GUI.Label(new Rect(0f, rect.y - 26f * k, Screen.width, 24f * k), "N", _north);
            GUI.Label(new Rect(0f, rect.yMax + 8f * k, Screen.width, 30f * k), "Solo ves lo que ya recorriste.   M para cerrar", _north);
        }
    }
}
