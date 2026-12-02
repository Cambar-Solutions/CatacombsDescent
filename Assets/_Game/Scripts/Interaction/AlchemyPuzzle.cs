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
    /// The ceiling symbols stay dark until the matching carvings are found in the
    /// labyrinth (<see cref="Reveal"/>); solving raises <see cref="SolvedEvent"/>.
    /// </summary>
    public sealed class AlchemyPuzzle : MonoBehaviour
    {
        public static readonly string[] Symbols = { "SOL", "LUNA", "MERCURIO", "AZUFRE", "SAL" };

        public bool Solved { get; private set; }
        public event System.Action SolvedEvent;

        readonly List<SymbolDial> _dials = new List<SymbolDial>();
        readonly List<TextMesh> _ceilingText = new List<TextMesh>();
        int[] _ceiling;

        /// <summary>Symbol name shown on ceiling slot <paramref name="k"/> (what a wall carving reveals).</summary>
        public string CeilingSymbol(int k) => Symbols[_ceiling[k]];

        /// <summary>Light up ceiling slot <paramref name="k"/>.</summary>
        public void Reveal(int k)
        {
            if (k < 0 || k >= _ceilingText.Count) return;
            _ceilingText[k].text = CeilingSymbol(k);
            _ceilingText[k].color = new Color(0.86f, 0.74f, 0.42f, 0.95f);
        }

        /// <summary>Index of the symbol each dial must show.</summary>
        public int TargetFor(int dial) => _ceiling[_ceiling.Length - 1 - dial];

        public void OnDialChanged()
        {
            if (Solved) return;
            for (int i = 0; i < _dials.Count; i++)
                if (_dials[i].value != TargetFor(i)) return;

            Solved = true;
            foreach (var d in _dials) d.Lock();
            HudMessage.Show("Arriba y abajo se reflejan. Bajo la trampilla algo cede con un crujido.", 6f);
            SolvedEvent?.Invoke();
        }

        /// <summary>
        /// Build the puzzle in front of the level exit. Returns null if there is no
        /// row of four free cells nearby.
        /// </summary>
        public static AlchemyPuzzle Create(CatacombsBuilder builder, CatacombsBuilder.LevelRef level, int seed)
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
                Debug.LogWarning("[AlchemyPuzzle] No room for the dials.");
                return null;
            }

            float cs = builder.cellSize;
            var root = new GameObject("AlchemyPuzzle");
            root.transform.SetParent(level.Go.transform, false);
            var puzzle = root.AddComponent<AlchemyPuzzle>();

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

            // Readable from below by someone facing +Z (north).
            var ceilingRot = Quaternion.LookRotation(Vector3.up, Vector3.back);

            for (int k = 0; k < n; k++)
            {
                var cell = new Vector2Int(startX + k, rowY);
                level.Protected.Add(cell);
                var local = new Vector3((cell.x + 0.5f) * cs, 0f, (cell.y + 0.5f) * cs);

                // Dark until revealed: only a worn '?' where the symbol should be.
                puzzle._ceilingText.Add(WorldText.Create(root.transform, "?",
                                 local + Vector3.up * (level.Ceil - 0.2f), ceilingRot, 0.035f, new Color(0.4f, 0.36f, 0.3f, 0.6f)));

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

}
