using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Links to the realistic characters imported from the Unity Asset Store
    /// (zombies + zombie animations). Built by Editor/CharacterLibraryBuilder
    /// into Resources/Store/CharacterLibrary.asset. Store assets are not in git
    /// (their licence forbids publishing them), so <see cref="Get"/> may return
    /// null and every caller keeps its primitive figure as a fallback.
    /// </summary>
    public sealed class CharacterLibrary : ScriptableObject
    {
        public GameObject maleZombie;
        public GameObject femaleZombie;
        public RuntimeAnimatorController zombieAnimator;

        static CharacterLibrary _cached;
        static bool _looked;

        public static CharacterLibrary Get()
        {
            if (!_looked) { _cached = Resources.Load<CharacterLibrary>("Store/CharacterLibrary"); _looked = true; }
            return _cached;
        }

        /// <summary>
        /// Instantiate <paramref name="prefab"/> under <paramref name="parent"/>,
        /// scaled to <paramref name="height"/> metres, with no colliders and the
        /// shared zombie animator. Returns null if there is nothing to spawn.
        /// </summary>
        public static ZombieAnimDriver Spawn(GameObject prefab, Transform parent, float height)
        {
            var lib = Get();
            if (prefab == null || lib == null) return null;

            var go = Instantiate(prefab, parent, false);
            go.name = prefab.name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = lib.zombieAnimator;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Normalise height from the bind-pose bounds.
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                // Bind-pose bounds don't follow the animated (and rescaled) body, so
                // Unity culled zombies that were on screen: heard but not seen.
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            if (any && b.size.y > 0.01f) go.transform.localScale *= height / b.size.y;

            return go.AddComponent<ZombieAnimDriver>();
        }

        /// <summary>Tint every renderer (e.g. El Reflejo: a wet black shadow of a person).</summary>
        public static void Tint(GameObject go, Color color, float smoothness)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", color);
                mpb.SetColor("_Color", color);
                mpb.SetFloat("_Smoothness", smoothness);
                r.SetPropertyBlock(mpb);
            }
        }
    }

}
