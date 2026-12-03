using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Riftstorm.Core.Content;
using Riftstorm.Game.Items;
using Riftstorm.Game.Npc;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Builds the <see cref="LootTables"/> from the shipped files once per process (lazy static
    /// cache, pattern of <see cref="ItemCatalogLoader"/>): generated gear from the item templates,
    /// <c>items/_material_chance_armor.json</c>, <c>items/_material_chance_weapon.json</c>,
    /// <c>items/_potions_worldloot.json</c>, <c>items/_loot.json</c> with the optional Riftstorm
    /// rows of <c>items/_loot_riftstorm.json</c> (added, never replacing) and
    /// <c>npc/_models_junkloot.json</c>. Rows that name an item without template are left out.
    /// </summary>
    public static class LootTablesLoader
    {
        /// <summary>File name of the exported custom loot rows.</summary>
        public const string CustomLootFile = "_loot.json";

        /// <summary>File name of the Riftstorm custom loot rows; the export stays re-creatable.</summary>
        public const string CustomLootOverlayFile = "_loot_riftstorm.json";

        private const string LogTag = nameof(LootTablesLoader);
        private const string ArmorChanceFile = "_material_chance_armor.json";
        private const string WeaponChanceFile = "_material_chance_weapon.json";
        private const string PotionsFile = "_potions_worldloot.json";
        private const string JunkFile = "_models_junkloot.json";

        private static LootTables s_Tables;

        /// <summary>Tables of the shipped data; built on first use.</summary>
        public static LootTables Current => s_Tables ??= Build();

        /// <summary>Drops the cache. For tests and editor reloads.</summary>
        public static void ResetCacheForTesting()
        {
            s_Tables = null;
        }

        private static LootTables Build()
        {
            LootTables tables = new();
            IReadOnlyDictionary<int, ItemTemplate> templates = ItemCatalogLoader.AllTemplates;
            foreach (KeyValuePair<int, ItemTemplate> pair in templates)
            {
                tables.AddGear(pair.Value);
                tables.AddBag(pair.Key, pair.Value.RequiredLevel, InventorySettings.Current.BagSize(pair.Value));
            }
            foreach (JObject row in ReadRows(ItemCatalogLoader.SubFolder, ArmorChanceFile))
            {
                tables.AddArmorWeight(Int(row, "level"), Int(row, "armor_type"), Float(row, "chance"));
            }
            foreach (JObject row in ReadRows(ItemCatalogLoader.SubFolder, WeaponChanceFile))
            {
                tables.AddWeaponWeight(Int(row, "level"), Int(row, "weapon_material"), Float(row, "chance"));
            }
            foreach (JObject row in ReadRows(ItemCatalogLoader.SubFolder, PotionsFile))
            {
                if (templates.TryGetValue(Int(row, "item_entry"), out ItemTemplate potion))
                {
                    tables.AddPotion(potion.Entry, potion.RequiredLevel);
                }
            }
            foreach (JObject row in ReadRows(NpcCatalogLoader.SubFolder, JunkFile))
            {
                int item = Int(row, "item_entry");
                if (templates.ContainsKey(item))
                {
                    tables.AddJunk(Int(row, "model_id"), item);
                }
            }
            AddCustomRows(tables, templates, ReadRows(ItemCatalogLoader.SubFolder, CustomLootFile));
            AddCustomRows(tables, templates, ReadRows(ItemCatalogLoader.SubFolder, CustomLootOverlayFile, optional: true));
            return tables;
        }

        private static void AddCustomRows(LootTables tables, IReadOnlyDictionary<int, ItemTemplate> templates, List<JObject> rows)
        {
            foreach (JObject row in rows)
            {
                int item = Int(row, "item");
                bool hasCondition = Int(row, "condition1") != 0 || Int(row, "condition2") != 0;
                if (hasCondition || templates.ContainsKey(item))
                {
                    CustomLootRow lootRow = new(item, Float(row, "chance"), Int(row, "count_min"), Int(row, "count_max"));
                    tables.AddCustomRow(Int(row, "lootId"), lootRow, hasCondition);
                }
            }
        }

        /// <summary>Rows of a file that is either a list of objects or an object of objects.</summary>
        private static List<JObject> ReadRows(string subFolder, string fileName, bool optional = false)
        {
            List<JObject> rows = new();
            string path = Path.Combine(Application.streamingAssetsPath, subFolder, fileName);
            if (!RuntimeContent.FileExists(path))
            {
                if (!optional)
                {
                    Debug.LogWarning($"[{LogTag}] {path} is missing; that part of the loot stays empty.");
                }
                return rows;
            }
            try
            {
                JToken root = JToken.Parse(RuntimeContent.ReadAllText(path));
                IEnumerable<JToken> tokens = root is JObject table ? table.PropertyValues() : root.Children();
                foreach (JToken token in tokens)
                {
                    if (token is JObject row)
                    {
                        rows.Add(row);
                    }
                }
            }
            catch (Exception exception) when (exception is JsonException || exception is IOException)
            {
                Debug.LogError($"[{LogTag}] {path} cannot be read: {exception.Message}");
            }
            return rows;
        }

        private static int Int(JObject row, string key)
        {
            JToken token = row[key];
            return token != null && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float) ? (int)token : 0;
        }

        private static float Float(JObject row, string key)
        {
            JToken token = row[key];
            return token != null && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float) ? (float)token : 0f;
        }
    }
}
