using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Loads <c>StreamingAssets/items/_rarity.json</c> into <see cref="RarityTiers.Current"/>,
    /// <c>_base_stats.json</c> into <see cref="ItemBaseStatRules.Current"/> and <c>_inventory.json</c>
    /// into <see cref="InventorySettings.Current"/> before the first scene, or in the browser as soon
    /// as the boot content (every <c>_*.json</c>) is preloaded. Server and clients read all three:
    /// the server rolls and validates with them, clients show names, base lines and bag sections.
    /// </summary>
    public static class ItemRulesLoader
    {
        /// <summary>File name of the rarity tiers, next to the item templates.</summary>
        public const string RarityFileName = "_rarity.json";

        /// <summary>File name of the base stat rules, next to the item templates.</summary>
        public const string BaseStatsFileName = "_base_stats.json";

        /// <summary>File name of the inventory size settings, next to the item templates.</summary>
        public const string InventoryFileName = "_inventory.json";

        private const string LogTag = nameof(ItemRulesLoader);

        /// <summary>Reads the files and makes them the rules of the item code.</summary>
        public static void Apply()
        {
            RarityTiers.Current = LoadRarity();
            ItemBaseStatRules.Current = LoadBaseStats();
            InventorySettings.Current = LoadInventory();
        }

        /// <summary>Inventory settings from the file; the defaults when it is missing or broken.</summary>
        public static InventorySettings LoadInventory()
        {
            string json = TuningFile.ReadOrNull(ItemCatalogLoader.SubFolder, InventoryFileName, LogTag);
            return json == null
                ? InventorySettings.Default
                : InventorySettings.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {InventoryFileName}: {message}"));
        }

        /// <summary>Tiers from the file; the defaults when it is missing or broken.</summary>
        public static RarityTiers LoadRarity()
        {
            string json = TuningFile.ReadOrNull(ItemCatalogLoader.SubFolder, RarityFileName, LogTag);
            return json == null
                ? RarityTiers.Default
                : RarityTiers.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {RarityFileName}: {message}"));
        }

        /// <summary>Base stat rules from the file; the defaults when it is missing or broken.</summary>
        public static ItemBaseStatRules LoadBaseStats()
        {
            string json = TuningFile.ReadOrNull(ItemCatalogLoader.SubFolder, BaseStatsFileName, LogTag);
            return json == null
                ? ItemBaseStatRules.Default
                : ItemBaseStatRules.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {BaseStatsFileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
