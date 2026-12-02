using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// A mission collectible lying in the labyrinth (map fragment, key, Benji's
    /// camera). E picks it up: it goes to the diary's Objects tab and advances its
    /// objective. A faint glow keeps it findable in the dark.
    /// </summary>
    public sealed class MissionItem : Interactable
    {
        public string itemName;
        [TextArea] public string pickupText;
        public LevelMissions missions;
        public Objective objective;

        /// <summary>Raised after pickup (e.g. Benji's camera starts the cave-in).</summary>
        public event System.Action<MissionItem> PickedUp;

        public override string Prompt => "Tomar: " + itemName;

        public override void Interact(PlayerInteractor who)
        {
            Journal.Instance.AddItem(itemName);
            if (!string.IsNullOrEmpty(pickupText)) HudMessage.Show(pickupText, 4f);
            missions?.Progress(objective);
            PickedUp?.Invoke(this);
            Destroy(gameObject);
        }

        void Update() => transform.Rotate(0f, 25f * Time.deltaTime, 0f, Space.World);

        public enum Look { MapFragment, Key, Camera, Ingredient }

        public static MissionItem Create(Transform parent, Vector3 localPos, Look look, string name,
                                         LevelMissions missions, Objective objective, Materials m, Color? tint = null)
        {
            var root = new GameObject("MissionItem_" + look);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            Color glow;
            switch (look)
            {
                case Look.MapFragment:
                    // Torn, folded parchment.
                    RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.34f, 0.015f, 0.26f), m.paper, keepCollider: true)
                        .localRotation = Quaternion.Euler(0f, 0f, 6f);
                    RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0.1f, 0.1f, 0.02f), new Vector3(0.18f, 0.015f, 0.22f), m.paper)
                        .localRotation = Quaternion.Euler(0f, 35f, 18f);
                    glow = new Color(1f, 0.78f, 0.45f);
                    break;
                case Look.Key:
                    // Old iron key: ring, shaft and bit.
                    RenderUtil.Part(PrimitiveType.Cylinder, root.transform, new Vector3(-0.1f, 0.1f, 0f), new Vector3(0.09f, 0.01f, 0.09f), m.iron, keepCollider: true);
                    RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0.04f, 0.1f, 0f), new Vector3(0.2f, 0.02f, 0.025f), m.iron);
                    RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0.12f, 0.1f, 0.03f), new Vector3(0.04f, 0.02f, 0.05f), m.iron);
                    glow = new Color(1f, 0.85f, 0.5f);
                    break;
                case Look.Ingredient:
                    // A stoppered alchemist's flask, its contents showing through the glass.
                    var c = tint ?? Color.white;
                    var fill = new Material(m.paper) { name = "Ingredient" };
                    fill.SetColor("_BaseColor", c.b > c.r && c.g < 0.5f ? new Color(0.05f, 0.045f, 0.045f) : c); // Nigredo: black, violet glow
                    RenderUtil.Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.16f, 0.16f, 0.16f), fill, keepCollider: true);
                    RenderUtil.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.21f, 0f), new Vector3(0.05f, 0.05f, 0.05f), fill);
                    RenderUtil.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.27f, 0f), new Vector3(0.06f, 0.02f, 0.06f), m.dark);
                    glow = c;
                    break;
                default:
                    // Benji's camcorder, its red REC light still blinking.
                    RenderUtil.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.09f, 0f), new Vector3(0.22f, 0.12f, 0.12f), m.dark, keepCollider: true);
                    RenderUtil.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0.14f, 0.09f, 0f), new Vector3(0.07f, 0.04f, 0.07f), m.dark)
                        .localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var rec = RenderUtil.Glow(root.transform, new Vector3(-0.05f, 0.17f, 0f), new Color(1f, 0.1f, 0.05f), 1.2f, 1.5f);
                    rec.gameObject.AddComponent<BlinkLight>();
                    glow = new Color(0.9f, 0.85f, 0.8f);
                    break;
            }
            RenderUtil.Glow(root.transform, new Vector3(0f, 0.5f, 0f), glow, 2.2f, 0.8f);

            var item = root.AddComponent<MissionItem>();
            item.itemName = name;
            item.missions = missions;
            item.objective = objective;
            return item;
        }

        /// <summary>Materials the mission props are built from.</summary>
        public struct Materials
        {
            public Material paper, iron, dark;
        }
    }
}
