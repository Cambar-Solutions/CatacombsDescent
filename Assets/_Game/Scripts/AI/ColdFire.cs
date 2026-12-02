using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>El Ardiente's cold blue fire: additive flames over its skin plus a weak cold light.</summary>
    public static class ColdFire
    {
        public static void Attach(GameObject model)
        {
            var mat = Resources.Load<Material>("Mat_Dust");
            SkinnedMeshRenderer biggest = null;
            foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (biggest == null || s.bounds.size.sqrMagnitude > biggest.bounds.size.sqrMagnitude) biggest = s;
            if (mat == null || biggest == null) return;

            var go = new GameObject("ColdFire");
            go.transform.SetParent(model.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.3f, 0.55f, 1f), new Color(0.6f, 0.85f, 1f));
            main.gravityModifier = -0.25f; // flames rise
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var em = ps.emission;
            em.rateOverTime = 260f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = biggest;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            var mpb = new MaterialPropertyBlock();
            mpb.SetTexture("_BaseMap", RenderUtil.SoftDot());
            mpb.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.9f)); // flames, brighter than dust
            r.SetPropertyBlock(mpb);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();

            // You see it coming in the dark before it sees you.
            RenderUtil.Glow(model.transform, new Vector3(0f, 1.2f, 0f), new Color(0.35f, 0.55f, 1f), 4.5f, 1.1f);
        }
    }
}
