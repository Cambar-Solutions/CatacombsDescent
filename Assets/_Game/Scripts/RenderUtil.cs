using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>Shared rendering helpers for materials built at runtime.</summary>
    public static class RenderUtil
    {
        /// <summary>
        /// A new URP Unlit material with alpha blending. Cloned from
        /// Resources/Mat_UnlitTransparent (made by the scene generator) so the
        /// transparent shader variant is kept in builds; falls back to setting
        /// it up by hand in the editor.
        /// </summary>
        public static Material TransparentUnlit()
        {
            var template = Resources.Load<Material>("Mat_UnlitTransparent");
            if (template != null) return new Material(template);

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader);
            MakeTransparent(m);
            return m;
        }

        /// <summary>URP surface = transparent, alpha blend, no depth write.</summary>
        public static void MakeTransparent(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); // without it URP forces alpha = 1
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static Texture2D _softDot;

        /// <summary>A round, soft-edged white dot (for dust and flame particles).</summary>
        public static Texture2D SoftDot()
        {
            if (_softDot != null) return _softDot;
            const int s = 32;
            _softDot = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                _softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            _softDot.Apply();
            return _softDot;
        }
    }
}
