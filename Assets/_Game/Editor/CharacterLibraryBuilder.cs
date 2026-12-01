#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Wires the imported Asset Store characters into the game:
    ///  - converts the Female Zombie's Built-in materials to URP Lit,
    ///  - builds one Humanoid AnimatorController from the zombie animation pack,
    ///  - writes Resources/Store/CharacterLibrary.asset for runtime lookup.
    /// Missing packages are skipped (the game falls back to primitives).
    ///   tools\unity.ps1 method -Method CatacombsDescent.EditorTools.CharacterLibraryBuilder.Build
    /// </summary>
    public static class CharacterLibraryBuilder
    {
        const string OutDir = "Assets/_Game/Resources/Store";
        const string MalePrefab = "Assets/ZombieMale_AAB/Prefabs/URP/ZombieMale_AAB_URP.prefab";
        const string FemalePrefab = "Assets/Female Zombie/Prefabs/Female Zombie.prefab";
        const string FemaleMaterials = "Assets/Female Zombie/Art/Materials";
        const string AnimDir = "Assets/Kevin Iglesias/Zombie Animations/Animations";

        [MenuItem("Catacombs/Build Character Library")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(OutDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources")) AssetDatabase.CreateFolder("Assets/_Game", "Resources");
                AssetDatabase.CreateFolder("Assets/_Game/Resources", "Store");
            }

            ConvertToUrp(FemaleMaterials);

            var lib = ScriptableObject.CreateInstance<CharacterLibrary>();
            lib.maleZombie = AssetDatabase.LoadAssetAtPath<GameObject>(MalePrefab);
            lib.femaleZombie = AssetDatabase.LoadAssetAtPath<GameObject>(FemalePrefab);
            lib.zombieAnimator = BuildController();

            string path = $"{OutDir}/CharacterLibrary.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(lib, path);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CharacterLibrary] male={(lib.maleZombie ? "ok" : "missing")} female={(lib.femaleZombie ? "ok" : "missing")} animator={(lib.zombieAnimator ? "ok" : "missing")}");
        }

        static AnimatorController BuildController()
        {
            var clips = new (string state, string file, bool loop)[]
            {
                (ZombieAnimDriver.Idle, "Zombie@Idle01", true),
                (ZombieAnimDriver.Walk, "Zombie@Walk01", true),
                (ZombieAnimDriver.Twitch, "Zombie@Idle01_Action01", false),
                (ZombieAnimDriver.Attack, "Zombie@Attack01", false),
            };
            if (!File.Exists($"{AnimDir}/{clips[0].file}.fbx")) return null;

            string path = $"{OutDir}/ZombieAnimator.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var (state, file, loop) in clips)
            {
                // The FBX may hold an extra root-motion copy ("[RM]"); take the in-place clip.
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{AnimDir}/{file}.fbx").OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__") && !c.name.Contains("[RM]"));
                if (clip == null) { Debug.LogWarning("[CharacterLibrary] missing clip " + file); continue; }
                var s = sm.AddState(state);
                s.motion = clip;
                if (!loop)
                {
                    // One-shots return to Idle on their own.
                    var t = s.AddTransition(sm.states.First(x => x.state.name == ZombieAnimDriver.Idle).state);
                    t.hasExitTime = true;
                    t.exitTime = 0.95f;
                    t.duration = 0.2f;
                }
                if (state == ZombieAnimDriver.Idle) sm.defaultState = s;
            }
            return ctrl;
        }

        /// <summary>Built-in Standard → URP Lit, keeping albedo, normal, metallic and colour.</summary>
        static void ConvertToUrp(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || mat.shader == lit) continue;
                var albedo = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                var normal = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                var metal = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                var color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.3f;

                mat.shader = lit;
                if (albedo) mat.SetTexture("_BaseMap", albedo);
                mat.SetColor("_BaseColor", color);
                if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
                if (metal) { mat.SetTexture("_MetallicGlossMap", metal); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                mat.SetFloat("_Smoothness", gloss);
                EditorUtility.SetDirty(mat);
            }
        }
    }
}
#endif
