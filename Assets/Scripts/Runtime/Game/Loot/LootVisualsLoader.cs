using Riftstorm.Core.Configuration;
using Riftstorm.Game.Items;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Loads <c>StreamingAssets/items/_loot_visuals.json</c> on first use and keeps it for the
    /// process. Only clients ask for it; in the browser the file belongs to the preloaded boot
    /// content (every <c>_*.json</c>).
    /// </summary>
    public static class LootVisualsLoader
    {
        /// <summary>File name of the mapping, next to the item templates.</summary>
        public const string FileName = "_loot_visuals.json";

        private const string LogTag = nameof(LootVisualsLoader);

        private static LootVisuals s_Current;

        /// <summary>The mapping from the file; fallback only when the file is missing or broken.</summary>
        public static LootVisuals Current => s_Current ??= Load();

        /// <summary>Reads the file again on the next access. For tests.</summary>
        public static void ResetCacheForTesting()
        {
            s_Current = null;
        }

        private static LootVisuals Load()
        {
            string json = TuningFile.ReadOrNull(ItemCatalogLoader.SubFolder, FileName, LogTag);
            if (json == null)
            {
                return new LootVisuals();
            }
            return LootVisuals.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }
    }
}
