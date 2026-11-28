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

            // Mobile-friendly defaults (budgets in workflow Appendix B).
            pipeline.shadowDistance = 30f;
            pipeline.msaaSampleCount = 2;
            pipeline.renderScale = 1f;
            pipeline.supportsHDR = false;
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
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

        static void SetupPlayer()
        {
            PlayerSettings.companyName = "Iron Clash";
            PlayerSettings.productName = "IRON CLASH";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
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
