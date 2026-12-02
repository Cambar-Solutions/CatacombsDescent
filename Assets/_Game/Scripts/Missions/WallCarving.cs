using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// An alchemical symbol carved into a wall of the Flamel labyrinth. Examining
    /// it (E) lights the matching slot on the ceiling above the dials.
    /// </summary>
    public sealed class WallCarving : Interactable
    {
        public AlchemyPuzzle puzzle;
        public int slot;
        public LevelMissions missions;
        public Objective objective;
        bool _read;
        TextMesh _text;

        public override string Prompt => _read ? "Símbolo ya anotado" : "Examinar el grabado";
        public override bool CanInteract => !_read;

        public override void Interact(PlayerInteractor who)
        {
            _read = true;
            string sym = puzzle != null ? puzzle.CeilingSymbol(slot) : "?";
            if (_text != null) { _text.text = $"{Roman(slot + 1)}\n{sym}"; _text.color = new Color(0.95f, 0.8f, 0.45f, 1f); }
            puzzle?.Reveal(slot);
            HudMessage.Show($"Grabado {Roman(slot + 1)}: {sym}. Arriba, sobre los discos, un símbolo se ilumina.", 4.5f);
            missions?.Progress(objective);
        }

        static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", _ => n.ToString() };

        public static WallCarving Create(Transform parent, Vector3 cellCentre, Vector3 towardWall, float cellSize,
                                         AlchemyPuzzle puzzle, int slot, LevelMissions missions, Objective objective)
        {
            var root = new GameObject("WallCarving_" + slot);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = cellCentre + towardWall * (cellSize * 0.47f) + Vector3.up * 1.4f;
            root.transform.localRotation = Quaternion.LookRotation(towardWall, Vector3.up);

            var c = root.AddComponent<WallCarving>();
            c.puzzle = puzzle; c.slot = slot; c.missions = missions; c.objective = objective;
            // Faint, unreadable until examined: the player must get close with the lamp.
            c._text = WorldText.Create(root.transform, $"{Roman(slot + 1)}\n◯", Vector3.zero, Quaternion.identity, 0.03f,
                                       new Color(0.55f, 0.5f, 0.4f, 0.7f));
            var box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.8f, 0.8f, 0.2f);
            RenderUtil.Glow(root.transform, new Vector3(0f, 0f, -0.4f), new Color(1f, 0.8f, 0.5f), 1.4f, 0.35f);
            return c;
        }
    }
}
