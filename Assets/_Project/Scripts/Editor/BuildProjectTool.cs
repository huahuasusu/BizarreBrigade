using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BizarreBrigade.Editor
{
    /// <summary>
    /// One-click Windows x64 standalone build tool for sharing playable builds.
    /// </summary>
    public static class BuildProjectTool
    {
        private const string ScenePath = "Assets/_Project/Scenes/CombatArena.unity";
        private const string OutputDir = "Builds/Win64";
        private const string ExeName = "BizarreBrigade.exe";

        [MenuItem("BizarreBrigade/Build Windows (.exe)")]
        public static void BuildWindows64()
        {
            if (!ConfigValidatorWindow.RunAllChecks(out var errors, out _))
            {
                string summary = string.Join("\n", errors);
                Debug.LogError($"[BuildProjectTool] 打包前 QA 门禁未通过，已阻断打包：\n{summary}");
                EditorUtility.DisplayDialog(
                    "打包已阻断 (QA Gate Failed)",
                    $"检测到 {errors.Count} 项配置或资源异常，请修复后再打包：\n\n{summary}",
                    "打开校验窗口");
                ConfigValidatorWindow.OpenAndValidate();
                return;
            }

            if (!File.Exists(ScenePath))
            {
                M1SceneSetupTool.SetupM1Scene();
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            PlayerSettings.companyName = "BizarreBrigadeStudio";
            PlayerSettings.productName = "BizarreBrigade";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;

            Directory.CreateDirectory(OutputDir);
            string fullExePath = Path.Combine(OutputDir, ExeName);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = fullExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                string absPath = Path.GetFullPath(fullExePath);
                Debug.Log($"[BuildProjectTool] 打包成功！输出路径: {absPath} ({report.summary.totalSize / (1024f * 1024f):F1} MB)");
                EditorUtility.RevealInFinder(absPath);
            }
            else
            {
                Debug.LogError($"[BuildProjectTool] 打包失败: {report.summary.result} (Errors: {report.summary.totalErrors})");
            }
        }
    }
}
