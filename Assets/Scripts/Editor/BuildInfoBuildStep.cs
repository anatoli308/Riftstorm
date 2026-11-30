using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Writes <c>build_info.json</c> into every build. The distribution scripts read
    /// version, package and platform from it instead of trusting folder names or
    /// command-line arguments.
    /// </summary>
    internal sealed class BuildInfoBuildStep : IPostprocessBuildWithReport
    {
        internal const string FileName = "build_info.json";

        /// <inheritdoc/>
        public int callbackOrder => 10;

        /// <inheritdoc/>
        public void OnPostprocessBuild(BuildReport report)
        {
            BuildSummary summary = report.summary;
            BuildInfo info = new()
            {
                product = PlayerSettings.productName,
                version = PlayerSettings.bundleVersion,
                package = GetPackage(summary),
                platform = summary.platform.ToString(),
                development = (summary.options & BuildOptions.Development) != 0,
                buildGuid = summary.guid.ToString(),
                builtAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                unityVersion = Application.unityVersion,
            };

            string path = Path.Combine(BuildOutput.GetRootFolder(summary), FileName);
            File.WriteAllText(path, JsonUtility.ToJson(info, true), new UTF8Encoding(false));
        }

        private static string GetPackage(BuildSummary summary)
        {
            if (summary.platform == BuildTarget.WebGL)
            {
                return "web";
            }
            return BuildOutput.IsDedicatedServer(summary) ? "server" : "client";
        }

        [Serializable]
        private sealed class BuildInfo
        {
            public string product;
            public string version;
            public string package;
            public string platform;
            public bool development;
            public string buildGuid;
            public string builtAtUtc;
            public string unityVersion;
        }
    }
}
