using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Loads <c>StreamingAssets/npc/_scaling.json</c> into <see cref="NpcTuning.Current"/> before
    /// the first scene, or in the browser as soon as the boot content (every <c>_*.json</c>) is
    /// preloaded. Server and clients read the same file, because both derive NPC stats from it.
    /// </summary>
    public static class NpcTuningLoader
    {
        /// <summary>File name of the tuning document, next to <c>_templates.json</c>.</summary>
        public const string FileName = "_scaling.json";

        private const string LogTag = nameof(NpcTuningLoader);

        /// <summary>Reads the file and makes it the settings of the NPC code.</summary>
        public static void Apply()
        {
            NpcTuning.Current = Load();
        }

        /// <summary>Settings from the file; the defaults when it is missing or broken.</summary>
        public static NpcTuning Load()
        {
            string json = TuningFile.ReadOrNull(NpcCatalogLoader.SubFolder, FileName, LogTag);
            if (json == null)
            {
                return NpcTuning.Default;
            }
            return NpcTuning.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
