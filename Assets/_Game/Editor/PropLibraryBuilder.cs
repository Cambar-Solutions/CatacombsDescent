#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Turns the Poly Haven CC0 models in <c>Assets/_Game/Models/&lt;name&gt;</c> into
    /// ready prefabs in <c>Resources/Props/&lt;name&gt;.prefab</c> with URP Lit
    /// materials, scaled to a real-world height. <see cref="PropScatterer"/>
    /// loads them at runtime and falls back to primitives when one is missing.
    /// Runs as part of scene generation (<c>tools\unity.ps1 scene</c>).
    /// </summary>
    public static class PropLibraryBuilder
    {
        const string ModelRoot = "Assets/_Game/Models";
        const string OutDir = "Assets/_Game/Resources/Props";

        // model folder -> target height in metres (0 keeps the model's own size)
        static readonly (string name, float height)[] Models =
        {
            ("wine_barrel_01", 0.95f),
            ("brass_candleholders", 0f),
            ("rock_07", 0.45f),
            ("wooden_crate_01", 0.6f),
            ("ceramic_pot", 0.22f),
        };

        // Materials made in this run: pieces of one model share a slot, and
        // re-creating the asset per piece left the earlier pieces pointing at nothing.
        static readonly System.Collections.Generic.Dictionary<string, Material> _made =
            new System.Collections.Generic.Dictionary<string, Material>();

        public static void Build()
        {
            _made.Clear();
            if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/_Game/Resources", "Props");
            foreach (var (name, height) in Models)
            {
                string fbx = $"{ModelRoot}/{name}/{name}.fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (model == null) { Debug.LogWarning($"[Props] falta {fbx}"); continue; }

                // Wrapper root at the origin, model centred on it with its base at y=0,
                // so callers can place, scale and spin the prefab freely.
                var root = new GameObject(name);
                var inst = (GameObject)Object.Instantiate(model, root.transform);
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = r.sharedMaterials.Select(m => MaterialFor(name, m)).ToArray();

                var b = Bounds(inst);
                if (height > 0f && b.size.y > 1e-4f)
                {
                    inst.transform.localScale *= height / b.size.y;
                    b = Bounds(inst);
                }
                inst.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
                PrefabUtility.SaveAsPrefabAsset(root, $"{OutDir}/{name}.prefab");
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Props] biblioteca de props lista");
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// URP material for one FBX slot. Poly Haven names textures
        /// <c>&lt;slot&gt;_diff_1k</c>, <c>_nor_gl_1k</c>, <c>_rough_1k</c>, <c>_metal_1k</c>.
        /// </summary>
        static Material MaterialFor(string model, Material slot)
        {
            string slotName = slot != null ? slot.name : model;
            string path = $"{OutDir}/Mat_{slotName}.mat";
            if (_made.TryGetValue(path, out var done)) return done;
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);

            string texDir = $"{ModelRoot}/{model}/textures";
            Material mat;
            if (slotName.Contains("flame"))
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Mat_" + slotName };
                mat.SetColor("_BaseColor", new Color(1f, 0.62f, 0.22f));
                AssetDatabase.CreateAsset(mat, path);
                return _made[path] = mat;
            }
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Mat_" + slotName };
            var diff = Tex(texDir, slotName, "_diff", false) ?? Tex(texDir, model, "_diff", false);
            var nor = Tex(texDir, slotName, "_nor_gl", true) ?? Tex(texDir, model, "_nor_gl", true);
            var metal = Tex(texDir, slotName, "_metal", false) ?? Tex(texDir, model, "_metal", false);
            if (diff) mat.SetTexture("_BaseMap", diff);
            if (nor) { mat.SetTexture("_BumpMap", nor); mat.EnableKeyword("_NORMALMAP"); }
            // A black environment makes true metal read as black: keep metals dull.
            mat.SetFloat("_Metallic", metal ? 0.35f : 0f);
            mat.SetFloat("_Smoothness", slotName.Contains("brass") ? 0.45f : 0.2f);
            AssetDatabase.CreateAsset(mat, path);
            return _made[path] = mat;
        }

        static Texture2D Tex(string dir, string prefix, string kind, bool normal)
        {
            if (!Directory.Exists(dir)) return null;
            string file = Directory.GetFiles(dir)
                .Select(f => f.Replace('\\', '/'))
                .FirstOrDefault(f => Path.GetFileName(f).StartsWith(prefix + kind) && !f.EndsWith(".meta"));
            if (file == null) return null;
            if (AssetImporter.GetAtPath(file) is TextureImporter imp)
            {
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool srgb = kind == "_diff";
                if (imp.textureType != type || imp.sRGBTexture != srgb)
                {
                    imp.textureType = type;
                    imp.sRGBTexture = srgb;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }
    }
}
#endif
