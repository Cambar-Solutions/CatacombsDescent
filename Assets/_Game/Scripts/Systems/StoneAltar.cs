using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>The Philosopher's Stone on its altar (phase 3). E accepts the guilt.</summary>
    public sealed class StoneAltar : Interactable
    {
        public ReflectionBoss boss;
        public override string Prompt => "Tomar la Piedra Filosofal y aceptar";
        public override bool CanInteract => boss != null && boss.CurrentPhase == ReflectionBoss.Phase.Acceptance;
        public override void Interact(PlayerInteractor who) => boss.Accept();

        public static StoneAltar Create(Transform parent, Vector3 localPos, ReflectionBoss boss, Material stoneMat, Material glowMat)
        {
            var root = new GameObject("StoneAltar");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.2f), stoneMat, keepCollider: true);
            RenderUtil.Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 1.2f, 0f), Vector3.one * 0.3f, glowMat, keepCollider: true);
            var l = new GameObject("StoneGlow").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            l.type = LightType.Point; l.range = 6f; l.intensity = 2f; l.color = new Color(1f, 0.25f, 0.15f); l.shadows = LightShadows.None;
            var a = root.AddComponent<StoneAltar>();
            a.boss = boss;
            return a;
        }
    }
}
