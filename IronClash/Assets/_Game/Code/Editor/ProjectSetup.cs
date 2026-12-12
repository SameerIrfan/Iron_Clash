using System.IO;
using IronClash.Client;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IronClash.EditorTools
{
    /// <summary>
    /// One-shot project configuration, so the project can be rebuilt from a clean checkout by script:
    ///   Unity.exe -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ProjectSetup.Run
    /// Safe to run again; it only fills in what is missing and re-applies settings.
    /// </summary>
    public static class ProjectSetup
    {
        const string SettingsDir = "Assets/_Game/Settings";
        const string MaterialsDir = "Assets/_Game/Resources/Materials";
        const string MainScene = "Assets/_Game/Scenes/Main.unity";

        /// <summary>Placeholder until the owner picks the permanent package name (workflow Phase 0).</summary>
        public const string ApplicationId = "com.ironclash.game";

        [MenuItem("Iron Clash/Run Project Setup")]
        public static void Run()
        {
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory(MaterialsDir);
            SetupRenderPipeline();
            SetupMaterials();
            SetupPlayer();
            SetupScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[IronClash] Project setup complete.");
        }

        static void SetupRenderPipeline()
        {
            string rendererPath = SettingsDir + "/Mobile_Renderer.asset";
            string pipelinePath = SettingsDir + "/Mobile_URP.asset";

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            // One set of render settings per graphics level (budgets in workflow Appendix B). The project's quality levels
            // are Low, Medium, High, in GameSettings.Quality order; Medium is the default. The render scale is set at
            // startup from the screen (GameSettings.Apply).
            Tune(pipeline, msaa: 2, shadows: true, shadowMap: 1024, shadowDistance: 24f, softShadows: false, pixelLights: true);
            var low = Copy(pipelinePath, SettingsDir + "/Mobile_URP_Low.asset");
            Tune(low, msaa: 1, shadows: false, shadowMap: 512, shadowDistance: 1f, softShadows: false, pixelLights: false);
            var high = Copy(pipelinePath, SettingsDir + "/Mobile_URP_High.asset");
            Tune(high, msaa: 4, shadows: true, shadowMap: 2048, shadowDistance: 32f, softShadows: true, pixelLights: true);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            var levels = new[] { low, pipeline, high };
            for (int i = 0; i < levels.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = levels[i];
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static UniversalRenderPipelineAsset Copy(string from, string to)
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(to) == null) AssetDatabase.CopyAsset(from, to);
            return AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(to);
        }

        static void Tune(UniversalRenderPipelineAsset asset, int msaa, bool shadows, int shadowMap, float shadowDistance, bool softShadows, bool pixelLights)
        {
            var s = new SerializedObject(asset); // some of these have no public setter
            s.FindProperty("m_MSAA").intValue = msaa;
            s.FindProperty("m_RenderScale").floatValue = 1f;
            s.FindProperty("m_SupportsHDR").boolValue = false;
            s.FindProperty("m_MainLightShadowsSupported").boolValue = shadows;
            s.FindProperty("m_MainLightShadowmapResolution").intValue = shadowMap;
            s.FindProperty("m_ShadowDistance").floatValue = shadowDistance;
            s.FindProperty("m_SoftShadowsSupported").boolValue = softShadows;
            s.FindProperty("m_SoftShadowQuality").intValue = (int)SoftShadowQuality.Low;
            s.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)(pixelLights ? LightRenderingMode.PerPixel : LightRenderingMode.PerVertex);
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        /// <summary>Only the graphics levels: -executeMethod IronClash.EditorTools.ProjectSetup.Graphics</summary>
        public static void Graphics()
        {
            SetupRenderPipeline();
            AssetDatabase.SaveAssets();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                Debug.Log($"[IronClash] Graphics level {i} {QualitySettings.names[i]}: {QualitySettings.renderPipeline}");
            }
        }

        /// <summary>
        /// Materials live in Resources so the shaders they use are always included in builds,
        /// even though greybox objects are created from code.
        /// </summary>
        static void SetupMaterials()
        {
            MakeMaterial("Lit", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Smoothness", 0.35f);
                m.SetFloat("_Metallic", 0.2f);
            });
            MakeMaterial("Unlit", "Universal Render Pipeline/Unlit", null);
            MakeMaterial("Particle", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                // Additive, so sparks and flames glow.
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.One);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            });
            MakeMaterial("Smoke", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            });
        }

        static void MakeMaterial(string name, string shaderName, System.Action<Material> configure)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[IronClash] Shader not found: {shaderName}");
                return;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>Only the player settings: -executeMethod IronClash.EditorTools.ProjectSetup.Player</summary>
        public static void Player()
        {
            SetupPlayer();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The owner's icon (broadcast art pack): adaptive layers on Android, the flat picture everywhere else.</summary>
        static void SetupIcon()
        {
            const string dir = "Assets/_Game/Art/AppIcon/";
            var flat = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "AppIcon.png");
            var back = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "AppIcon_Background.png");
            var front = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "AppIcon_Foreground.png");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { flat }, IconKind.Any);
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var icon in icons)
                    if (icon.minLayerCount > 1) icon.SetTextures(back, front);
                    else icon.SetTexture(flat);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        static void SetupPlayer()
        {
            PlayerSettings.companyName = "Iron Clash";
            PlayerSettings.productName = "IRON CLASH";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            // ASTC takes any size; the old default (ETC2) left every picture whose sides are not multiples of 4 uncompressed
            PlayerSettings.Android.textureCompressionFormats = new[] { TextureCompressionFormat.ASTC };
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);
            QualitySettings.vSyncCount = 0;
            SetupIcon();
        }

        static void SetupScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("IronClash");
            go.AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, MainScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
        }
    }
}
