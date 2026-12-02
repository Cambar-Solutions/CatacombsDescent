using System.Collections.Generic;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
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
