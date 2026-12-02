using System.Collections;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// A rusted iron wheel on the wall of the flooded gallery. E turns it once
    /// (a slow, grinding full turn) and advances the "valves" objective.
    /// </summary>
    public sealed class Valve : Interactable
    {
        public LevelMissions missions;
        public Objective objective;
        Transform _wheel;
        bool _turned, _turning;

        public override string Prompt => "Girar la válvula";
        public override bool CanInteract => !_turned && !_turning;

        public override void Interact(PlayerInteractor who) => StartCoroutine(Turn());

        IEnumerator Turn()
        {
            _turning = true;
            GameAudio.Rumble(0.3f);
            Noise.Emit(transform.position, 9f); // grinding iron carries through the water
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.6f)
            {
                _wheel.localRotation = Quaternion.Euler(0f, 0f, -360f * Mathf.SmoothStep(0f, 1f, t)) * Quaternion.Euler(90f, 0f, 0f);
                yield return null;
            }
            _turning = false;
            _turned = true;
            missions?.Progress(objective);
        }

        /// <summary>A wheel valve on the wall of <paramref name="cell"/> facing its open neighbour.</summary>
        public static Valve Create(Transform parent, Vector3 cellCentre, Vector3 towardWall, float cellSize,
                                   LevelMissions missions, Objective objective, Material iron)
        {
            var root = new GameObject("Valve");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = cellCentre + towardWall * (cellSize * 0.45f) + Vector3.up * 1.1f;
            root.transform.localRotation = Quaternion.LookRotation(-towardWall, Vector3.up);

            RenderUtil.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0f, 0.12f), new Vector3(0.08f, 0.12f, 0.08f), iron)
                .localRotation = Quaternion.Euler(90f, 0f, 0f); // pipe stub into the wall
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(root.transform, false);
            RenderUtil.Part(PrimitiveType.Cylinder, wheel, Vector3.zero, new Vector3(0.5f, 0.02f, 0.5f), iron, keepCollider: true);
            for (int i = 0; i < 4; i++)
                RenderUtil.Part(PrimitiveType.Cube, wheel, Vector3.zero, new Vector3(0.48f, 0.05f, 0.04f), iron)
                    .localRotation = Quaternion.Euler(0f, i * 45f, 0f);
            wheel.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var v = root.AddComponent<Valve>();
            v._wheel = wheel;
            v.missions = missions;
            v.objective = objective;
            return v;
        }
    }
}
