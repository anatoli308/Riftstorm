using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Armour value of each armour model from <c>StreamingAssets/combat/equipment.json</c>
    /// (<c>{ "equipment": [ { "id": "plate_cuirass", "armor": 8, ... } ] }</c>). Loaded on first
    /// use once content is readable; in the browser the file belongs to the boot content.
    /// </summary>
    public sealed class ArmorModelCatalog
    {
        /// <summary>Folder of the file below <c>StreamingAssets</c>.</summary>
        public const string SubFolder = "combat";

        /// <summary>File name of the armour models.</summary>
        public const string FileName = "equipment.json";

        /// <summary>Path of the file relative to <c>StreamingAssets</c>, as the content index writes it.</summary>
        public const string RelativePath = SubFolder + "/" + FileName;

        private static readonly ArmorModelCatalog s_Empty = new();
        private static ArmorModelCatalog s_Current;

        private readonly Dictionary<string, int> m_ArmorByModel = new(StringComparer.Ordinal);

        /// <summary>The catalog of the shipped file; empty while content is not readable or when the file is broken.</summary>
        public static ArmorModelCatalog Current
        {
            get
            {
                if (s_Current == null && RuntimeContent.IsReady)
                {
                    s_Current = FromJson(TuningFile.ReadOrNull(SubFolder, FileName, nameof(ArmorModelCatalog)));
                }
                return s_Current ?? s_Empty;
            }
        }

        /// <summary>Number of models with an armour value.</summary>
        public int Count => m_ArmorByModel.Count;

        /// <summary>Reads the file again on the next access. For tests.</summary>
        public static void ResetCacheForTesting()
        {
            s_Current = null;
        }

        /// <summary>Catalog from the text of <c>equipment.json</c>; empty for <c>null</c> or broken text.</summary>
        /// <param name="json">Text of the file.</param>
        public static ArmorModelCatalog FromJson(string json)
        {
            ArmorModelCatalog catalog = new();
            if (string.IsNullOrWhiteSpace(json))
            {
                return catalog;
            }
            try
            {
                if (JToken.Parse(json) is not JObject root || root["equipment"] is not JArray entries)
                {
                    return catalog;
                }
                foreach (JToken entry in entries)
                {
                    string id = (string)entry["id"];
                    JToken armor = entry["armor"];
                    if (!string.IsNullOrEmpty(id) && armor != null && armor.Type == JTokenType.Integer)
                    {
                        catalog.m_ArmorByModel[id] = (int)armor;
                    }
                }
            }
            catch (JsonException)
            {
                catalog.m_ArmorByModel.Clear();
            }
            return catalog;
        }

        /// <summary>Armour of <paramref name="model"/>; <c>false</c> when the file does not list it.</summary>
        /// <param name="model">Model of an armour item, e.g. <c>plate_cuirass</c>.</param>
        /// <param name="armor">Armour value of the model.</param>
        public bool TryGetArmor(string model, out int armor)
        {
            armor = 0;
            return !string.IsNullOrEmpty(model) && m_ArmorByModel.TryGetValue(model, out armor);
        }
    }
}
