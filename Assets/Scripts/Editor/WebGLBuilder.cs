using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GreenShop.EditorTools
{
    /// <summary>
    /// Автоматическая настройка и сборка WebGL-билда GreenShop для публикации на myindie.net (Этап 8).
    /// </summary>
    public static class WebGLBuilder
    {
        private const string MainScenePath = "Assets/Scenes/MainGame.unity";
        private const string BuildOutputDir = "Builds/WebGL";

        [MenuItem("GreenShop/Build/Configure WebGL Settings")]
        public static void ConfigureSettings()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

            PlayerSettings.productName = "GreenShop";
            PlayerSettings.defaultWebScreenWidth = 1920;
            PlayerSettings.defaultWebScreenHeight = 1080;
            PlayerSettings.runInBackground = true;

            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);

            PlayerSettings.WebGL.template = "PROJECT:GreenShop";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 128;
            PlayerSettings.WebGL.maximumMemorySize = 1024;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.showDiagnostics = false;
            PlayerSettings.WebGL.nameFilesAsHashes = false;

            AssetDatabase.SaveAssets();
            Debug.Log("[WebGLBuilder] Настройки WebGL применены (Gzip + Fallback, 128–1024 МБ Geometric, Stripping Medium, Template PROJECT:GreenShop).");
        }

        [MenuItem("GreenShop/Build/Build WebGL")]
        public static void BuildWebGL()
        {
            ConfigureSettings();

            if (Directory.Exists(BuildOutputDir))
            {
                Directory.Delete(BuildOutputDir, true);
            }
            Directory.CreateDirectory(BuildOutputDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = BuildOutputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            Debug.Log($"[WebGLBuilder] Начинаем сборку WebGL в {BuildOutputDir}...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                double sizeMb = summary.totalSize / (1024.0 * 1024.0);
                Debug.Log($"[WebGLBuilder] Сборка WebGL УСПЕШНА! Размер: {sizeMb:F2} МБ, время: {summary.totalTime.TotalSeconds:F1} с.");
            }
            else
            {
                Debug.LogError($"[WebGLBuilder] Сборка WebGL ПРОВАЛЕНА: {summary.result}, ошибок: {summary.totalErrors}");
                throw new Exception($"WebGL build failed: {summary.result} ({summary.totalErrors} errors)");
            }
        }
    }
}
