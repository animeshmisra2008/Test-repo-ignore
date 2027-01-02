using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Strike3D.EditorTools
{
    /// <summary>
    /// One-time project configuration. Runs automatically the first time the project is
    /// opened and can also be triggered from the "Strike 3D" menu. It creates the URP
    /// pipeline assets, switches to linear colour, configures the player and registers
    /// the empty bootstrap scene in Build Settings.
    /// </summary>
    [InitializeOnLoad]
    public static class Strike3DProjectSetup
    {
        const string SettingsFolder = "Assets/Settings";
        const string RendererPath = "Assets/Settings/Strike3D_Renderer.asset";
        const string PipelinePath = "Assets/Settings/Strike3D_URP.asset";
        const string ScenePath = "Assets/Scenes/Strike3D.unity";
        const string UrpPackage = "Packages/com.unity.render-pipelines.universal";

        static Strike3DProjectSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool needsSetup =
                GraphicsSettings.renderPipelineAsset == null ||
                !File.Exists(PipelinePath) ||
                !File.Exists(RendererPath) ||
                PlayerSettings.colorSpace != ColorSpace.Linear ||
                !IsSceneInBuildSettings(ScenePath);
            if (needsSetup) RunSetup();
        }

        [MenuItem("Strike 3D/Setup or Repair Project")]
        public static void RunSetup()
        {
            EnsureFolder("Assets", "Settings");
            EnsureFolder("Assets", "Scenes");
            EnsureScene();
            ConfigurePipeline();
            ConfigurePlayer();
            ConfigureBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[Strike 3D] Project setup complete. Open Assets/Scenes/Strike3D.unity and press Play.");
        }

        static bool IsSceneInBuildSettings(string path)
        {
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path == path && s.enabled) return true;
            return false;
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
                AssetDatabase.CreateFolder(parent, child);
        }

        static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void ConfigurePipeline()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);

                var pp = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    UrpPackage + "/Runtime/Data/PostProcessData.asset");
                if (pp == null)
                {
                    var guids = AssetDatabase.FindAssets("t:PostProcessData");
                    if (guids.Length > 0)
                        pp = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }
                renderer.postProcessData = pp;
                ResourceReloader.ReloadAllNullIn(renderer, UrpPackage);
                EditorUtility.SetDirty(renderer);
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            else if (renderer != null)
            {
                var so = new SerializedObject(pipeline);
                var list = so.FindProperty("m_RendererDataList");
                if (list != null && list.arraySize > 0)
                {
                    var first = list.GetArrayElementAtIndex(0);
                    if (first.objectReferenceValue != renderer)
                    {
                        first.objectReferenceValue = renderer;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            // The public URP setters for several of these properties are internal in
            // URP 14, so apply them through the serialized asset instead.
            var pso = new SerializedObject(pipeline);
            SetBool(pso, "m_RequireDepthTexture", true);
            SetBool(pso, "m_RequireOpaqueTexture", false);
            SetBool(pso, "m_SupportsHDR", true);
            SetInt(pso, "m_MSAA", 4);
            SetFloat(pso, "m_RenderScale", 1f);
            SetInt(pso, "m_MainLightRenderingMode", 1);
            SetBool(pso, "m_MainLightShadowsSupported", true);
            SetInt(pso, "m_MainLightShadowmapResolution", 2048);
            SetInt(pso, "m_AdditionalLightsRenderingMode", 1);
            SetInt(pso, "m_AdditionalLightsPerObjectLimit", 8);
            SetBool(pso, "m_AdditionalLightShadowsSupported", true);
            SetInt(pso, "m_AdditionalLightsShadowmapResolution", 1024);
            SetBool(pso, "m_ReflectionProbeBlending", true);
            SetBool(pso, "m_ReflectionProbeBoxProjection", true);
            SetFloat(pso, "m_ShadowDistance", 55f);
            SetInt(pso, "m_ShadowCascadeCount", 4);
            SetFloat(pso, "m_ShadowDepthBias", 1.0f);
            SetFloat(pso, "m_ShadowNormalBias", 0.8f);
            SetBool(pso, "m_SoftShadowsSupported", true);
            SetInt(pso, "m_SoftShadowQuality", 2);
            SetBool(pso, "m_UseSRPBatcher", true);
            SetBool(pso, "m_SupportsDynamicBatching", false);
            SetInt(pso, "m_ColorGradingMode", 1);
            SetInt(pso, "m_ColorGradingLutSize", 32);
            SetBool(pso, "m_ConservativeEnclosingSphere", true);
            pso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.renderPipelineAsset = pipeline;
            QualitySettings.renderPipeline = pipeline;
        }

        static void SetBool(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = value;
        }

        static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = value;
        }

        static void SetFloat(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Slipcode Arcade";
            PlayerSettings.productName = "Strike 3D";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.usePlayerLog = true;

            // WebGL uses WebGL 2.0 (OpenGL ES 3) explicitly so the URP setup matches.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });

            // Legacy Input Manager is used (Input.GetKey/GetAxisRaw).
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets != null && assets.Length > 0)
            {
                var so = new SerializedObject(assets[0]);
                var handler = so.FindProperty("activeInputHandler");
                if (handler != null && handler.intValue != 0)
                {
                    handler.intValue = 0;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }
    }
}
