using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// One line of <c>items/_loot_visuals.json</c>: the loot sheet for the items that match every
    /// condition the line states. A condition is a text with an optional <c>*</c> at its start
    /// and/or end, compared without case.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class LootVisualRule
    {
        /// <summary>Pattern for <see cref="ItemTemplate.Model"/>; empty = any.</summary>
        [JsonProperty("model")] public string Model;

        /// <summary>Name of an <see cref="Items.EquipType"/> value; empty = any.</summary>
        [JsonProperty("equip_type")] public string EquipType;

        /// <summary>Pattern for <see cref="ItemTemplate.Icon"/>; empty = any.</summary>
        [JsonProperty("icon")] public string Icon;

        /// <summary>Pattern for <see cref="ItemTemplate.Name"/>; empty = any.</summary>
        [JsonProperty("name")] public string Name;

        /// <summary>Loot sheet: file name below <c>StreamingAssets/loot</c> and <c>Art/loot</c> without extension.</summary>
        [JsonProperty("sheet")] public string Sheet;

        private EquipType m_EquipType;
        private bool m_HasEquipType;

        /// <summary>True when the rule can be used: it names a sheet and its equip type is known.</summary>
        public bool IsValid { get; private set; }

        /// <summary>Resolves the equip type name once after loading.</summary>
        /// <param name="warn">Receives a message when the rule is unusable; may be <c>null</c>.</param>
        internal void Prepare(Action<string> warn)
        {
            m_HasEquipType = !string.IsNullOrEmpty(EquipType);
            bool equipKnown = !m_HasEquipType || Enum.TryParse(EquipType, true, out m_EquipType);
            IsValid = equipKnown && !string.IsNullOrEmpty(Sheet);
            if (!IsValid)
            {
                warn?.Invoke($"rule ignored (sheet '{Sheet}', equip_type '{EquipType}')");
            }
        }

        /// <summary>True when <paramref name="template"/> fulfils every stated condition.</summary>
        /// <param name="template">Item template.</param>
        public bool Matches(ItemTemplate template)
        {
            return IsValid
                && (!m_HasEquipType || template.EquipType == m_EquipType)
                && LootVisuals.MatchesPattern(Model, LootVisuals.ModelOf(template))
                && LootVisuals.MatchesPattern(Icon, template.Icon)
                && LootVisuals.MatchesPattern(Name, template.Name);
        }
    }

    /// <summary>One gold tier of <c>items/_loot_visuals.json</c>: amounts below <see cref="Below"/> use <see cref="Sheet"/>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class LootGoldTier
    {
        /// <summary>Exclusive upper bound of the amount; 0 or missing = no bound (last tier).</summary>
        [JsonProperty("below")] public int Below;

        /// <summary>Loot sheet of the tier.</summary>
        [JsonProperty("sheet")] public string Sheet;
    }

    /// <summary>
    /// Maps items and gold to the FLARE loot sheet drawn on the ground. Data comes from
    /// <c>StreamingAssets/items/_loot_visuals.json</c>; the first matching rule wins, anything
    /// unmatched uses <see cref="Fallback"/>.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class LootVisuals
    {
        /// <summary>Sheet when no file, rule or tier applies (FLARE's generic pouch).</summary>
        public const string DefaultFallback = "pouch";

        private const char Wildcard = '*';
        private const string NoModel = "0";

        /// <summary>Sheet of everything no rule matches.</summary>
        [JsonProperty("fallback")] public string Fallback = DefaultFallback;

        /// <summary>Gold tiers in ascending order of <see cref="LootGoldTier.Below"/>.</summary>
        [JsonProperty("gold")] public List<LootGoldTier> Gold = new();

        /// <summary>Item rules in priority order.</summary>
        [JsonProperty("rules")] public List<LootVisualRule> Rules = new();

        /// <summary>Mapping from the text of the data file; an empty mapping (fallback only) when it is broken.</summary>
        /// <param name="json">Text of <c>_loot_visuals.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static LootVisuals FromJson(string json, Action<string> warn)
        {
            LootVisuals visuals = null;
            try
            {
                visuals = JsonConvert.DeserializeObject<LootVisuals>(json);
            }
            catch (JsonException exception)
            {
                warn?.Invoke(exception.Message);
            }
            visuals ??= new LootVisuals();
            visuals.Gold ??= new List<LootGoldTier>();
            visuals.Rules ??= new List<LootVisualRule>();
            if (string.IsNullOrEmpty(visuals.Fallback))
            {
                visuals.Fallback = DefaultFallback;
            }
            for (int index = 0; index < visuals.Rules.Count; index++)
            {
                visuals.Rules[index] ??= new LootVisualRule();
                visuals.Rules[index].Prepare(warn);
            }
            return visuals;
        }

        /// <summary>Loot sheet of an item; the fallback for <c>null</c> or an unmatched item.</summary>
        /// <param name="template">Item template.</param>
        public string SheetFor(ItemTemplate template)
        {
            int index = RuleIndexFor(template);
            return index >= 0 ? Rules[index].Sheet : Fallback;
        }

        /// <summary>Index of the first rule that matches <paramref name="template"/>; -1 when none does.</summary>
        /// <param name="template">Item template.</param>
        public int RuleIndexFor(ItemTemplate template)
        {
            if (template == null)
            {
                return -1;
            }
            for (int index = 0; index < Rules.Count; index++)
            {
                if (Rules[index].Matches(template))
                {
                    return index;
                }
            }
            return -1;
        }

        /// <summary>Loot sheet of a pile of gold: the first tier whose bound lies above <paramref name="amount"/>.</summary>
        /// <param name="amount">Amount of gold.</param>
        public string SheetForGold(int amount)
        {
            for (int index = 0; index < Gold.Count; index++)
            {
                LootGoldTier tier = Gold[index];
                if (tier != null && !string.IsNullOrEmpty(tier.Sheet) && (tier.Below <= 0 || amount < tier.Below))
                {
                    return tier.Sheet;
                }
            }
            return Fallback;
        }

        /// <summary>Model name of a template; empty when the data has none (<c>null</c> or "0").</summary>
        /// <param name="template">Item template.</param>
        internal static string ModelOf(ItemTemplate template)
        {
            return template.Model == NoModel ? string.Empty : template.Model;
        }

        /// <summary>
        /// Compares <paramref name="value"/> with <paramref name="pattern"/> without case. A
        /// <c>*</c> at the start and/or end of the pattern stands for any text; an empty pattern
        /// accepts everything.
        /// </summary>
        /// <param name="pattern">Pattern of a rule.</param>
        /// <param name="value">Value of the item; <c>null</c> counts as empty.</param>
        public static bool MatchesPattern(string pattern, string value)
        {
            if (string.IsNullOrEmpty(pattern))
            {
                return true;
            }
            value ??= string.Empty;
            bool openStart = pattern[0] == Wildcard;
            bool openEnd = pattern.Length > 1 && pattern[pattern.Length - 1] == Wildcard;
            int start = openStart ? 1 : 0;
            int length = pattern.Length - start - (openEnd ? 1 : 0);
            if (length <= 0)
            {
                return value.Length > 0;
            }
            if (openStart && openEnd)
            {
                return value.IndexOf(pattern.Substring(start, length), StringComparison.OrdinalIgnoreCase) >= 0;
            }
            if (value.Length < length || (!openStart && !openEnd && value.Length != length))
            {
                return false;
            }
            int valueStart = openStart ? value.Length - length : 0;
            return string.Compare(value, valueStart, pattern, start, length, StringComparison.OrdinalIgnoreCase) == 0;
        }
    }
}
