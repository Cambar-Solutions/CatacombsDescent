using System;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Sounds the dead can hear (GDD §21: "detecta jugador por luz/ruido").
    /// Footsteps, splashes, gates and valves emit a radius; zombies within it
    /// come to investigate.
    /// </summary>
    public static class Noise
    {
        public static event Action<Vector3, float> Emitted;

        public static void Emit(Vector3 position, float radius) => Emitted?.Invoke(position, radius);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Emitted = null;
    }
}
