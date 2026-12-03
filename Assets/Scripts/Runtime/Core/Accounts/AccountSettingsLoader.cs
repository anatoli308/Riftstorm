using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Core.Accounts
{
    /// <summary>
    /// Loads <c>StreamingAssets/network/_accounts.json</c> into <see cref="AccountSettings.Current"/>
    /// before the first scene, or in the browser as soon as the boot content is preloaded (the
    /// leading underscore makes the file boot content). Server and clients read the same file;
    /// without it the defaults in code stay.
    /// </summary>
    public static class AccountSettingsLoader
    {
        /// <summary>Folder of the network settings below <c>StreamingAssets</c>.</summary>
        public const string SubFolder = "network";

        /// <summary>File name of the account settings.</summary>
        public const string FileName = "_accounts.json";

        private const string LogTag = nameof(AccountSettingsLoader);

        /// <summary>Reads the file and makes it the settings of the account code.</summary>
        public static void Apply()
        {
            AccountSettings.Current = Load();
        }

        /// <summary>Settings from the file; the defaults when it is missing or broken.</summary>
        public static AccountSettings Load()
        {
            string json = TuningFile.ReadOrNull(SubFolder, FileName, LogTag);
            if (json == null)
            {
                return AccountSettings.Default;
            }
            return AccountSettings.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
