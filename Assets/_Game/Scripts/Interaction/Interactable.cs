using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Base for anything the player can use with the interact key (E): hatches,
    /// alchemical dials, notes. <see cref="PlayerInteractor"/> finds the one under
    /// the crosshair (via its collider or a child collider) and shows
    /// <see cref="Prompt"/> as the contextual icon the GDD asks for.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>Short verb phrase shown after "[E]".</summary>
        public virtual string Prompt => "Interactuar";

        /// <summary>False hides the prompt and ignores the key.</summary>
        public virtual bool CanInteract => true;

        public abstract void Interact(PlayerInteractor who);
    }
}
