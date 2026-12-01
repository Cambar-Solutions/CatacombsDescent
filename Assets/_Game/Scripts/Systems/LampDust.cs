using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Dust drifting in the lamp beam (GDD §22: "la luz es el recurso"). An
    /// additive particle cloud follows the camera; its brightness follows the
    /// lamp, so with the flame out the air goes dark too.
    /// </summary>
    public sealed class LampDust : MonoBehaviour
    {
        public int maxParticles = 260;
        [Range(0f, 1f)] public float maxAlpha = 0.16f;

        ParticleSystemRenderer _renderer;
        Light _lamp;
        float _lampMax = 1f;
        MaterialPropertyBlock _mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        void Start()
        {
            var mat = Resources.Load<Material>("Mat_Dust");
            if (mat == null) { enabled = false; return; }

            var cam = GetComponentInChildren<Camera>();
            var lampComp = GetComponentInChildren<OilLamp>();
            _lamp = lampComp != null ? lampComp.GetComponent<Light>() : null;
            if (lampComp != null) _lampMax = Mathf.Max(0.01f, lampComp.maxIntensity);

            var go = new GameObject("LampDust");
            go.transform.SetParent(cam != null ? cam.transform : transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 3f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // motes stay put as you walk
            main.startColor = Color.white;

            var emission = ps.emission;
            emission.rateOverTime = maxParticles / 7f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(5f, 3f, 6f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.3f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;

            _renderer = go.GetComponent<ParticleSystemRenderer>();
            _renderer.sharedMaterial = mat;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _mpb = new MaterialPropertyBlock();
            ps.Play();
        }

        void LateUpdate()
        {
            if (_renderer == null) return;
            float k = _lamp != null && _lamp.enabled ? Mathf.Clamp01(_lamp.intensity / _lampMax) : 0f;
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetTexture(BaseMap, RenderUtil.SoftDot());
            _mpb.SetColor(BaseColor, new Color(1f, 0.9f, 0.75f, maxAlpha * k));
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
