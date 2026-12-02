using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Loads <c>StreamingAssets/combat/formulas.json</c> into <see cref="CombatTuning.Current"/>
    /// before the first scene, or in the browser as soon as the boot content is preloaded.
    /// Synchronous like the other config loaders; without the file the defaults in code stay.
    /// </summary>
    public static class CombatTuningLoader
    {
        /// <summary>Folder below <c>StreamingAssets</c>.</summary>
        public const string SubFolder = "combat";

        /// <summary>File name of the tuning document.</summary>
        public const string FileName = "formulas.json";

        /// <summary>Path relative to <c>StreamingAssets</c>; the browser build preloads it as boot content.</summary>
        public const string RelativePath = SubFolder + "/" + FileName;

        private const string LogTag = nameof(CombatTuningLoader);

        /// <summary>Reads the file and makes it the settings of the combat rules.</summary>
        public static void Apply()
        {
            CombatTuning.Current = Load();
        }

        /// <summary>Settings from the file; the defaults when it is missing or broken.</summary>
        public static CombatTuning Load()
        {
            string json = TuningFile.ReadOrNull(SubFolder, FileName, LogTag);
            if (json == null)
            {
                return CombatTuning.Default;
            }
            return CombatTuning.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
