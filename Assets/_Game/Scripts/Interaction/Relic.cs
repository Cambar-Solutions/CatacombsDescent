using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// A relic in a secret dead end guarded by Los Colgados (GDD §10, §12, §18):
    /// a fragment of the protagonist's past. Taking it adds the memory to the
    /// <see cref="Journal"/> and refills the lamp, the reward for the risk.
    /// </summary>
    public sealed class Relic : Interactable
    {
        public string title;
        [TextArea] public string body;
        [Range(0f, 1f)] public float oilRefill = 1f;

        public override string Prompt => "Tomar reliquia";

        void Update() => transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);

        public override void Interact(PlayerInteractor who)
        {
            var lamp = FindAnyObjectByType<OilLamp>();
            if (lamp != null) lamp.AddOil(oilRefill);
            Journal.Instance.Add(new NoteData("Reliquia: " + title, body));
            Destroy(gameObject);
        }

        public static Relic Create(Transform parent, Vector3 localPos, NoteData data, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Relic";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos + Vector3.up * 0.9f;
            go.transform.localScale = Vector3.one * 0.22f;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var light = new GameObject("RelicGlow").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.range = 2.5f;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.82f, 0.45f);
            light.shadows = LightShadows.None;

            var relic = go.AddComponent<Relic>();
            relic.title = data.Title;
            relic.body = data.Body;
            return relic;
        }
    }
}
