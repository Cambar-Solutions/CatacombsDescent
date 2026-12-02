using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// One of the four vessels on the stone table beside the <see cref="Athanor"/>.
    /// It stays empty until its ingredient is found in the labyrinth; then E
    /// throws it into the fire. A burst refills every vessel (nothing is lost).
    /// </summary>
    public sealed class AthanorVessel : Interactable
    {
        public Athanor athanor;
        public int stage;

        public bool Filled { get; private set; }
        public bool Poured { get; private set; }

        GameObject _content;

        Athanor.Stage Data => Athanor.Stages[stage];

        public override string Prompt => $"Echar {Data.ingredient.ToLower()} al atanor";
        public override bool CanInteract => Filled && !Poured && athanor != null && athanor.CanPour;

        public override void Interact(PlayerInteractor who) => athanor.Pour(this);

        public void SetFilled(bool on) { Filled = on; Refresh(); }
        public void SetPoured(bool on) { Poured = on; Refresh(); }

        void Refresh() { if (_content != null) _content.SetActive(Filled && !Poured); }

        public static AthanorVessel Create(Transform parent, Vector3 localPos, Athanor athanor, int stage, Material fallback)
        {
            var root = new GameObject("Vessel_" + Athanor.Stages[stage].stageName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            var potPrefab = Resources.Load<GameObject>("Props/ceramic_pot");
            if (potPrefab != null)
            {
                var pot = Object.Instantiate(potPrefab, root.transform, false);
                pot.name = "Pot";
            }
            else RenderUtil.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.22f, 0.12f, 0.22f), fallback);
            // A collider the interact ray can hit, pot model or not.
            var hit = root.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, 0.15f, 0f);
            hit.size = new Vector3(0.3f, 0.3f, 0.3f);

            // The ingredient heaped on the lid, in the colour of its stage (visible from afar).
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var c = Athanor.Stages[stage].color;
            mat.SetColor("_BaseColor", stage == 0 ? new Color(0.05f, 0.045f, 0.045f) : c);
            var content = RenderUtil.Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.14f, 0.06f, 0.14f), mat).gameObject;
            RenderUtil.Glow(content.transform, new Vector3(0f, 2f, 0f), c, 1.2f, 0.6f);

            var vessel = root.AddComponent<AthanorVessel>();
            vessel.athanor = athanor;
            vessel.stage = stage;
            vessel._content = content;
            vessel.Refresh();
            return vessel;
        }
    }
}
