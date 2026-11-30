using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Menu entries that build the browser client, the Windows client and the Windows
    /// and Linux dedicated servers into fixed folders below <c>Builds/</c>, switching
    /// the active platform as needed. The version comes from Player Settings.
    /// </summary>
    internal static class BuildMenu
    {
        private const string MenuRoot = "Riftstorm/Builds/";
        private const string DevelopmentMenu = MenuRoot + "Development Build";
        private const string DevelopmentPref = "Riftstorm.Builds.Development";
        private const string OptimizeMenu = MenuRoot + "Optimize Web Code (Slow Build)";
        private const string OptimizePref = "Riftstorm.Builds.OptimizeWebCode";

        internal const string WebClientPath = "Builds/Client/Web";
        internal const string WindowsClientPath = "Builds/Client/Windows/Riftstorm.exe";
        internal const string WindowsServerPath = "Builds/Server/Windows/Riftstorm.exe";
        internal const string LinuxServerPath = "Builds/Server/Linux/Riftstorm.x86_64";

        private static bool Development
        {
            get => EditorPrefs.GetBool(DevelopmentPref, true);
            set => EditorPrefs.SetBool(DevelopmentPref, value);
        }

        private static bool OptimizeWebCode
        {
            get => EditorPrefs.GetBool(OptimizePref, false);
            set => EditorPrefs.SetBool(OptimizePref, value);
        }

        [MenuItem(MenuRoot + "Build Web Client", false, 0)]
        private static void BuildWebClient()
        {
            BuildWeb(Development);
        }

        [MenuItem(MenuRoot + "Build Windows Client", false, 1)]
        private static void BuildWindowsClient()
        {
            Build(NamedBuildTarget.Standalone, BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player, WindowsClientPath, Development);
        }

        [MenuItem(MenuRoot + "Build Windows Server", false, 2)]
        private static void BuildWindowsServer()
        {
            Build(NamedBuildTarget.Server, BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Server, WindowsServerPath, Development);
        }

        /// <summary>Builds the server first so the editor ends on the Web platform.</summary>
        [MenuItem(MenuRoot + "Build Windows Server And Web Client", false, 3)]
        private static void BuildWindowsServerAndWebClient()
        {
            if (Build(NamedBuildTarget.Server, BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Server, WindowsServerPath, Development))
            {
                BuildWeb(Development);
            }
        }

        [MenuItem(MenuRoot + "Build Linux Server", false, 4)]
        private static void BuildLinuxServer()
        {
            BuildLinux(Development);
        }

        /// <summary>
        /// The pair a release consists of, always without the development flag.
        /// Builds the server first so the editor ends on the Web platform.
        /// </summary>
        [MenuItem(MenuRoot + "Build Release (Linux Server And Web Client)", false, 40)]
        private static void BuildRelease()
        {
            if (BuildLinux(development: false))
            {
                BuildWeb(development: false);
            }
        }

        private static bool BuildWeb(bool development)
        {
            return Build(NamedBuildTarget.WebGL, BuildTarget.WebGL, StandaloneBuildSubtarget.Player, WebClientPath, development);
        }

        private static bool BuildLinux(bool development)
        {
            return Build(NamedBuildTarget.Server, BuildTarget.StandaloneLinux64, StandaloneBuildSubtarget.Server, LinuxServerPath, development);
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

        [MenuItem(OptimizeMenu, false, 21)]
        private static void ToggleOptimizeWebCode()
        {
            OptimizeWebCode = !OptimizeWebCode;
        }

        [MenuItem(OptimizeMenu, true)]
        private static bool ValidateOptimizeWebCode()
        {
            Menu.SetChecked(OptimizeMenu, OptimizeWebCode);
            return true;
        }

        private static bool Build(NamedBuildTarget namedTarget, BuildTarget target, StandaloneBuildSubtarget subtarget, string outputPath, bool development)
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

            if (target == BuildTarget.WebGL)
            {
                // Unoptimized wasm compiles several times faster; the setting is per user, not per project.
                EditorUserBuildSettings.SetPlatformSettings(
                    BuildPipeline.GetBuildTargetName(BuildTarget.WebGL),
                    "CodeOptimization",
                    OptimizeWebCode ? "RuntimeSpeed" : "BuildTimes");
            }

            Debug.Log($"[BuildMenu] Building {namedTarget.TargetName} ({target}) version {PlayerSettings.bundleVersion}, development: {development}.");

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = GetEnabledScenePaths(),
                locationPathName = outputPath,
                target = target,
                subtarget = (int)subtarget,
                options = development ? BuildOptions.Development : BuildOptions.None,
            });

            BuildSummary summary = report.summary;
            // Unity reports success without writing a player when a build module was
            // installed while the editor was running; it needs a restart first.
            bool hasOutput = File.Exists(outputPath) || Directory.Exists(outputPath);
            bool succeeded = summary.result == BuildResult.Succeeded && hasOutput;
            string outcome = hasOutput ? summary.result.ToString() : "produced no output (restart the editor if the build module was just installed)";
            string message = $"[BuildMenu] {namedTarget.TargetName} ({target}) {outcome}: {outputPath}, " +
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
