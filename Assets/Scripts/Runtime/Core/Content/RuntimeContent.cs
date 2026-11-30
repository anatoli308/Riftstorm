using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace Riftstorm.Core.Content
{
    /// <summary>
    /// File access for shipped content (<c>StreamingAssets</c> and the runtime
    /// <c>Art</c> folder) that also works in the browser. With a file system the
    /// calls map to <see cref="File"/> and <see cref="Directory"/>. Without one,
    /// existence and listings come from the <see cref="ContentIndex"/> and file
    /// contents from <see cref="PreloadAsync"/>.
    /// </summary>
    public static class RuntimeContent
    {
        /// <summary>Index file the build step writes into the built <c>StreamingAssets</c>.</summary>
        public const string IndexFileName = "content_index.txt";

        /// <summary>Folder holding the textures and sounds that are loaded from files at runtime.</summary>
        public const string ArtFolderName = "Art";

        private const int MaxParallelDownloads = 16;

        private static readonly Dictionary<string, byte[]> s_Preloaded = new(StringComparer.OrdinalIgnoreCase);
        private static ContentIndex s_Index;
        private static bool s_MarkedReady;
        private static Action s_WhenReady;

        /// <summary>False in the browser, where content is only reachable over HTTP.</summary>
        public static bool HasFileSystem => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>
        /// True once the synchronous read methods can serve content: always with a file
        /// system, in the browser after the composition root called <see cref="MarkReady"/>.
        /// </summary>
        public static bool IsReady => HasFileSystem || s_MarkedReady;

        /// <summary>Runs <paramref name="action"/> now if content is ready, otherwise once it is.</summary>
        public static void RunWhenReady(Action action)
        {
            if (IsReady)
            {
                action();
                return;
            }
            s_WhenReady += action;
        }

        /// <summary>Declares the boot content preloaded and indexed, and runs the waiting actions.</summary>
        public static void MarkReady()
        {
            s_MarkedReady = true;
            Action waiting = s_WhenReady;
            s_WhenReady = null;
            waiting?.Invoke();
        }

        /// <summary>
        /// Directory containing <see cref="ArtFolderName"/>: the project's <c>Assets</c>
        /// folder in the editor, <c>StreamingAssets</c> in a build.
        /// </summary>
        public static string ArtParentPath =>
            Application.isEditor ? Application.dataPath : Application.streamingAssetsPath;

        /// <summary>True if the file exists on disk, or is listed in the index without a file system.</summary>
        public static bool FileExists(string path)
        {
            if (HasFileSystem)
            {
                return File.Exists(path);
            }
            if (s_Index == null)
            {
                Debug.LogWarning($"[RuntimeContent] {path} was requested before the content index was loaded. Use RunWhenReady.");
                return false;
            }
            return TryGetRelativePath(path, out string relative) && s_Index.Contains(relative);
        }

        /// <summary>True if the file can be read right now: it exists on disk, or has been preloaded.</summary>
        public static bool IsAvailable(string path)
        {
            if (HasFileSystem)
            {
                return File.Exists(path);
            }
            return TryGetRelativePath(path, out string relative) && s_Preloaded.ContainsKey(relative);
        }

        /// <summary>True if the directory exists on disk, or the index lists files below it.</summary>
        public static bool DirectoryExists(string folder)
        {
            if (HasFileSystem)
            {
                return Directory.Exists(folder);
            }
            return GetFiles(folder, string.Empty, SearchOption.AllDirectories).Length > 0;
        }

        /// <summary>
        /// Full paths of the files below <paramref name="folder"/> that end with
        /// <paramref name="extension"/> (including the dot).
        /// </summary>
        public static string[] GetFiles(string folder, string extension, SearchOption option)
        {
            if (HasFileSystem)
            {
                return Directory.GetFiles(folder, "*" + extension, option);
            }
            if (s_Index == null || !TryGetRelativePath(folder, out string relativeFolder))
            {
                return Array.Empty<string>();
            }

            List<string> files = s_Index.GetFiles(relativeFolder, extension, option == SearchOption.AllDirectories);
            string root = ContentIndex.Normalize(Application.streamingAssetsPath);
            string[] result = new string[files.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = root + "/" + files[i];
            }
            return result;
        }

        /// <summary>Reads a text file. Without a file system the file must have been preloaded.</summary>
        /// <exception cref="FileNotFoundException">The file is missing or was not preloaded.</exception>
        public static string ReadAllText(string path)
        {
            if (HasFileSystem)
            {
                return File.ReadAllText(path);
            }
            return DecodeText(ReadAllBytes(path));
        }

        /// <summary>Reads a binary file. Without a file system the file must have been preloaded.</summary>
        /// <exception cref="FileNotFoundException">The file is missing or was not preloaded.</exception>
        public static byte[] ReadAllBytes(string path)
        {
            if (HasFileSystem)
            {
                return File.ReadAllBytes(path);
            }
            if (TryGetRelativePath(path, out string relative) && s_Preloaded.TryGetValue(relative, out byte[] bytes))
            {
                return bytes;
            }
            throw new FileNotFoundException("Content file is not preloaded: " + path);
        }

        /// <summary>
        /// Downloads the index and every listed file accepted by <paramref name="filter"/>
        /// so that the synchronous read methods can serve them. Completes immediately on
        /// platforms with a file system.
        /// </summary>
        /// <param name="filter">Receives the path relative to <c>StreamingAssets</c>.</param>
        /// <param name="cancellationToken">Stops the preload, e.g. when the owner is destroyed.</param>
        public static async Awaitable PreloadAsync(Predicate<string> filter, CancellationToken cancellationToken)
        {
            if (HasFileSystem)
            {
                return;
            }

            if (s_Index == null)
            {
                byte[] indexBytes = await DownloadAsync(IndexFileName, cancellationToken);
                if (indexBytes == null)
                {
                    Debug.LogError($"[RuntimeContent] {IndexFileName} is missing. It is written by the player build step.");
                    return;
                }
                s_Index = ContentIndex.Parse(DecodeText(indexBytes));
            }

            List<string> pending = new();
            foreach (string path in s_Index.Paths)
            {
                if (filter(path) && !s_Preloaded.ContainsKey(path))
                {
                    pending.Add(path);
                }
            }

            int next = 0;
            Awaitable[] workers = new Awaitable[Math.Min(MaxParallelDownloads, pending.Count)];
            for (int i = 0; i < workers.Length; i++)
            {
                workers[i] = DownloadPendingAsync();
            }
            foreach (Awaitable worker in workers)
            {
                await worker;
            }

            async Awaitable DownloadPendingAsync()
            {
                while (next < pending.Count)
                {
                    string path = pending[next++];
                    byte[] bytes = await DownloadAsync(path, cancellationToken);
                    if (bytes != null)
                    {
                        s_Preloaded[path] = bytes;
                    }
                }
            }
        }

        /// <summary>Drops the index, all preloaded file contents and the ready state.</summary>
        public static void Clear()
        {
            s_Index = null;
            s_Preloaded.Clear();
            s_MarkedReady = false;
            s_WhenReady = null;
        }

        private static async Awaitable<byte[]> DownloadAsync(string relativePath, CancellationToken cancellationToken)
        {
            using UnityWebRequest request = UnityWebRequest.Get(BuildUrl(relativePath));
            await Awaitable.FromAsyncOperation(request.SendWebRequest(), cancellationToken);

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[RuntimeContent] Download failed: {relativePath} ({request.error})");
                return null;
            }
            return request.downloadHandler.data;
        }

        private static string BuildUrl(string relativePath)
        {
            string[] segments = relativePath.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                segments[i] = Uri.EscapeDataString(segments[i]);
            }
            return Application.streamingAssetsPath + "/" + string.Join("/", segments);
        }

        private static bool TryGetRelativePath(string path, out string relative)
        {
            string normalized = ContentIndex.Normalize(path);
            string root = ContentIndex.Normalize(Application.streamingAssetsPath);
            if (normalized.Equals(root, StringComparison.OrdinalIgnoreCase))
            {
                relative = string.Empty;
                return true;
            }
            if (normalized.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                relative = normalized.Substring(root.Length + 1);
                return true;
            }
            relative = null;
            return false;
        }

        private static string DecodeText(byte[] bytes)
        {
            string text = Encoding.UTF8.GetString(bytes);
            return text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text;
        }
    }
}
