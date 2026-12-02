using System;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.Items
{
    /// <summary>What one item quality rolls: its display name and the number of modifiers.</summary>
    public readonly struct RarityTier
    {
        /// <summary>Display name of the quality, e.g. "Magic".</summary>
        public readonly string Name;

        /// <summary>Fewest modifiers an item of this quality rolls.</summary>
        public readonly int MinAffixes;

        /// <summary>Most modifiers an item of this quality rolls.</summary>
        public readonly int MaxAffixes;

        /// <summary>Most prefixes among the modifiers.</summary>
        public readonly int MaxPrefixes;

        /// <summary>Most suffixes among the modifiers.</summary>
        public readonly int MaxSuffixes;

        /// <summary>Creates a tier from its values.</summary>
        public RarityTier(string name, int minAffixes, int maxAffixes, int maxPrefixes, int maxSuffixes)
        {
            Name = name;
            MinAffixes = minAffixes;
            MaxAffixes = maxAffixes;
            MaxPrefixes = maxPrefixes;
            MaxSuffixes = maxSuffixes;
        }
    }

    /// <summary>
    /// The rarity tiers of item qualities 1..6: name and modifier counts. Immutable; the defaults
    /// are Riftstorm-authored and <c>StreamingAssets/items/_rarity.json</c> ships exactly those.
    /// </summary>
    public sealed class RarityTiers
    {
        /// <summary>Lowest item quality (junk).</summary>
        public const int MinQuality = ItemQuality.Junk;

        /// <summary>Highest item quality (legendary).</summary>
        public const int MaxQuality = ItemQuality.Legendary;

        private static readonly RarityTier[] s_Defaults =
        {
            new("Junk", 0, 0, 0, 0),
            new("Normal", 0, 0, 0, 0),
            new("Magic", 1, 2, 1, 1),
            new("Rare", 3, 4, 3, 3),
            new("Epic", 4, 5, 3, 3),
            new("Legendary", 6, 6, 3, 3),
        };

        private static RarityTiers s_Current;

        private readonly RarityTier[] m_Tiers = new RarityTier[MaxQuality - MinQuality + 1];

        /// <summary>Tiers with the defaults in code; used when no file was loaded.</summary>
        public static RarityTiers Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>Tiers the item code reads; <c>null</c> selects the defaults. Tests assign their own.</summary>
        public static RarityTiers Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        private RarityTiers(TuningJson json)
        {
            for (int index = 0; index < m_Tiers.Length; index++)
            {
                m_Tiers[index] = ReadTier(json, "quality_" + (MinQuality + index), s_Defaults[index]);
            }
            json.WarnUnknownKeys();
        }

        /// <summary>Tiers from the text of the rarity file; problems keep the default of that key.</summary>
        /// <param name="json">Text of <c>_rarity.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static RarityTiers FromJson(string json, Action<string> warn)
        {
            TuningJson document = TuningJson.Parse(json, warn);
            return document != null ? new RarityTiers(document) : Default;
        }

        /// <summary>Tier of <paramref name="quality"/>; values outside 1..6 are clamped.</summary>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public RarityTier Of(int quality)
        {
            return m_Tiers[Math.Clamp(quality, MinQuality, MaxQuality) - MinQuality];
        }

        /// <summary>Display name of <paramref name="quality"/>.</summary>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public string Name(int quality) => Of(quality).Name;

        private static RarityTier ReadTier(TuningJson json, string group, RarityTier fallback)
        {
            string name = json.Text(group, "name", fallback.Name);
            int min = json.Int(group, "min_affixes", fallback.MinAffixes, 0, RarityRules.MaxAffixSlots);
            int max = json.Int(group, "max_affixes", fallback.MaxAffixes, 0, RarityRules.MaxAffixSlots);
            int prefixes = json.Int(group, "max_prefixes", fallback.MaxPrefixes, 0, RarityRules.MaxPrefixSlots);
            int suffixes = json.Int(group, "max_suffixes", fallback.MaxSuffixes, 0, RarityRules.MaxSuffixSlots);
            if (min > max || max > prefixes + suffixes)
            {
                json.Warn($"'{group}': min_affixes must not exceed max_affixes, and max_affixes not max_prefixes + max_suffixes; the defaults of the tier stay active");
                return new RarityTier(name, fallback.MinAffixes, fallback.MaxAffixes, fallback.MaxPrefixes, fallback.MaxSuffixes);
            }
            return new RarityTier(name, min, max, prefixes, suffixes);
        }
    }
}
