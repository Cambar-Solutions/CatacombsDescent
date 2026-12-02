#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Editor-side generator: builds URP materials from the imported PBR texture
    /// sets, assembles a playable scene containing the procedural CatacombsBuilder
    /// plus lighting and a spawn point, and saves it. Exposed as a menu item and
    /// as a static entry point so it can be driven headless from the Unity CLI:
    ///
    ///   unity run --execute-method CatacombsDescent.EditorTools.CatacombsSceneGenerator.GenerateFromCLI
    /// </summary>
    public static class CatacombsSceneGenerator
    {
        const string TexRoot = "Assets/_Game/Textures";
        const string MatRoot = "Assets/_Game/Materials";
        const string ScenePath = "Assets/_Game/Scenes/Catacombs.unity";

        [MenuItem("Catacombs/Generate Scene")]
        public static void GenerateMenu()
        {
            Generate();
            EditorUtility.DisplayDialog("Catacombs", "Scene generated:\n" + ScenePath, "OK");
        }

        // Called headless from the CLI (batchmode).
        public static void GenerateFromCLI()
        {
            try
            {
                Generate();
                Debug.Log("[Catacombs] Scene generated OK at " + ScenePath);
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Catacombs] Generation failed: " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Generate()
        {
            var floorMat = BuildMaterial("PavingStones131", "Mat_Floor", null, 0.25f);
            // Damp sewer brick: a wet sheen catches the lamp.
            var wallMat = BuildMaterial("castle_brick_01", "Mat_Wall", new Color(0.8f, 0.75f, 0.68f), 0.4f);
            var rockMat = BuildMaterial("Rock030", "Mat_Rock", null, 0.2f);
            // Porous, yellowed bone (tinted plaster texture), and coarse burlap for the dead.
            var boneMat = BuildMaterial("clay_plaster", "Mat_Bone", new Color(0.78f, 0.7f, 0.55f), 0.2f);
            var clothMat = BuildMaterial("hessian_230", "Mat_Cloth", new Color(0.32f, 0.27f, 0.22f), 0.05f);
            var candleMat = BuildColorMaterial("Mat_Candle", new Color(0.93f, 0.88f, 0.72f), 0.2f);
            // Black, still water: almost no albedo, mirror-smooth so the lamp glints on it.
            // Stagnant, murky water (Benkyou Studio "Slimy Water", CC-BY 3.0): debris and
            // scum on a dark surface, wet sheen for the lamp. A second normal map
            // (lake ripples) drifts the other way at runtime (WaterSurface).
            var waterMat = BuildMaterial("SlimyWater", "Mat_Water", new Color(0.85f, 0.88f, 0.82f), 0.93f);
            // Water UVs run 0..2 per 2 m cell: 0.5 = one whole (seamless) tile per cell.
            waterMat.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f));
            waterMat.SetFloat("_BumpScale", 0.6f);
            var ripples = LoadTex($"{TexRoot}/SlimyWater", "_Ripples", isNormal: true, srgb: false);
            if (ripples)
            {
                waterMat.SetTexture("_DetailNormalMap", ripples);
                waterMat.SetTextureScale("_DetailAlbedoMap", new Vector2(1.5f, 1.5f));
                waterMat.SetFloat("_DetailNormalMapScale", 0.5f);
                waterMat.EnableKeyword("_DETAIL_MULX2");
            }
            EditorUtility.SetDirty(waterMat);
            // Real ossuary wall (3dtextures.me "Catacomb Wall 001", CC0): skulls and
            // bones set in mortar, with height for parallax relief. One tile = 2 m,
            // so the skulls come out life-size (about 20 cm).
            var ossuaryMat = BuildMaterial("CatacombWall001", "Mat_Ossuary", new Color(0.78f, 0.76f, 0.72f), 0.22f);
            ossuaryMat.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f));
            var ossuaryHeight = LoadTex($"{TexRoot}/CatacombWall001", "_Height", isNormal: false, srgb: false);
            if (ossuaryHeight)
            {
                ossuaryMat.SetTexture("_ParallaxMap", ossuaryHeight);
                ossuaryMat.SetFloat("_Parallax", 0.035f);
                ossuaryMat.EnableKeyword("_PARALLAXMAP");
            }
            ossuaryMat.SetFloat("_BumpScale", 1.4f);
            EditorUtility.SetDirty(ossuaryMat);
            // Rust, not polished metal: with a black environment a metallic surface
            // reflects nothing and reads as pure black.
            var ironMat = BuildColorMaterial("Mat_Iron", new Color(0.42f, 0.27f, 0.17f), 0.3f);
            BuildRuntimeMaterials();
            PropLibraryBuilder.Build();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Builder
            var builderGo = new GameObject("Catacombs");
            var builder = builderGo.AddComponent<CatacombsBuilder>();
            builder.floorMaterial = floorMat;
            builder.wallMaterial = wallMat;
            builder.rockMaterial = rockMat;
            builder.boneMaterial = boneMat;
            builder.candleMaterial = candleMat;
            builder.clothMaterial = clothMat;
            builder.waterMaterial = waterMat;
            builder.ossuaryMaterial = ossuaryMat;
            builder.ironMaterial = ironMat;
            builder.Build();

            // Ambient / lighting — near-total darkness per GDD. Only the torch
            // and candles light the tunnels; no ambient fill leaking in.
            // Kill the default skybox — its procedural sky lit the whole level
            // even with the lamp off. No sky, black ambient → true darkness.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.045f;
            RenderSettings.fogColor = new Color(0.01f, 0.01f, 0.015f);

            // Runtime guard: pin ambient/reflection to black every frame so no URP
            // default or probe fill re-lights the level. Without the torch, it's dark.
            new GameObject("DarknessEnforcer").AddComponent<DarknessEnforcer>();

            // Creative-mode first-person player at the spawn.
            var playerGo = new GameObject("Player");
            playerGo.tag = "Player";
            playerGo.transform.position = builder.PlayerSpawn;
            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.5f; // climb out of the sunken water cells
            var player = playerGo.AddComponent<CreativePlayer>();
            player.flying = false; // start as the character, on foot

            // Irreversible descent + living catacombs: seals the shaft behind the
            // player and regenerates tunnels left behind so there's no going back.
            var director = playerGo.AddComponent<DescentDirector>();
            director.builder = builder;
            director.player = playerGo.transform;

            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(playerGo.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;
            // Underground: nothing should ever show but black past the stone.
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();

            // A warm torch light attached to the camera.
            var torchGo = new GameObject("Torch");
            torchGo.transform.SetParent(camGo.transform, false);
            var torch = torchGo.AddComponent<Light>();
            torch.type = LightType.Spot;
            torch.color = new Color(1f, 0.85f, 0.6f);
            torch.range = 22f;
            torch.spotAngle = 68f;
            torch.intensity = 6f;
            torch.shadows = LightShadows.Soft;

            // Oil lamp — real survival mode: fuel drains, only oil pickups refuel it.
            var lamp = torchGo.AddComponent<OilLamp>();
            lamp.infiniteOil = false;
            lamp.oil = 1f;               // start with a full tank
            lamp.drainPerSecond = 1f / 300f; // a full tank lasts ~5 min
            lamp.maxIntensity = 6f;
            var hud = playerGo.AddComponent<LampHud>();
            hud.lamp = lamp;

            // Pareidolia horror: faint faces watching from the dark ends of the
            // tunnels that dissolve as you approach. We only store the params here;
            // the faces build themselves at runtime with valid materials (materials
            // made via `new Material` in the editor aren't serialized into a scene).
            var facesGo = new GameObject("GhostFaces");
            var faces = facesGo.AddComponent<GhostFaces>();
            int faceCount = Mathf.Clamp(builder.FaceSpots.Count / 20, 16, 60);
            faces.Configure(faceCount, builder.seed ^ 0x1F2E3D, new Color(0.86f, 0.84f, 0.80f));


            // A dark stalking figure that shows at the edge of vision / end of a
            // tunnel and slips away when looked at. Same deal: configured here,
            // built at runtime.
            var stalkerGo = new GameObject("Stalker");
            var stalker = stalkerGo.AddComponent<StalkerShadow>();
            stalker.Configure(builder.seed ^ 0x5A17C6, new Color(0.02f, 0.02f, 0.03f));

            // ---- MVP game systems ----
            // Core game loop: states (menu/playing/paused/gameover/victory),
            // cursor + timeScale handling, Esc to pause.
            var gm = new GameObject("GameManager").AddComponent<GameManager>();
            gm.autoStart = false; // start at the main menu, per the GDD screen flow

            // On-screen screens (main menu, pause, game over, victory) via IMGUI.
            gm.gameObject.AddComponent<GameUI>();

            // Victory when the player reaches the ritual chamber (TheBottom).
            playerGo.AddComponent<VictoryTrigger>();

            // Survival: sanity drains in darkness and ends the run at zero.
            playerGo.AddComponent<SanitySystem>();

            // Survival: crouch/hide (C) + crawl (Ctrl). Breaks pursuit when hiding.
            playerGo.AddComponent<CrouchHide>();


            if (!Directory.Exists("Assets/_Game/Scenes")) Directory.CreateDirectory("Assets/_Game/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ---- Flat URP material (props: bone, candle) ----
        static Material BuildColorMaterial(string matName, Color color, float smoothness)
        {
            if (!Directory.Exists(MatRoot)) Directory.CreateDirectory(MatRoot);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = matName };
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Smoothness", smoothness);
            var path = $"{MatRoot}/{matName}.mat";
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---- URP material from an ambientCG / Poly Haven PBR set ----
        static Material BuildMaterial(string setFolder, string matName, Color? tint = null, float smoothness = 0.15f)
        {
            if (!Directory.Exists(MatRoot)) Directory.CreateDirectory(MatRoot);

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = matName };

            string folder = $"{TexRoot}/{setFolder}";
            var color = LoadTex(folder, "_Color", isNormal: false, srgb: true);
            var normal = LoadTex(folder, "_NormalGL", isNormal: true, srgb: false);
            var ao = LoadTex(folder, "_AmbientOcclusion", isNormal: false, srgb: false);

            if (color) mat.SetTexture("_BaseMap", color);
            if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            if (ao) { mat.SetTexture("_OcclusionMap", ao); mat.EnableKeyword("_OCCLUSIONMAP"); }
            if (tint.HasValue) mat.SetColor("_BaseColor", tint.Value);

            // URP Lit uses smoothness (inverse roughness); one value per surface
            // is enough here (wet brick shines, burlap doesn't).
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_WorkflowMode", 1f); // metallic

            string path = $"{MatRoot}/{matName}.mat";
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>
        /// Materials built at runtime by code (dust, flames) live in Resources so
        /// the build includes their shaders; Shader.Find alone would be stripped.
        /// </summary>
        static void BuildRuntimeMaterials()
        {
            const string dir = "Assets/_Game/Resources";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Game", "Resources");

            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var dust = new Material(particles) { name = "Mat_Dust" };
            dust.SetFloat("_Surface", 1f); // transparent
            dust.SetFloat("_Blend", 2f);   // additive
            dust.SetColor("_BaseColor", new Color(1f, 0.92f, 0.8f, 0.35f));
            dust.SetOverrideTag("RenderType", "Transparent");
            dust.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            dust.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            dust.SetInt("_ZWrite", 0);
            dust.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dust.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            Replace($"{dir}/Mat_Dust.mat", dust);

            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var flame = new Material(unlit) { name = "Mat_Flame" };
            flame.SetColor("_BaseColor", new Color(1f, 0.62f, 0.22f));
            Replace($"{dir}/Mat_Flame.mat", flame);

            // Template for every alpha-blended billboard built at runtime (ghost
            // faces, shadows): referencing it keeps the transparent variant in builds.
            var clear = new Material(unlit) { name = "Mat_UnlitTransparent" };
            RenderUtil.MakeTransparent(clear);
            Replace($"{dir}/Mat_UnlitTransparent.mat", clear);
        }

        static void Replace(string path, Material mat)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
        }

        static Texture2D LoadTex(string folder, string suffix, bool isNormal, bool srgb)
        {
            foreach (var f in Directory.GetFiles(folder))
            {
                if (!f.EndsWith(".jpg") && !f.EndsWith(".png")) continue;
                if (!f.Replace('\\', '/').Contains(suffix)) continue;
                string assetPath = f.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    importer.sRGBTexture = srgb;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            }
            return null;
        }
    }
}
#endif
