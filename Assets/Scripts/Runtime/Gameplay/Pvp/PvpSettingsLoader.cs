using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Gameplay.Pvp
{
    /// <summary>
    /// Loads <c>StreamingAssets/combat/pvp.json</c> into <see cref="PvpSettings.Current"/> before
    /// the first scene, or in the browser as soon as the boot content is preloaded. Server and
    /// clients read the same file; without it the defaults in code stay.
    /// </summary>
    public static class PvpSettingsLoader
    {
        /// <summary>File name of the PvP settings, next to <c>formulas.json</c>.</summary>
        public const string FileName = "pvp.json";

        /// <summary>Path relative to <c>StreamingAssets</c>; the browser build preloads it as boot content.</summary>
        public const string RelativePath = CombatTuningLoader.SubFolder + "/" + FileName;

        private const string LogTag = nameof(PvpSettingsLoader);

        /// <summary>Reads the file and makes it the settings of the PvP rules.</summary>
        public static void Apply()
        {
            PvpSettings.Current = Load();
        }

        /// <summary>Settings from the file; the defaults when it is missing or broken.</summary>
        public static PvpSettings Load()
        {
            string json = TuningFile.ReadOrNull(CombatTuningLoader.SubFolder, FileName, LogTag);
            if (json == null)
            {
                return PvpSettings.Default;
            }
            return PvpSettings.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
