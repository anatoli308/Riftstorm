using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Riftstorm.Game.Items
{
    /// <summary>Body layer of the player character that an armour piece replaces.</summary>
    public enum ArmorLayer
    {
        /// <summary>No body layer (weapons, jewellery, belts).</summary>
        None = 0,
        /// <summary>Torso.</summary>
        Chest = 1,
        /// <summary>Legs.</summary>
        Legs = 2,
        /// <summary>Feet.</summary>
        Feet = 3,
        /// <summary>Hands.</summary>
        Hands = 4,
        /// <summary>Head; a helmet replaces the bare head.</summary>
        Head = 5,
    }

    /// <summary>One model of <c>items/_armor_visuals.json</c>: the layer it covers and the atlas it shows.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class ArmorVisualEntry
    {
        /// <summary>Name of an <see cref="ArmorLayer"/> value.</summary>
        [JsonProperty("layer")] public string Layer;

        /// <summary>Atlas file name without extension inside the player's gender folder.</summary>
        [JsonProperty("atlas")] public string Atlas;
    }

    /// <summary>
    /// Maps the <c>model</c> of an armour item to the body layer it replaces and the FLARE atlas
    /// of that layer. Data comes from <c>StreamingAssets/items/_armor_visuals.json</c>; the atlas
    /// names are the same in every gender folder (<c>player_male</c>, <c>player_female</c>).
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class ArmorVisuals
    {
        private const string NoModel = "0";

        private readonly Dictionary<string, ArmorLayer> m_ModelLayers = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ArmorLayer> m_BodyLayers = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Default body atlases (bare body parts and heads) and the layer each one fills.</summary>
        [JsonProperty("body")] public Dictionary<string, string> Body = new();

        /// <summary>Armour models by the <c>model</c> value of the item data.</summary>
        [JsonProperty("models")] public Dictionary<string, ArmorVisualEntry> Models = new();

        /// <summary>Mapping from the text of the data file; an empty mapping when it is broken.</summary>
        /// <param name="json">Text of <c>_armor_visuals.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static ArmorVisuals FromJson(string json, Action<string> warn)
        {
            ArmorVisuals visuals = null;
            try
            {
                visuals = JsonConvert.DeserializeObject<ArmorVisuals>(json);
            }
            catch (JsonException exception)
            {
                warn?.Invoke(exception.Message);
            }
            visuals ??= new ArmorVisuals();
            visuals.Body ??= new Dictionary<string, string>();
            visuals.Models ??= new Dictionary<string, ArmorVisualEntry>();
            visuals.Prepare(warn);
            return visuals;
        }

        /// <summary>Body layer that the items of an equipment slot cover; <see cref="ArmorLayer.None"/> for the others.</summary>
        /// <param name="slot">Equipment slot.</param>
        public static ArmorLayer LayerOfSlot(EquipSlot slot)
        {
            return slot switch
            {
                EquipSlot.Chest => ArmorLayer.Chest,
                EquipSlot.Legs => ArmorLayer.Legs,
                EquipSlot.Boots => ArmorLayer.Feet,
                EquipSlot.Hands => ArmorLayer.Hands,
                EquipSlot.Helm => ArmorLayer.Head,
                _ => ArmorLayer.None,
            };
        }

        /// <summary>Layer and atlas of an armour model.</summary>
        /// <param name="model">Value of <see cref="ItemTemplate.Model"/>.</param>
        /// <param name="layer">Body layer the model replaces.</param>
        /// <param name="atlas">Atlas name inside the gender folder.</param>
        /// <returns><c>false</c> for an empty or unknown model.</returns>
        public bool TryResolve(string model, out ArmorLayer layer, out string atlas)
        {
            layer = ArmorLayer.None;
            atlas = null;
            if (string.IsNullOrEmpty(model) || model == NoModel || !m_ModelLayers.TryGetValue(model, out layer))
            {
                return false;
            }
            atlas = Models[model].Atlas;
            return true;
        }

        /// <summary>Layer a default body atlas (e.g. <c>default_chest</c>, <c>head_short</c>) fills; None when it is not listed.</summary>
        /// <param name="atlasName">Atlas name of a body layer.</param>
        public ArmorLayer LayerOfBodyAtlas(string atlasName)
        {
            return !string.IsNullOrEmpty(atlasName) && m_BodyLayers.TryGetValue(atlasName, out ArmorLayer layer)
                ? layer
                : ArmorLayer.None;
        }

        private void Prepare(Action<string> warn)
        {
            Models = new Dictionary<string, ArmorVisualEntry>(Models, StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, ArmorVisualEntry> pair in Models)
            {
                ArmorVisualEntry entry = pair.Value;
                if (entry != null && !string.IsNullOrEmpty(entry.Atlas) && TryParseLayer(entry.Layer, out ArmorLayer layer))
                {
                    m_ModelLayers[pair.Key] = layer;
                }
                else
                {
                    warn?.Invoke($"model '{pair.Key}' ignored (layer '{entry?.Layer}', atlas '{entry?.Atlas}')");
                }
            }
            foreach (KeyValuePair<string, string> pair in Body)
            {
                if (TryParseLayer(pair.Value, out ArmorLayer layer))
                {
                    m_BodyLayers[pair.Key] = layer;
                }
                else
                {
                    warn?.Invoke($"body atlas '{pair.Key}' ignored (layer '{pair.Value}')");
                }
            }
        }

        private static bool TryParseLayer(string name, out ArmorLayer layer)
        {
            return Enum.TryParse(name, true, out layer) && layer != ArmorLayer.None && Enum.IsDefined(typeof(ArmorLayer), layer);
        }
    }
}
