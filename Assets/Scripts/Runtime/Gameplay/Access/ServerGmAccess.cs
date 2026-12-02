using System;
using System.IO;
using UnityEngine;

namespace Riftstorm.Gameplay.Access
{
    /// <summary>
    /// The server's access list, read once per process from <c>gm.json</c> in the working
    /// directory or, when there is none, in the persistent data path. The file never ships with
    /// the game (it is not below StreamingAssets); clients never read it.
    /// </summary>
    public static class ServerGmAccess
    {
        /// <summary>Name of the access file.</summary>
        public const string FileName = "gm.json";

        private const string LogTag = nameof(ServerGmAccess);

        private static GmAccessList s_Current;

        /// <summary>Access list of this server process; the first read loads the file.</summary>
        public static GmAccessList Current => s_Current ??= Load();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewSession()
        {
            s_Current = null;
        }

        private static GmAccessList Load()
        {
            bool isDevelopment = Application.isEditor || Debug.isDebugBuild;
            try
            {
                string path = FindFile();
                if (path == null)
                {
                    GmAccessList fallback = GmAccessList.WithoutFile(isDevelopment);
                    Debug.Log($"[{LogTag}] No {FileName}: every character has access level {(int)fallback.DefaultLevel} ({GmLevels.DisplayName(fallback.DefaultLevel)}).");
                    return fallback;
                }
                GmAccessList list = GmAccessList.FromJson(File.ReadAllText(path), message => Debug.LogWarning($"[{LogTag}] {path}: {message}"));
                Debug.Log($"[{LogTag}] {path}: default level {(int)list.DefaultLevel}, {list.CharacterCount} named characters.");
                return list;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                Debug.LogError($"[{LogTag}] {FileName} could not be read ({exception.Message}); nobody gets an access level.");
                return GmAccessList.Closed;
            }
        }

        private static string FindFile()
        {
            string workingDirectoryFile = Path.Combine(Directory.GetCurrentDirectory(), FileName);
            if (File.Exists(workingDirectoryFile))
            {
                return workingDirectoryFile;
            }
            string persistentFile = Path.Combine(Application.persistentDataPath, FileName);
            return File.Exists(persistentFile) ? persistentFile : null;
        }
    }
}
