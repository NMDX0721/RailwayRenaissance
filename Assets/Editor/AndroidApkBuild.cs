using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.EditorTools
{
    public static class AndroidApkBuild
    {
        const string LastTestApkPathPrefKey = "RailwayRenaissance.AndroidApkBuild.LastTestApkPath";

        [MenuItem("RailwayRenaissance/Build/Optimize Assets For Android (Audio + ASTC Textures)", false, 30)]
        public static void OptimizeAssetsForAndroid()
        {
            int audioUpdated = 0;
            int worldTexUpdated = 0;
            int resWorldTexUpdated = 0;
            int bgTexUpdated = 0;
            int charTexUpdated = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/bgm" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (AssetImporter.GetAtPath(path) is not AudioImporter importer) continue;

                    var sample = importer.GetOverrideSampleSettings("Android");
                    bool needsUpdate = !importer.ContainsSampleSettingsOverride("Android") ||
                                       sample.loadType != AudioClipLoadType.Streaming ||
                                       sample.compressionFormat != AudioCompressionFormat.Vorbis ||
                                       Mathf.Abs(sample.quality - 0.70f) > 0.02f;
                    if (!needsUpdate) continue;

                    sample.loadType = AudioClipLoadType.Streaming;
                    sample.compressionFormat = AudioCompressionFormat.Vorbis;
                    sample.quality = 0.70f;
                    importer.SetOverrideSampleSettings("Android", sample);
                    importer.SaveAndReimport();
                    audioUpdated++;
                }

                worldTexUpdated = ApplyAndroidTextureAstc("Assets/Models/World", 1024, disableMipmaps: false);
                resWorldTexUpdated = ApplyAndroidTextureAstc("Assets/Resources/Models/World", 1024, disableMipmaps: false);
                bgTexUpdated = ApplyAndroidTextureAstc("Assets/Resources/bg", 2048, disableMipmaps: true);
                charTexUpdated = ApplyAndroidTextureAstc("Assets/Resources/characters", 1024, disableMipmaps: true);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            string summary =
                $"安卓资源覆写完成（不影响 PC 原画质）：\n" +
                $"• BGM 流式加载 (Streaming + Vorbis 70%)：{audioUpdated} 首\n" +
                $"• 3D 走廊贴图 (Assets/Models/World, ASTC 6x6, 1024px)：{worldTexUpdated} 张\n" +
                $"• 3D 载具/资源贴图 (Assets/Resources/Models/World, ASTC 6x6, 1024px)：{resWorldTexUpdated} 张\n" +
                $"• 背景图集 (ASTC 6x6, 2048px, 关 Mipmap)：{bgTexUpdated} 张\n" +
                $"• 角色立绘 (ASTC 6x6, 1024px, 关 Mipmap)：{charTexUpdated} 张";
            Debug.Log("[AndroidApkBuild] " + summary.Replace('\n', ' '));
            EditorUtility.DisplayDialog("安卓资源优化完成", summary, "确定");
        }

        static int ApplyAndroidTextureAstc(string folder, int maxSize, bool disableMipmaps = false)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return 0;
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;

                var plat = importer.GetPlatformTextureSettings("Android");
                bool astcReady = plat.overridden && plat.format == TextureImporterFormat.ASTC_6x6 && plat.maxTextureSize <= maxSize;
                bool mipNeedsChange = disableMipmaps && importer.mipmapEnabled;
                if (astcReady && !mipNeedsChange)
                    continue;

                if (mipNeedsChange)
                    importer.mipmapEnabled = false;

                plat.name = "Android";
                plat.overridden = true;
                plat.format = TextureImporterFormat.ASTC_6x6;
                plat.maxTextureSize = maxSize;
                plat.compressionQuality = 50;
                importer.SetPlatformTextureSettings(plat);
                importer.SaveAndReimport();
                count++;
            }
            return count;
        }

        [MenuItem("RailwayRenaissance/Build/Build Android APK (Test - Fast)", false, 10)]
        public static void BuildTestApk()
        {
            string[] scenes = GetEnabledBuildScenes();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Android Build", "Build Settings 中没有已启用的场景。", "确定");
                return;
            }
            BuildApkInternal(scenes, development: true, scriptsOnly: false, currentSceneOnly: false, defaultName: "RailwayRenaissance_Test");
        }

        [MenuItem("RailwayRenaissance/Build/Build Android APK (Test - Scripts Only)", false, 11)]
        public static void BuildTestScriptsOnlyApk()
        {
            string[] scenes = GetEnabledBuildScenes();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Android Build", "Build Settings 中没有已启用的场景。", "确定");
                return;
            }
            BuildApkInternal(scenes, development: true, scriptsOnly: true, currentSceneOnly: false, defaultName: "RailwayRenaissance_Test");
        }

        [MenuItem("RailwayRenaissance/Build/Build Android APK (Current Scene Only)", false, 12)]
        public static void BuildCurrentSceneApk()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var activeScene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(activeScene.path))
            {
                EditorUtility.DisplayDialog("Android Build", "当前场景尚未保存，无法单独打包。", "确定");
                return;
            }

            string sceneName = Path.GetFileNameWithoutExtension(activeScene.path);
            BuildApkInternal(
                new[] { activeScene.path },
                development: true,
                scriptsOnly: false,
                currentSceneOnly: true,
                defaultName: $"RailwayRenaissance_{sceneName}");
        }

        [MenuItem("RailwayRenaissance/Build/Build Android APK (Release - Fast FPS)", false, 20)]
        public static void BuildReleaseApk()
        {
            string[] scenes = GetEnabledBuildScenes();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Android Build", "Build Settings 中没有已启用的场景。", "确定");
                return;
            }
            BuildApkInternal(scenes, development: false, scriptsOnly: false, currentSceneOnly: false, defaultName: "RailwayRenaissance_Release");
        }

        static string[] GetEnabledBuildScenes()
        {
            return EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();
        }

        static void BuildApkInternal(string[] scenes, bool development, bool scriptsOnly, bool currentSceneOnly, string defaultName)
        {
            string outputPath = null;
            if (scriptsOnly)
            {
                string savedPath = EditorPrefs.GetString(LastTestApkPathPrefKey, string.Empty);
                if (!string.IsNullOrEmpty(savedPath))
                {
                    string parentDir = Path.GetDirectoryName(savedPath);
                    if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
                        outputPath = savedPath;
                }
            }

            if (string.IsNullOrEmpty(outputPath))
            {
                string defaultDir = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "Android");
                Directory.CreateDirectory(defaultDir);
                string title = currentSceneOnly
                    ? "导出单场景测试 APK (Fast)"
                    : development
                        ? (scriptsOnly ? "导出安卓测试 APK (Scripts Only)" : "导出安卓测试 APK (Fast)")
                        : "导出安卓高性能包 (Release)";
                outputPath = EditorUtility.SaveFilePanel(title, defaultDir, defaultName, "apk");
                if (string.IsNullOrEmpty(outputPath)) return;
            }

            if (development && !currentSceneOnly)
                EditorPrefs.SetString(LastTestApkPathPrefKey, outputPath);

            var prevCodeGen = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Android);
            var prevCompilerCfg = PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.Android);

            try
            {
                BuildOptions buildOptions;
                if (development)
                {
                    PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
                    PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Debug);
                    buildOptions = BuildOptions.Development | BuildOptions.CompressWithLz4;
                    if (scriptsOnly)
                        buildOptions |= BuildOptions.BuildScriptsOnly;
                }
                else
                {
                    PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSpeed);
                    PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
                    buildOptions = BuildOptions.CompressWithLz4HC;
                }

                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToPortrait = false;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    options = buildOptions
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                double totalSec = report.summary.totalTime.TotalSeconds;

                if (report.summary.result == BuildResult.Succeeded)
                {
                    double mb = report.summary.totalSize / (1024.0 * 1024.0);
                    Debug.Log($"[AndroidApkBuild] Succeeded in {totalSec:F1}s: {outputPath} ({mb:F1} MB)");
                    LogSlowestBuildSteps(report);
                    EditorUtility.RevealInFinder(outputPath);
                }
                else
                {
                    Debug.LogError($"[AndroidApkBuild] Failed after {totalSec:F1}s: {report.summary.result} (errors={report.summary.totalErrors})");
                    LogSlowestBuildSteps(report);
                }
            }
            finally
            {
                PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, prevCodeGen);
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, prevCompilerCfg);
            }
        }

        static void LogSlowestBuildSteps(BuildReport report)
        {
            if (report.steps == null || report.steps.Length == 0) return;
            var topSteps = report.steps
                .OrderByDescending(s => s.duration)
                .Take(8)
                .Select(s => $"  • {s.name}: {s.duration.TotalSeconds:F2}s");
            Debug.Log("[AndroidApkBuild] Top slowest build steps:\n" + string.Join("\n", topSteps));
        }
    }
}
