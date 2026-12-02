using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>A floating fragment of the past (phase 1). E recalls it.</summary>
    public sealed class MemoryShard : Interactable
    {
        public ReflectionBoss boss;
        public int order;
        [TextArea] public string memory;
        public bool Recalled { get; private set; }
        Light _light;

        public override string Prompt => "Recordar";
        public override bool CanInteract => !Recalled;
        public override void Interact(PlayerInteractor who) => boss.Recall(this);

        public void SetRecalled(bool on)
        {
            Recalled = on;
            if (_light != null) _light.color = on ? new Color(1f, 0.8f, 0.4f) : new Color(0.6f, 0.7f, 1f);
        }

        void Update() => transform.Rotate(15f * Time.deltaTime, 35f * Time.deltaTime, 0f, Space.Self);

        public static MemoryShard Create(Transform parent, Vector3 localPos, ReflectionBoss boss, int order, string memory, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "MemoryShard_" + order;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos + Vector3.up * 1.3f;
            go.transform.localScale = new Vector3(0.25f, 0.45f, 0.05f);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.type = LightType.Point; l.range = 3f; l.intensity = 1.2f; l.shadows = LightShadows.None;

            var s = go.AddComponent<MemoryShard>();
            s.boss = boss; s.order = order; s.memory = memory; s._light = l;
            s.SetRecalled(false);
            return s;
        }
    }
}
