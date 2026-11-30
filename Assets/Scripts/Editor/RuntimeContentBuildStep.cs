using System.IO;
using System.Text;
using Riftstorm.Core.Content;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Ships the content that is loaded from files at runtime: copies <c>Assets/Art</c>
    /// into the built <c>StreamingAssets</c> and writes the <see cref="ContentIndex"/>
    /// file that replaces directory scans in the browser.
    /// </summary>
    internal sealed class RuntimeContentBuildStep : IPostprocessBuildWithReport
    {
        private const string ArtSourceFolder = "Assets/Art";

        /// <summary>Imported editor assets that reach the build through scene and asset references.</summary>
        private static readonly string[] s_ReferencedArtFolders = { "tiles", "fonts", "Shaders" };

        /// <inheritdoc/>
        public int callbackOrder => 0;

        /// <inheritdoc/>
        public void OnPostprocessBuild(BuildReport report)
        {
            string streamingAssets = GetStreamingAssetsOutput(report.summary);
            if (streamingAssets == null)
            {
                Debug.LogWarning($"[RuntimeContentBuildStep] Unsupported build target {report.summary.platform}: runtime art and content index were not written.");
                return;
            }

            Directory.CreateDirectory(streamingAssets);
            int copied = IsDedicatedServer(report.summary)
                ? 0
                : CopyArt(Path.Combine(streamingAssets, RuntimeContent.ArtFolderName));
            int indexed = WriteIndex(streamingAssets);
            Debug.Log($"[RuntimeContentBuildStep] Copied {copied} art files, indexed {indexed} content files in {streamingAssets}.");
        }

        private static string GetStreamingAssetsOutput(BuildSummary summary)
        {
            switch (summary.platform)
            {
                case BuildTarget.WebGL:
                    return Path.Combine(summary.outputPath, "StreamingAssets");
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                case BuildTarget.StandaloneLinux64:
                    string dataFolder = Path.GetFileNameWithoutExtension(summary.outputPath) + "_Data";
                    return Path.Combine(Path.GetDirectoryName(summary.outputPath), dataFolder, "StreamingAssets");
                default:
                    return null;
            }
        }

        private static bool IsDedicatedServer(BuildSummary summary)
        {
            return summary.platform != BuildTarget.WebGL
                && summary.GetSubtarget<StandaloneBuildSubtarget>() == StandaloneBuildSubtarget.Server;
        }

        private static int CopyArt(string targetRoot)
        {
            if (Directory.Exists(targetRoot))
            {
                Directory.Delete(targetRoot, true);
            }

            int copied = 0;
            foreach (string folder in Directory.GetDirectories(ArtSourceFolder))
            {
                string folderName = Path.GetFileName(folder);
                if (System.Array.IndexOf(s_ReferencedArtFolders, folderName) >= 0)
                {
                    continue;
                }

                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (file.EndsWith(".meta", System.StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    string target = Path.Combine(targetRoot, file.Substring(ArtSourceFolder.Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(file, target);
                    copied++;
                }
            }
            return copied;
        }

        private static int WriteIndex(string streamingAssets)
        {
            string indexPath = Path.Combine(streamingAssets, RuntimeContent.IndexFileName);
            StringBuilder index = new();
            int count = 0;
            foreach (string file in Directory.GetFiles(streamingAssets, "*", SearchOption.AllDirectories))
            {
                if (file == indexPath || file.EndsWith(".meta", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                index.Append(ContentIndex.Normalize(file.Substring(streamingAssets.Length))).Append('\n');
                count++;
            }
            File.WriteAllText(indexPath, index.ToString(), new UTF8Encoding(false));
            return count;
        }
    }
}
