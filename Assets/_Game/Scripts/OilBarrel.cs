using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// An old barrel of lamp oil left by the quarrymen. Pressing E refills the
    /// lamp by <see cref="refillAmount"/>; it holds a few refills and then runs
    /// dry (the amber glow fades out). Filling makes a little noise, so doing it
    /// with a zombie nearby is a risk. Spawned by <see cref="PropScatterer"/>.
    /// </summary>
    public sealed class OilBarrel : Interactable
    {
        [Range(0f, 1f)] public float refillAmount = 0.5f;
        public int uses = 2;
        public Light glow;

        OilLamp _lamp;

        OilLamp Lamp => _lamp != null ? _lamp : (_lamp = FindObjectOfType<OilLamp>());

        public override string Prompt => uses <= 0 ? "Barril vacío"
            : Lamp != null && Lamp.Oil > 0.97f ? "Lámpara llena"
            : $"Rellenar la lámpara ({uses})";

        public override bool CanInteract => uses > 0 && Lamp != null && Lamp.Oil <= 0.97f;

        public override void Interact(PlayerInteractor who)
        {
            if (!CanInteract) return;
            Lamp.AddOil(refillAmount);
            uses--;
            GameAudio.At("drip", transform.position, 0.9f);
            Noise.Emit(transform.position, 6f);
            HudMessage.Show(uses > 0 ? "Rellenas la lámpara con el aceite rancio del barril."
                                     : "Exprimes las últimas gotas. El barril queda seco.", 3f);
            if (glow != null) glow.intensity = uses > 0 ? glow.intensity * 0.6f : 0f;
        }
    }
}
