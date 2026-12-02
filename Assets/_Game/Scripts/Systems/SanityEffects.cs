using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CatacombsDescent
{
    /// <summary>
    /// The GDD's "invisible" sanity meter (§5, §15, §16): no bar, the screen
    /// itself degrades as sanity drops. A global URP Volume drives vignette,
    /// chromatic aberration, film grain, a breathing lens distortion and
    /// desaturation from <see cref="SanitySystem.Sanity"/>. Effects start once
    /// sanity falls below <see cref="onsetSanity"/> and peak at 0.
    ///
    /// The profile comes from Resources/SanityVolumeProfile (so URP keeps the
    /// post-processing shaders in builds); a runtime profile is the fallback.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed class SanityEffects : MonoBehaviour
    {
        [Range(0f, 1f)] public float onsetSanity = 0.75f;
        public float maxVignette = 0.6f;
        public float maxChromatic = 1f;
        public float maxGrain = 0.85f;
        public float maxDistortion = 0.35f;
        public float minSaturation = -70f;
        [Tooltip("Vignette even at full sanity: the dark always presses in a little.")]
        public float baseVignette = 0.22f;

        SanitySystem _sanity;
        Volume _volume;
        Vignette _vignette;
        ChromaticAberration _chromatic;
        FilmGrain _grain;
        LensDistortion _lens;
        ColorAdjustments _color;
        float _shown = 1f;

        /// <summary>0 = calm, 1 = sanity gone. Exposed for tests and other effects.</summary>
        public float Intensity { get; private set; }

        /// <summary>0..1 fear from nearby threats (TensionFx); the screen closes in like low sanity.</summary>
        public static float Tension;

        void Start()
        {
            _sanity = FindAnyObjectByType<SanitySystem>();
            EnablePostOnCamera();

            var go = new GameObject("SanityVolume");
            go.transform.SetParent(transform, false);
            go.layer = 0; // Default: in the camera's default volumeLayerMask
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;

            var asset = Resources.Load<VolumeProfile>("SanityVolumeProfile");
            if (asset != null) _volume.sharedProfile = asset;
            else _volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var profile = _volume.profile; // instance: runtime edits never touch the asset

            _vignette = Get<Vignette>(profile);
            _chromatic = Get<ChromaticAberration>(profile);
            _grain = Get<FilmGrain>(profile);
            _lens = Get<LensDistortion>(profile);
            _color = Get<ColorAdjustments>(profile);

            _vignette.color.Override(new Color(0.08f, 0f, 0f));
            _vignette.smoothness.Override(0.45f);
            _grain.type.Override(FilmGrainLookup.Large01);
            Apply(0f);
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent
            => p.TryGet<T>(out var c) ? c : p.Add<T>(true);

        static void EnablePostOnCamera()
        {
            var cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }

        void Update()
        {
            if (_sanity == null) _sanity = FindAnyObjectByType<SanitySystem>();
            float s = _sanity != null ? _sanity.Sanity : 1f;
            // Smooth so sanity ticks don't flicker the screen.
            _shown = Mathf.MoveTowards(_shown, s, Time.unscaledDeltaTime * 0.5f);
            Apply(Mathf.Max(Mathf.Clamp01(1f - _shown / Mathf.Max(0.01f, onsetSanity)), Tension * 0.7f));
        }

        void Apply(float k)
        {
            Intensity = k;
            if (_vignette == null) return;
            float k2 = k * k; // gentle at first, brutal near the end
            // Slow "heartbeat" pulse that speeds up as sanity drops.
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(1.2f, 4.5f, k));

            _vignette.intensity.Override(Mathf.Lerp(baseVignette, maxVignette, k) + 0.06f * k * pulse);
            _chromatic.intensity.Override(maxChromatic * k2);
            _grain.intensity.Override(Mathf.Lerp(0.12f, maxGrain, k));
            _lens.intensity.Override(-maxDistortion * k2 * (0.6f + 0.4f * pulse));
            _color.saturation.Override(minSaturation * k);
            _color.postExposure.Override(-0.6f * k2);
        }
    }
}
