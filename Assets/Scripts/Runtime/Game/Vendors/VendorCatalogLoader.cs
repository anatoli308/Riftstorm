using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Riftstorm.Core.Content;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Npc;
using Riftstorm.Gameplay.Combat.Spells;
using UnityEngine;

namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// Builds the <see cref="VendorCatalog"/> once per process (lazy static cache, pattern of
    /// <see cref="NpcCatalogLoader"/>) from <c>npc/_vendor_static.json</c> and
    /// <c>npc/_vendor_random.json</c>, each with its optional Riftstorm overlay
    /// (<see cref="SpellDataOverlay.OverlayPath"/>): overlay rows are added, a row with an exported
    /// key replaces it. Also holds the gear pool the server rolls stock from.
    /// </summary>
    public static class VendorCatalogLoader
    {
        /// <summary>File name of the fixed goods.</summary>
        public const string StaticFileName = "_vendor_static.json";

        /// <summary>File name of the rolled gear rows.</summary>
        public const string RandomFileName = "_vendor_random.json";

        /// <summary>First row key reserved for Riftstorm rows in the overlays.</summary>
        public const int FirstRiftstormEntry = 100000;

        private const string LogTag = nameof(VendorCatalogLoader);
        private const string CommentPrefix = "_";

        private static VendorCatalog s_Catalog;
        private static VendorGearPool s_GearPool;

        /// <summary>Catalog of the shipped data; built on first use.</summary>
        public static VendorCatalog Current => s_Catalog ??= Load();

        /// <summary>Server: generated gear the vendors roll their stock from; built on first use.</summary>
        public static VendorGearPool GearPool => s_GearPool ??= BuildGearPool();

        /// <summary>Drops the caches. For tests and editor reloads.</summary>
        public static void ResetCacheForTesting()
        {
            s_Catalog = null;
            s_GearPool = null;
        }

        /// <summary>Reads both tables with their overlays; a missing or broken table contributes nothing.</summary>
        public static VendorCatalog Load()
        {
            return VendorCatalog.FromTables(ReadTable<VendorStaticRow>(StaticFileName), ReadTable<VendorRandomRow>(RandomFileName));
        }

        private static VendorGearPool BuildGearPool()
        {
            List<ItemTemplate> templates = new(ItemCatalogLoader.AllTemplates.Values);
            return VendorGearPool.Build(templates, LootTablesLoader.Current);
        }

        private static Dictionary<string, T> ReadTable<T>(string fileName)
        {
            string path = Path.Combine(Application.streamingAssetsPath, NpcCatalogLoader.SubFolder, fileName);
            if (!RuntimeContent.FileExists(path))
            {
                Debug.LogWarning($"[{LogTag}] {path} is missing; that part of the vendor goods stays empty.");
                return null;
            }
            string overlayPath = SpellDataOverlay.OverlayPath(path);
            try
            {
                Dictionary<string, T> table = ParseRows<T>(RuntimeContent.ReadAllText(path));
                if (RuntimeContent.FileExists(overlayPath))
                {
                    SpellDataOverlay.Merge(table, ParseRows<T>(RuntimeContent.ReadAllText(overlayPath)));
                }
                return table;
            }
            catch (Exception exception) when (exception is JsonException || exception is IOException)
            {
                Debug.LogError($"[{LogTag}] {path} or its overlay cannot be read: {exception.Message}");
                return null;
            }
        }

        /// <summary>
        /// Rows of a table of the form <c>{ "1": {...} }</c>; keys that start with <c>_</c> are
        /// comments and anything that is not an object is left out.
        /// </summary>
        /// <param name="json">Text of the table or of its overlay.</param>
        public static Dictionary<string, T> ParseRows<T>(string json)
        {
            Dictionary<string, T> rows = new();
            foreach (JProperty property in JObject.Parse(json).Properties())
            {
                if (!property.Name.StartsWith(CommentPrefix, StringComparison.Ordinal) && property.Value is JObject row)
                {
                    rows[property.Name] = row.ToObject<T>();
                }
            }
            return rows;
        }
    }
}
