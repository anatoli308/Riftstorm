using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Riftstorm.EditorTools
{
    /// <summary>Facts about a finished build that the post-build steps share.</summary>
    internal static class BuildOutput
    {
        /// <summary>Folder that holds everything the build produced.</summary>
        public static string GetRootFolder(BuildSummary summary)
        {
            return summary.platform == BuildTarget.WebGL
                ? summary.outputPath
                : Path.GetDirectoryName(summary.outputPath);
        }

        /// <summary>True for a standalone build made with the dedicated server subtarget.</summary>
        public static bool IsDedicatedServer(BuildSummary summary)
        {
            return summary.platform != BuildTarget.WebGL
                && summary.GetSubtarget<StandaloneBuildSubtarget>() == StandaloneBuildSubtarget.Server;
        }
    }
}
