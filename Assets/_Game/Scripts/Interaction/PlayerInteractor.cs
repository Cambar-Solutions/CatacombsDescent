using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Looks along the player camera for an <see cref="Interactable"/> within
    /// <see cref="reach"/>, draws the contextual prompt, and calls Interact on E.
    /// Lives on the Player; inert unless the game is Playing and no journal page
    /// is open.
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public float reach = 2.8f;
        public float aimRadius = 0.2f;
        public KeyCode interactKey = KeyCode.E;

        Camera _cam;
        Interactable _focus;
        GUIStyle _style;

        /// <summary>The interactable under the crosshair this frame, or null.</summary>
        public Interactable Focus => _focus;

        void Update()
        {
            _focus = null;
            if (!GameManager.IsPlaying || Journal.IsOpen) return;

            if (_cam == null) _cam = GetComponentInChildren<Camera>();
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            var t = _cam.transform;
            var ray = new Ray(t.position, t.forward);
            if (Physics.SphereCast(ray, aimRadius, out var hit, reach, ~0, QueryTriggerInteraction.Collide)
                || Physics.Raycast(ray, out hit, reach, ~0, QueryTriggerInteraction.Collide))
            {
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null && it.isActiveAndEnabled && it.CanInteract) _focus = it;
            }

            if (_focus != null && Input.GetKeyDown(interactKey))
                _focus.Interact(this);
        }

        void OnGUI()
        {
            if (_focus == null || !GameManager.IsPlaying || Journal.IsOpen) return;
            if (_style == null)
            {
                _style = new GUIStyle { fontSize = 20, alignment = TextAnchor.MiddleCenter };
                _style.normal.textColor = new Color(0.86f, 0.74f, 0.42f, 0.95f);
            }

            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            // Small dot in the centre so the player knows what is targeted.
            GUI.Label(new Rect(cx - 10f, cy - 14f, 20f, 20f), "•", _style);
            GUI.Label(new Rect(cx - 300f, cy + 40f, 600f, 30f), "[E] " + _focus.Prompt, _style);
        }
    }
}
