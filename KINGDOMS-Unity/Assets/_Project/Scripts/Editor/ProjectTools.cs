using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kingdoms.Editor
{
    /// <summary>Quality levels, Windows builds and the entry points for command line runs.</summary>
    public static class ProjectTools
    {
        private const string Settings = AssetPipeline.Root + "Settings/";
        public const string BuildFolder = "Builds/Windows";

        /// <summary>Unity.exe -batchmode -executeMethod Kingdoms.Editor.ProjectTools.SetUpEverything</summary>
        public static void SetUpEverything()
        {
            CreateQualityLevels();
            AssetPipeline.ImportAll();
            SceneFactory.BuildAll();
            Debug.Log("[Pipeline] Project is ready.");
        }

        [MenuItem("KINGDOMS/3. Create quality levels")]
        public static void CreateQualityLevels()
        {
            var template = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Settings + "PC_RPAsset.asset");
            if (template == null) throw new InvalidOperationException("PC_RPAsset is missing.");
            UniversalRenderPipelineAsset low = Level(template, "Low", 110, 2, 2048, 0.8f, false);
            UniversalRenderPipelineAsset medium = Level(template, "Medium", 250, 4, 4096, 1, true);
            UniversalRenderPipelineAsset high = Level(template, "High", 330, 4, 4096, 1, true);

            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = quality.FindProperty("m_QualitySettings");
            levels.arraySize = 3;
            Configure(levels.GetArrayElementAtIndex(0), "Low", low, 0.65f, 1);
            Configure(levels.GetArrayElementAtIndex(1), "Medium", medium, 1, 0);
            Configure(levels.GetArrayElementAtIndex(2), "High", high, 1.5f, 0);
            quality.FindProperty("m_CurrentQuality").intValue = 1;
            SerializedProperty defaults = quality.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i += 1) defaults.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = 1;
            quality.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = medium;
            QualitySettings.SetQualityLevel(1);
            AssetDatabase.SaveAssets();
        }

        private static UniversalRenderPipelineAsset Level(UniversalRenderPipelineAsset template, string name, float shadowDistance, int cascades, int resolution, float scale, bool occlusion)
        {
            string path = $"{Settings}Quality_{name}.asset";
            string rendererPath = $"{Settings}Renderer_{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath) == null) AssetDatabase.CopyAsset(Settings + "PC_Renderer.asset", rendererPath);
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path) == null) AssetDatabase.CopyAsset(Settings + "PC_RPAsset.asset", path);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            var rendererObject = new SerializedObject(renderer);
            rendererObject.FindProperty("m_RenderingMode").intValue = 0;
            rendererObject.ApplyModifiedPropertiesWithoutUndo();
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures) feature.SetActive(occlusion);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            asset.shadowDistance = shadowDistance;
            asset.shadowCascadeCount = cascades;
            asset.renderScale = scale;
            asset.supportsCameraDepthTexture = true;
            asset.supportsHDR = true;
            asset.msaaSampleCount = 1;
            var data = new SerializedObject(asset);
            data.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            data.FindProperty("m_MainLightShadowmapResolution").intValue = resolution;
            data.FindProperty("m_SoftShadowsSupported").boolValue = true;
            data.FindProperty("m_UseSRPBatcher").boolValue = true;
            SerializedProperty residentDrawer = data.FindProperty("m_GPUResidentDrawerMode");
            if (residentDrawer != null) residentDrawer.intValue = 0;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(renderer);
            return asset;
        }

        private static void Configure(SerializedProperty level, string name, RenderPipelineAsset pipeline, float lodBias, int textureLimit)
        {
            level.FindPropertyRelative("name").stringValue = name;
            level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
            level.FindPropertyRelative("lodBias").floatValue = lodBias;
            SerializedProperty limit = level.FindPropertyRelative("globalTextureMipmapLimit");
            if (limit != null) limit.intValue = textureLimit;
            level.FindPropertyRelative("vSyncCount").intValue = 1;
            level.FindPropertyRelative("anisotropicTextures").intValue = 1;
        }

        [MenuItem("KINGDOMS/4. Build for Windows")]
        public static void BuildWindows()
        {
            Directory.CreateDirectory(BuildFolder);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = BuildFolder + "/Kingdoms.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            BuildSummary summary = report.summary;
            string text = $"Result {summary.result}, {summary.totalSize / 1048576} MB, {summary.totalTime.TotalSeconds:0} s, {summary.totalErrors} errors, {summary.totalWarnings} warnings, Unity {Application.unityVersion}, {DateTime.Now:yyyy-MM-dd HH:mm}";
            File.WriteAllText("Builds/build-report.txt", text + "\n");
            Debug.Log("[Build] " + text);
            if (summary.result != BuildResult.Succeeded) throw new InvalidOperationException(text);
        }
    }
}
