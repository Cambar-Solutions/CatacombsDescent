using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>Builds unlit 3D text (inscriptions, dial labels) with the built-in font.</summary>
    public static class WorldText
    {
        static Font _font;

        public static TextMesh Create(Transform parent, string text, Vector3 localPos, Quaternion localRot,
                                      float size, Color color)
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            if (_font != null) go.GetComponent<MeshRenderer>().sharedMaterial = _font.material;
            return tm;
        }
    }
}
