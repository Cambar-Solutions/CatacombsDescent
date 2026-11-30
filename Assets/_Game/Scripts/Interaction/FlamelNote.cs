using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>A parchment lying in the tunnels. E reads it into the <see cref="Journal"/>.</summary>
    public sealed class FlamelNote : Interactable
    {
        public string title;
        [TextArea] public string body;

        public override string Prompt => "Leer nota";

        public override void Interact(PlayerInteractor who)
        {
            Journal.Instance.Add(new NoteData(title, body));
            Destroy(gameObject);
        }

        /// <summary>Spawn a parchment with a faint warm glow so it can be found in the dark.</summary>
        public static FlamelNote Create(Transform parent, Vector3 localPos, NoteData data, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "FlamelNote";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(0.32f, 0.03f, 0.42f);
            go.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var lightGo = new GameObject("NoteGlow");
            lightGo.transform.SetParent(go.transform.parent, false);
            lightGo.transform.localPosition = localPos + Vector3.up * 0.35f;
            lightGo.transform.SetParent(go.transform, true);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 2.2f;
            l.intensity = 0.7f;
            l.color = new Color(1f, 0.75f, 0.45f);
            l.shadows = LightShadows.None;

            var note = go.AddComponent<FlamelNote>();
            note.title = data.Title;
            note.body = data.Body;
            return note;
        }
    }
}
