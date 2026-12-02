using Riftstorm.Core.Characters;
using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>
    /// Loads <c>StreamingAssets/progression</c> (rules, levels, classes, appearance) into
    /// <see cref="ProgressionRules.Current"/>, <see cref="ProgressionTables.Current"/>,
    /// <see cref="CharacterAppearance.Current"/> and <see cref="CharacterOptions.Current"/> before the
    /// first scene, or in the browser as soon as the boot content is preloaded. Server and clients
    /// read the same files, because both derive a player's base values and body from them.
    /// </summary>
    public static class ProgressionLoader
    {
        /// <summary>Folder below <c>StreamingAssets</c>; the browser build preloads it as boot content.</summary>
        public const string SubFolder = "progression";

        /// <summary>File with the rules (points, experience, regeneration).</summary>
        public const string RulesFileName = "rules.json";

        /// <summary>File with the level table.</summary>
        public const string LevelsFileName = "levels.json";

        /// <summary>File with the class archetypes.</summary>
        public const string ClassesFileName = "classes.json";

        /// <summary>File with the genders and their heads.</summary>
        public const string AppearanceFileName = "appearance.json";

        private const string LogTag = nameof(ProgressionLoader);

        /// <summary>Reads the files and makes them the settings of the progression code.</summary>
        public static void Apply()
        {
            ProgressionRules.Current = LoadRules();
            ProgressionTables.Current = LoadTables();
            CharacterAppearance.Current = LoadAppearance();
            CharacterOptions.Current = CharacterAppearance.Current.ToOptions(ProgressionTables.Current);
        }

        /// <summary>Genders and heads from the file; <see cref="CharacterAppearance.Default"/> when it is missing or broken.</summary>
        public static CharacterAppearance LoadAppearance()
        {
            string json = TuningFile.ReadOrNull(SubFolder, AppearanceFileName, LogTag);
            return CharacterAppearance.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {message}"));
        }

        /// <summary>Rules from the file; the defaults when it is missing or broken.</summary>
        public static ProgressionRules LoadRules()
        {
            string json = TuningFile.ReadOrNull(SubFolder, RulesFileName, LogTag);
            if (json == null)
            {
                return ProgressionRules.Default;
            }
            return ProgressionRules.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {RulesFileName}: {message}"));
        }

        /// <summary>Level table and classes from the files; <see cref="ProgressionTables.Empty"/> parts when they are missing or broken.</summary>
        public static ProgressionTables LoadTables()
        {
            string levels = TuningFile.ReadOrNull(SubFolder, LevelsFileName, LogTag);
            string classes = TuningFile.ReadOrNull(SubFolder, ClassesFileName, LogTag);
            return ProgressionTables.FromJson(levels, classes, message => Debug.LogWarning($"[{LogTag}] {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
