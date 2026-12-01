using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Hard-locks the scene to near-total darkness at runtime. Editor render
    /// settings can be overridden by URP defaults, a stray skybox, or ambient
    /// probe fill — so we pin the values every frame here. With this on, the only
    /// light in the catacombs is the player's torch and the candle pools; once the
    /// lamp runs dry, it's genuinely dark.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class DarknessEnforcer : MonoBehaviour
    {
        void Start()
        {
            Apply();
            // Underground: past the stone there is only black, never a sky colour.
            foreach (var cam in Camera.allCameras)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
        }
        void Update() => Apply();

        static void Apply()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientSkyColor = Color.black;
            RenderSettings.ambientEquatorColor = Color.black;
            RenderSettings.ambientGroundColor = Color.black;
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.skybox = null;
        }
    }
}
