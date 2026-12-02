using Riftstorm.Core.Configuration;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Loads <c>StreamingAssets/items/_armor_visuals.json</c> on first use and keeps it for the
    /// process. Only clients ask for it; in the browser the file belongs to the preloaded boot
    /// content (every <c>_*.json</c>).
    /// </summary>
    public static class ArmorVisualsLoader
    {
        /// <summary>File name of the mapping, next to the item templates.</summary>
        public const string FileName = "_armor_visuals.json";

        private const string LogTag = nameof(ArmorVisualsLoader);

        private static ArmorVisuals s_Current;

        /// <summary>The mapping from the file; empty when the file is missing or broken.</summary>
        public static ArmorVisuals Current => s_Current ??= Load();

        /// <summary>Reads the file again on the next access. For tests.</summary>
        public static void ResetCacheForTesting()
        {
            s_Current = null;
        }

        private static ArmorVisuals Load()
        {
            string json = TuningFile.ReadOrNull(ItemCatalogLoader.SubFolder, FileName, LogTag);
            if (json == null)
            {
                return new ArmorVisuals();
            }
            return ArmorVisuals.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }
    }
}
