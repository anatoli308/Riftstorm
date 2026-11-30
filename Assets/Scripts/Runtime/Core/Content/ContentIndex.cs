using System;
using System.Collections.Generic;

namespace Riftstorm.Core.Content
{
    /// <summary>
    /// List of shipped content files, relative to <c>StreamingAssets</c>. Replaces
    /// directory scans and existence checks on platforms without a file system.
    /// </summary>
    public sealed class ContentIndex
    {
        private readonly Dictionary<string, string> m_Paths = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Number of indexed files.</summary>
        public int Count => m_Paths.Count;

        /// <summary>All indexed paths in their original casing.</summary>
        public IEnumerable<string> Paths => m_Paths.Values;

        /// <summary>Parses the newline-separated index file written by the build step.</summary>
        public static ContentIndex Parse(string text)
        {
            ContentIndex index = new();
            if (string.IsNullOrEmpty(text))
            {
                return index;
            }

            foreach (string line in text.Split('\n'))
            {
                string path = Normalize(line.Trim());
                if (path.Length > 0)
                {
                    index.m_Paths[path] = path;
                }
            }
            return index;
        }

        /// <summary>True if <paramref name="relativePath"/> is a shipped file (case-insensitive).</summary>
        public bool Contains(string relativePath)
        {
            return m_Paths.ContainsKey(Normalize(relativePath));
        }

        /// <summary>
        /// Lists the files below <paramref name="relativeFolder"/> that end with
        /// <paramref name="extension"/> (including the dot).
        /// </summary>
        public List<string> GetFiles(string relativeFolder, string extension, bool recursive)
        {
            string prefix = Normalize(relativeFolder);
            if (prefix.Length > 0)
            {
                prefix += "/";
            }

            List<string> files = new();
            foreach (string path in m_Paths.Values)
            {
                if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || !path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!recursive && path.IndexOf('/', prefix.Length) >= 0)
                {
                    continue;
                }
                files.Add(path);
            }
            return files;
        }

        /// <summary>Converts to forward slashes without leading or trailing separators.</summary>
        public static string Normalize(string path)
        {
            return string.IsNullOrEmpty(path) ? string.Empty : path.Replace('\\', '/').Trim('/');
        }
    }
}
