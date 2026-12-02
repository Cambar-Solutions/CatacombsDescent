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

        /// <summary>
        /// A primitive child piece (bar, pedestal, limb...). The collider is removed
        /// unless <paramref name="keepCollider"/>, and it casts no shadow.
        /// </summary>
        public static Transform Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale,
                                     Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mat != null) mr.sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>A small unshadowed point light (glows on items, flames).</summary>
        public static Light Glow(Transform parent, Vector3 localPos, Color color, float range, float intensity)
        {
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = localPos;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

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
