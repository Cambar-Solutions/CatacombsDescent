#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Creates Assets/_Game/Resources/SanityVolumeProfile.asset with the effects
    /// <see cref="SanityEffects"/> drives, all at rest. Keeping it as an asset in
    /// the build stops URP's "strip unused post-processing" from removing the
    /// shaders. Menu: Catacombs > Create Sanity Volume Profile, or CLI:
    ///   tools\unity.ps1 method -Method CatacombsDescent.EditorTools.SanityProfileAsset.Create
    /// </summary>
    public static class SanityProfileAsset
    {
        const string Dir = "Assets/_Game/Resources";
        const string Path = Dir + "/SanityVolumeProfile.asset";

        [MenuItem("Catacombs/Create Sanity Volume Profile")]
        public static void Create()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game", "Resources");

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, Path);
            }

            Add<Vignette>(profile).intensity.Override(0.22f);
            Add<ChromaticAberration>(profile).intensity.Override(0f);
            Add<FilmGrain>(profile).intensity.Override(0.12f);
            Add<LensDistortion>(profile).intensity.Override(0f);
            Add<ColorAdjustments>(profile).saturation.Override(0f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Debug.Log("[SanityProfileAsset] Wrote " + Path);
        }

        static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (p.TryGet<T>(out var existing)) return existing;
            var c = p.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p); // sub-assets, or they are lost on reload
            return c;
        }
    }
}
#endif
