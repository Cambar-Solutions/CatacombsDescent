using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>A mirror of black water standing upright (phase 2). E confesses.</summary>
    public sealed class ConfessionMirror : Interactable
    {
        public ReflectionBoss boss;
        [TextArea] public string confession;
        public bool Used { get; private set; }
        Light _light;

        public override string Prompt => "Mirarte en el espejo y confesar";
        public override bool CanInteract => !Used;
        public override void Interact(PlayerInteractor who) => boss.Confess(this);

        public void MarkUsed()
        {
            Used = true;
            if (_light != null) _light.enabled = false;
        }

        public static ConfessionMirror Create(Transform parent, Vector3 localPos, ReflectionBoss boss, string confession, Material frameMat)
        {
            var root = new GameObject("ConfessionMirror");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(1.1f, 2.0f, 0.12f), frameMat, keepCollider: true);
            var l = new GameObject("Shimmer").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0f, 1.3f, 0.6f);
            l.type = LightType.Point; l.range = 3.5f; l.intensity = 1.4f; l.color = new Color(0.5f, 0.7f, 1f); l.shadows = LightShadows.None;

            var m = root.AddComponent<ConfessionMirror>();
            m.boss = boss; m.confession = confession; m._light = l;
            return m;
        }
    }
}
