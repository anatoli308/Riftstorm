using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using Riftstorm.Game.Items;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Loads <c>StreamingAssets/items/_drop_rules.json</c> into <see cref="DropRules.Current"/> before
    /// the first scene, or in the browser as soon as the boot content (every <c>_*.json</c>) is
    /// preloaded. Clients read it too: the pickup range decides what the UI offers.
    /// </summary>
    public static class DropRulesLoader
    {
        /// <summary>File name of the drop rules, next to the item templates.</summary>
        public const string FileName = "_drop_rules.json";

        private const string LogTag = nameof(DropRulesLoader);

        /// <summary>Reads the file and makes it the rules of the loot code.</summary>
        public static void Apply()
        {
            DropRules.Current = Load();
        }

        /// <summary>Rules from the file; the defaults when it is missing or broken.</summary>
        public static DropRules Load()
        {
            string json = TuningFile.ReadOrNull(ItemCatalogLoader.SubFolder, FileName, LogTag);
            if (json == null)
            {
                return DropRules.Default;
            }
            return DropRules.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
