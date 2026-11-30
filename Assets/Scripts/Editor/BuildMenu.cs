using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Menu entries that build the browser client, the Windows client and the Windows
    /// dedicated server into fixed folders below <c>Builds/</c>, switching the active
    /// platform as needed.
    /// </summary>
    internal static class BuildMenu
    {
        private const string MenuRoot = "Riftstorm/Builds/";
        private const string DevelopmentMenu = MenuRoot + "Development Build";
        private const string DevelopmentPref = "Riftstorm.Builds.Development";

        internal const string WebClientPath = "Builds/Client/Web";
        internal const string WindowsClientPath = "Builds/Client/Windows/Riftstorm.exe";
        internal const string WindowsServerPath = "Builds/Server/Windows/Riftstorm.exe";

        private static bool Development
        {
            get => EditorPrefs.GetBool(DevelopmentPref, true);
            set => EditorPrefs.SetBool(DevelopmentPref, value);
        }

        [MenuItem(MenuRoot + "Build Web Client", false, 0)]
        private static void BuildWebClient()
        {
            Build(NamedBuildTarget.WebGL, BuildTarget.WebGL, StandaloneBuildSubtarget.Player, WebClientPath);
        }

        [MenuItem(MenuRoot + "Build Windows Client", false, 1)]
        private static void BuildWindowsClient()
        {
            Build(NamedBuildTarget.Standalone, BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player, WindowsClientPath);
        }

        [MenuItem(MenuRoot + "Build Windows Server", false, 2)]
        private static void BuildWindowsServer()
        {
            Build(NamedBuildTarget.Server, BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Server, WindowsServerPath);
        }

        /// <summary>Builds the server first so the editor ends on the Web platform.</summary>
        [MenuItem(MenuRoot + "Build Windows Server And Web Client", false, 3)]
        private static void BuildWindowsServerAndWebClient()
        {
            if (Build(NamedBuildTarget.Server, BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Server, WindowsServerPath))
            {
                BuildWebClient();
            }
        }

        [MenuItem(DevelopmentMenu, false, 20)]
        private static void ToggleDevelopment()
        {
            Development = !Development;
        }

        [MenuItem(DevelopmentMenu, true)]
        private static bool ValidateDevelopment()
        {
            Menu.SetChecked(DevelopmentMenu, Development);
            return true;
        }

        private static bool Build(NamedBuildTarget namedTarget, BuildTarget target, StandaloneBuildSubtarget subtarget, string outputPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[BuildMenu] Stop Play Mode before building.");
                return false;
            }

            if (target != BuildTarget.WebGL)
            {
                EditorUserBuildSettings.standaloneBuildSubtarget = subtarget;
            }
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(namedTarget, target))
            {
                Debug.LogError($"[BuildMenu] Could not switch to {namedTarget.TargetName} ({target}). Is the build module installed?");
                return false;
            }

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = GetEnabledScenePaths(),
                locationPathName = outputPath,
                target = target,
                subtarget = (int)subtarget,
                options = Development ? BuildOptions.Development : BuildOptions.None,
            });

            BuildSummary summary = report.summary;
            bool succeeded = summary.result == BuildResult.Succeeded;
            string message = $"[BuildMenu] {namedTarget.TargetName} ({target}) {summary.result}: {outputPath}, " +
                $"{summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalSeconds:0} s, {summary.totalErrors} errors.";
            if (succeeded)
            {
                Debug.Log(message);
            }
            else
            {
                Debug.LogError(message);
            }
            return succeeded;
        }

        private static string[] GetEnabledScenePaths()
        {
            List<string> paths = new();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    paths.Add(scene.path);
                }
            }
            return paths.ToArray();
        }
    }
}
