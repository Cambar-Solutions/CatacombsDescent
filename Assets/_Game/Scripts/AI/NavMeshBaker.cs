using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CatacombsDescent
{
    /// <summary>
    /// Bakes the zombies' NavMesh at runtime from the generated level colliders
    /// (the catacombs are procedural, so nothing can be baked in the editor).
    /// Settings fit a hunched corpse: it cannot enter crawl tunnels or the low
    /// niches (ceiling 1.1 m), which is exactly where the player hides.
    /// </summary>
    public static class NavMeshBaker
    {
        static NavMeshDataInstance _instance;

        public const float AgentHeight = 1.6f;
        public const float AgentRadius = 0.32f;

        public static void Bake(CatacombsBuilder builder)
        {
            if (_instance.valid) _instance.Remove();

            var settings = NavMesh.GetSettingsByID(0);
            settings.agentHeight = AgentHeight;
            settings.agentRadius = AgentRadius;
            settings.agentClimb = 0.5f; // in and out of the sunken water cells
            settings.agentSlope = 45f;

            var bounds = new Bounds(builder.transform.position, Vector3.zero);
            foreach (var lv in builder.Levels)
            {
                if (lv?.Go == null) continue;
                var m = lv.Result.Map;
                var min = new Vector3(0f, lv.TopY - 2f, 0f);
                var max = new Vector3(m.Width * builder.cellSize, lv.TopY + lv.Ceil + 1f, m.Height * builder.cellSize);
                bounds.Encapsulate(min);
                bounds.Encapsulate(max);
            }

            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(builder.transform, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                                          new List<NavMeshBuildMarkup>(), sources);
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            _instance = NavMesh.AddNavMeshData(data);
        }
    }
}
