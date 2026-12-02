using System;
using System.IO;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Core.Configuration
{
    /// <summary>
    /// Reads the text of a tuning document below <c>StreamingAssets</c> through
    /// <see cref="RuntimeContent"/>, so it also works in the browser once the file is preloaded.
    /// </summary>
    public static class TuningFile
    {
        /// <summary>
        /// Text of <c>StreamingAssets/{subFolder}/{fileName}</c>, or <c>null</c> with one warning
        /// when the file is missing or cannot be read.
        /// </summary>
        /// <param name="subFolder">Folder below <c>StreamingAssets</c>.</param>
        /// <param name="fileName">File name with extension.</param>
        /// <param name="logTag">Prefix of the log messages, usually the loader name.</param>
        public static string ReadOrNull(string subFolder, string fileName, string logTag)
        {
            string path = Path.Combine(Application.streamingAssetsPath, subFolder, fileName);
            if (!RuntimeContent.FileExists(path))
            {
                Debug.LogWarning($"[{logTag}] {path} is missing; the defaults in code stay active.");
                return null;
            }
            try
            {
                return RuntimeContent.ReadAllText(path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[{logTag}] {path} cannot be read ({exception.Message}); the defaults in code stay active.");
                return null;
            }
        }
    }
}
