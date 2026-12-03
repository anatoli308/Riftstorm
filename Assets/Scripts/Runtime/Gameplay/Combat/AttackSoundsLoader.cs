using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Loads <c>StreamingAssets/combat/_attack_sounds.json</c> into <see cref="AttackSounds.Current"/>
    /// before the first scene, or in the browser as soon as the boot content is preloaded (the
    /// file name starts with an underscore, so it is boot content).
    /// </summary>
    public static class AttackSoundsLoader
    {
        /// <summary>File name of the attack sounds, next to <c>formulas.json</c>.</summary>
        public const string FileName = "_attack_sounds.json";

        private const string LogTag = nameof(AttackSoundsLoader);

        /// <summary>Reads the file and makes it the sounds of the attack presentation.</summary>
        public static void Apply()
        {
            AttackSounds.Current = Load();
        }

        /// <summary>Sounds from the file; the defaults when it is missing or broken.</summary>
        public static AttackSounds Load()
        {
            string json = TuningFile.ReadOrNull(CombatTuningLoader.SubFolder, FileName, LogTag);
            if (json == null)
            {
                return AttackSounds.Default;
            }
            return AttackSounds.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
