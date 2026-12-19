using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AimLock.Tools
{
    public static class AimLockProjectSetup
    {
        private const string SettingsDir = "Assets/_Project/Settings";
        private const string UrpAssetPath = SettingsDir + "/URP_AimLock_Asset.asset";
        private const string RendererAssetPath = SettingsDir + "/URP_AimLock_Renderer.asset";
        private const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";

        [MenuItem("AimLock/Setup/Configure URP & Base Scene")]
        public static void ConfigureAll()
        {
            EnsureFolder(SettingsDir);
            EnsureFolder("Assets/_Project/Scenes");

            ConfigureUrp();
            ConfigureQualityAndVSync();
            EnsureBootScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AimLockProjectSetup] Base URP, Quality/VSync, and Boot scene configured.");
        }

        private static void ConfigureUrp()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.renderingMode = RenderingMode.ForwardPlus;
                AssetDatabase.CreateAsset(rendererData, RendererAssetPath);
            }

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                urpAsset.supportsHDR = false;
                urpAsset.msaaSampleCount = 1;
                urpAsset.renderScale = 1.0f;
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;

            int originalLevel = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urpAsset;
            }
            QualitySettings.SetQualityLevel(originalLevel, false);
        }

        private static void ConfigureQualityAndVSync()
        {
            int originalLevel = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.vSyncCount = 0;
            }
            QualitySettings.SetQualityLevel(originalLevel, false);
        }

        private static void EnsureBootScene()
        {
            if (!File.Exists(BootScenePath))
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, BootScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true)
            };
        }

        private static void EnsureFolder(string assetPath)
        {
            if (!Directory.Exists(assetPath))
            {
                Directory.CreateDirectory(assetPath);
            }
        }
    }
}
