using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Minimal on-screen HUD for the oil lamp — a small fuel bar in the corner.
    /// Uses IMGUI so it needs no Canvas setup. Diegetic-lite, matches the GDD's
    /// "subtle light indicator, no explicit bars" intent without extra art.
    /// </summary>
    public sealed class LampHud : MonoBehaviour
    {
        public OilLamp lamp;

        Texture2D _bg, _fill, _fillLow;

        void Awake()
        {
            if (lamp == null) lamp = FindObjectOfType<OilLamp>();
            _bg = Solid(new Color(0f, 0f, 0f, 0.65f));
            _fill = Solid(new Color(1f, 0.62f, 0.22f, 0.95f));
            _fillLow = Solid(new Color(0.95f, 0.25f, 0.12f, 0.95f)); // red when low
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            if (lamp == null) return;

            float w = 240f, h = 20f, pad = 20f;
            float x = pad, y = Screen.height - h - pad;
            float o = Mathf.Clamp01(lamp.Oil);
            bool low = !lamp.infiniteOil && o <= lamp.lowOilThreshold;

            // Frame + background track.
            GUI.DrawTexture(new Rect(x - 3, y - 3, w + 6, h + 6), _bg);
            // Fill (red when low on oil).
            GUI.DrawTexture(new Rect(x, y, w * o, h), low ? _fillLow : _fill);

            var style = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            style.normal.textColor = low ? new Color(1f, 0.5f, 0.4f) : new Color(0.95f, 0.9f, 0.75f);
            string label = lamp.infiniteOil
                ? "ACEITE  \u221E (infinito)"
                : (low ? $"ACEITE  {Mathf.RoundToInt(o * 100)}%  \u2014 BUSCA MAS!" : $"ACEITE  {Mathf.RoundToInt(o * 100)}%");
            GUI.Label(new Rect(x, y - 22f, 320f, 20f), label, style);
        }
    }
}
