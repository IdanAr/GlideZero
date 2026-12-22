using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hoverboard.Editor
{
    /// <summary>The player builds, run by tools/build.sh.</summary>
    public static class BuildScript
    {
        const string ProductName = "Hoverboard (codename)";
        const string CompanyName = "dev";
        const string BundleId = "com.dev.hoverboard";
        const string ScenePath = "Assets/Scenes/Boot.unity";

        [MenuItem("Hoverboard/Build Mac")]
        public static void BuildMac()
        {
            // Apple Silicon and Intel in one app.
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
            Build(BuildTarget.StandaloneOSX, "mac/Hoverboard.app");
        }

        [MenuItem("Hoverboard/Build Windows")]
        public static void BuildWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                Debug.LogError("BLOCKED: Windows Build Support (Mono) is not installed — add it in Unity Hub");
                Exit();
                return;
            }
            Build(BuildTarget.StandaloneWindows64, "win/Hoverboard.exe");
        }

        static void Build(BuildTarget target, string output)
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            // Mac and Windows are both Standalone.
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.GetFullPath(Path.Combine(Application.dataPath, "../../builds", output)),
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });

            var summary = report.summary;
            Debug.Log($"BUILD {target} result={summary.result} errors={summary.totalErrors} "
                + $"output={summary.outputPath}");
            if (summary.result != BuildResult.Succeeded) Exit();
        }

        // From the menu, a failed build must not close the editor.
        static void Exit()
        {
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
