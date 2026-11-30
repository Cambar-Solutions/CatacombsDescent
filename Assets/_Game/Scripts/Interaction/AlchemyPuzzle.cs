using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    /// <summary>
    /// The first "As Above, So Below" puzzle (GDD §5, §9 Cámara de Flamel).
    /// Four symbols are carved on the ceiling above a row of four stone dials.
    /// The floor must reflect the ceiling like still water: the dial under the
    /// first ceiling symbol shows the last one, and so on (reversed order).
    /// Solving it unlocks the level's <see cref="DescentHatch"/>.
    /// </summary>
    public sealed class AlchemyPuzzle : MonoBehaviour
    {
        public static readonly string[] Symbols = { "SOL", "LUNA", "MERCURIO", "AZUFRE", "SAL" };

        public DescentHatch hatch;
        public bool Solved { get; private set; }

        readonly List<SymbolDial> _dials = new List<SymbolDial>();
        int[] _ceiling;

        /// <summary>Index of the symbol each dial must show.</summary>
        public int TargetFor(int dial) => _ceiling[_ceiling.Length - 1 - dial];

        public void OnDialChanged()
        {
            if (Solved) return;
            for (int i = 0; i < _dials.Count; i++)
                if (_dials[i].value != TargetFor(i)) return;

            Solved = true;
            foreach (var d in _dials) d.Lock();
            if (hatch != null) hatch.Unlock();
            HudMessage.Show("Arriba y abajo se reflejan. Bajo la trampilla algo cede con un crujido.", 6f);
        }

        /// <summary>
        /// Build the puzzle in front of the level exit. Returns null (and leaves
        /// the hatch unlocked) if there is no row of four free cells nearby.
        /// </summary>
        public static AlchemyPuzzle Create(CatacombsBuilder builder, CatacombsBuilder.LevelRef level,
                                           DescentHatch hatch, int seed)
        {
            var map = level.Result.Map;
            var exit = level.Result.Exit;
            const int n = 4;

            // Nearest horizontal row of 4 free cells around the exit (rows closest
            // to the hatch first, then starting columns closest to it).
            int rowY = int.MinValue, startX = 0;
            for (int ring = 1; ring <= 7 && rowY == int.MinValue; ring++)
            foreach (int dz in new[] { -ring, ring })
            {
                int y = exit.y + dz;
                for (int off = 0; off <= 5 && rowY == int.MinValue; off++)
                foreach (int sx in new[] { exit.x - 2 + off, exit.x - 2 - off })
                {
                    bool ok = true;
                    for (int k = 0; k < n && ok; k++)
                    {
                        var c = map.Get(sx + k, y);
                        ok = c == Cell.Floor || c == Cell.Chamber;
                    }
                    if (ok) { rowY = y; startX = sx; break; }
                }
                if (rowY != int.MinValue) break;
            }
            if (rowY == int.MinValue)
            {
                Debug.LogWarning("[AlchemyPuzzle] No room for the dials; hatch left unlocked.");
                return null;
            }

            float cs = builder.cellSize;
            var root = new GameObject("AlchemyPuzzle");
            root.transform.SetParent(level.Go.transform, false);
            var puzzle = root.AddComponent<AlchemyPuzzle>();
            puzzle.hatch = hatch;
            hatch.locked = true;
            hatch.lockedHint = "La trampilla no cede. Sobre ella, en el techo, hay símbolos grabados... y bajo ellos, cuatro discos de piedra.";

            // Seeded pick of 4 distinct ceiling symbols.
            var rng = new System.Random(seed * 31 + level.Index);
            var pool = new List<int> { 0, 1, 2, 3, 4 };
            puzzle._ceiling = new int[n];
            for (int i = 0; i < n; i++)
            {
                int j = rng.Next(pool.Count);
                puzzle._ceiling[i] = pool[j];
                pool.RemoveAt(j);
            }

            var gold = new Color(0.86f, 0.74f, 0.42f, 0.9f);
            // Readable from below by someone facing +Z (north).
            var ceilingRot = Quaternion.LookRotation(Vector3.up, Vector3.back);

            for (int k = 0; k < n; k++)
            {
                var cell = new Vector2Int(startX + k, rowY);
                level.Protected.Add(cell);
                var local = new Vector3((cell.x + 0.5f) * cs, 0f, (cell.y + 0.5f) * cs);

                WorldText.Create(root.transform, Symbols[puzzle._ceiling[k]],
                                 local + Vector3.up * (level.Ceil - 0.2f), ceilingRot, 0.035f, gold);

                var dial = SymbolDial.Create(root.transform, local, puzzle, k, builder.rockMaterial);
                // Start on a wrong symbol.
                int start = rng.Next(Symbols.Length);
                if (start == puzzle.TargetFor(k)) start = (start + 1) % Symbols.Length;
                dial.SetValue(start);
                puzzle._dials.Add(dial);
            }

            // Protect the hatch approach too, so a cave-in can't bury the puzzle.
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                level.Protected.Add(new Vector2Int(exit.x + dx, exit.y + dy));

            return puzzle;
        }
    }

    /// <summary>A rotating stone disc of the <see cref="AlchemyPuzzle"/>. E turns it to the next symbol.</summary>
    public sealed class SymbolDial : Interactable
    {
        public AlchemyPuzzle puzzle;
        public int index;
        public int value;

        TextMesh _label;
        bool _locked;
        Transform _cam;

        public override string Prompt => "Girar disco (" + AlchemyPuzzle.Symbols[value] + ")";
        public override bool CanInteract => !_locked;

        public void SetValue(int v)
        {
            value = ((v % AlchemyPuzzle.Symbols.Length) + AlchemyPuzzle.Symbols.Length) % AlchemyPuzzle.Symbols.Length;
            if (_label != null) _label.text = AlchemyPuzzle.Symbols[value];
        }

        public void Lock()
        {
            _locked = true;
            if (_label != null) _label.color = new Color(1f, 0.9f, 0.55f, 1f);
        }

        public override void Interact(PlayerInteractor who)
        {
            SetValue(value + 1);
            transform.Rotate(0f, 360f / AlchemyPuzzle.Symbols.Length, 0f, Space.Self);
            if (puzzle != null) puzzle.OnDialChanged();
        }

        void LateUpdate()
        {
            if (_label == null) return;
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            if (_cam == null) return;
            var d = _label.transform.position - _cam.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) _label.transform.rotation = Quaternion.LookRotation(d);
        }

        public static SymbolDial Create(Transform parent, Vector3 localPos, AlchemyPuzzle puzzle, int index, Material mat)
        {
            var root = new GameObject("SymbolDial_" + index);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stone.name = "Pedestal";
            stone.transform.SetParent(root.transform, false);
            stone.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            stone.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
            if (mat != null) stone.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var dial = root.AddComponent<SymbolDial>();
            dial.puzzle = puzzle;
            dial.index = index;
            // Label is not parented under the rotating root's children scale.
            dial._label = WorldText.Create(parent, "", localPos + Vector3.up * 1.15f, Quaternion.identity, 0.03f,
                                           new Color(0.88f, 0.86f, 0.80f, 0.95f));
            return dial;
        }
    }
}
