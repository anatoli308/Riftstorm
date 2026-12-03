using System;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.Loot
{
    /// <summary>Rank of a killed NPC as the drop rules see it; a boss that is also elite counts as boss.</summary>
    public enum LootRank
    {
        /// <summary>Ordinary NPC.</summary>
        Normal = 0,
        /// <summary>Elite NPC.</summary>
        Elite = 1,
        /// <summary>Boss NPC.</summary>
        Boss = 2,
    }

    /// <summary>
    /// What NPCs drop and how loot behaves on the ground. Immutable; the defaults are
    /// Riftstorm-authored and <c>StreamingAssets/items/_drop_rules.json</c> ships exactly those.
    /// </summary>
    public sealed class DropRules
    {
        /// <summary>Lowest item quality the gear rolls can produce (common).</summary>
        public const int MinGearQuality = 2;

        /// <summary>Highest item quality (legendary).</summary>
        public const int MaxGearQuality = 6;

        private const int RankCount = 3;
        private const int QualityCount = MaxGearQuality - MinGearQuality + 1;

        private static readonly string[] s_RankNames = { "normal", "elite", "boss" };
        private static readonly float[][] s_DefaultQualityWeights =
        {
            new[] { 62f, 28f, 8f, 1.7f, 0.3f },
            new[] { 30f, 45f, 20f, 4f, 1f },
            new[] { 0f, 40f, 40f, 15f, 5f },
        };

        private static DropRules s_Current;

        private readonly int[] m_GearRolls = new int[RankCount];
        private readonly float[] m_GearChancePercent = new float[RankCount];
        private readonly float[] m_PotionChancePercent = new float[RankCount];
        private readonly float[] m_BagChancePercent = new float[RankCount];
        private readonly float[][] m_QualityWeights = new float[RankCount][];

        /// <summary>Rules with the defaults in code; used when no file was loaded.</summary>
        public static DropRules Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>Rules the loot code reads; <c>null</c> selects the defaults. Tests assign their own.</summary>
        public static DropRules Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        // ---- gold ----

        /// <summary>Chance in percent that a kill drops gold.</summary>
        public float GoldChancePercent { get; }

        /// <summary>Gold per NPC level.</summary>
        public float GoldPerLevel { get; }

        /// <summary>Largest random amount added to the level gold (0..this, inclusive).</summary>
        public int GoldRandomExtraMax { get; }

        /// <summary>Gold factor of an elite.</summary>
        public float GoldEliteMultiplier { get; }

        /// <summary>Gold factor of a boss.</summary>
        public float GoldBossMultiplier { get; }

        // ---- gear ----

        /// <summary>Share in percent of gear rolls that yield a weapon; the rest is armor or an accessory.</summary>
        public float WeaponSharePercent { get; }

        /// <summary>Share in percent of the non-weapon rolls that yield an accessory (necklace, belt, ring).</summary>
        public float AccessorySharePercent { get; }

        /// <summary>Chance in percent that the item is one level below the NPC.</summary>
        public float LevelLowerChancePercent { get; }

        /// <summary>Lowest required level of generated gear.</summary>
        public int MinItemLevel { get; }

        /// <summary>Highest required level of generated gear.</summary>
        public int MaxItemLevel { get; }

        // ---- junk ----

        /// <summary>Chance in percent that a kill drops one junk item of the NPC's model.</summary>
        public float JunkChancePercent { get; }

        // ---- bags ----

        /// <summary>Chance in percent that a dropped bag is the next smaller one instead of the largest the NPC level allows.</summary>
        public float BagSmallerChancePercent { get; }

        // ---- ground ----

        /// <summary>Seconds until loot on the ground disappears.</summary>
        public float LifetimeSeconds { get; }

        /// <summary>Seconds a drop is reserved for its owner.</summary>
        public float OwnerReservedSeconds { get; }

        /// <summary>Largest distance in map cells at which a player picks loot up.</summary>
        public float PickupRangeCells { get; }

        /// <summary>Distance in map cells within which gold is picked up without a request.</summary>
        public float AutoPickupGoldRangeCells { get; }

        /// <summary>Largest distance in map cells between a corpse and its drops.</summary>
        public float ScatterCells { get; }

        /// <summary>Most entries on the ground at once; the oldest is removed first.</summary>
        public int MaxItems { get; }

        private DropRules(TuningJson json)
        {
            GoldChancePercent = json.Float("gold", "chance_percent", 70f, 0f, 100f);
            GoldPerLevel = json.Float("gold", "per_level", 2f, 0f);
            GoldRandomExtraMax = json.Int("gold", "random_extra_max", 5, 0);
            GoldEliteMultiplier = json.Float("gold", "elite_multiplier", 3f, 0f);
            GoldBossMultiplier = json.Float("gold", "boss_multiplier", 10f, 0f);

            int[] defaultRolls = { 1, 2, 4 };
            float[] defaultGearChance = { 22f, 60f, 100f };
            float[] defaultPotionChance = { 12f, 30f, 100f };
            float[] defaultBagChance = { 1.5f, 6f, 25f };
            for (int rank = 0; rank < RankCount; rank++)
            {
                string name = s_RankNames[rank];
                m_GearRolls[rank] = json.Int("gear", "rolls_" + name, defaultRolls[rank], 0, 100);
                m_GearChancePercent[rank] = json.Float("gear", "chance_percent_" + name, defaultGearChance[rank], 0f, 100f);
                m_PotionChancePercent[rank] = json.Float("potions", "chance_percent_" + name, defaultPotionChance[rank], 0f, 100f);
                m_BagChancePercent[rank] = json.Float("bags", "chance_percent_" + name, defaultBagChance[rank], 0f, 100f);
                m_QualityWeights[rank] = ReadQualityWeights(json, "gear_quality_weights_" + name, s_DefaultQualityWeights[rank]);
            }
            WeaponSharePercent = json.Float("gear", "weapon_share_percent", 30f, 0f, 100f);
            AccessorySharePercent = json.Float("gear", "accessory_share_percent_of_armor", 15f, 0f, 100f);
            LevelLowerChancePercent = json.Float("gear", "level_lower_chance_percent", 25f, 0f, 100f);
            MinItemLevel = json.Int("gear", "min_item_level", 1, 1);
            MaxItemLevel = json.Int("gear", "max_item_level", 25, 1);
            if (MinItemLevel > MaxItemLevel)
            {
                json.Warn("gear.min_item_level is above gear.max_item_level; the defaults 1 and 25 stay active");
                MinItemLevel = 1;
                MaxItemLevel = 25;
            }

            JunkChancePercent = json.Float("junk", "chance_percent", 30f, 0f, 100f);
            BagSmallerChancePercent = json.Float("bags", "smaller_bag_chance_percent", 35f, 0f, 100f);

            LifetimeSeconds = json.PositiveFloat("ground", "lifetime_seconds", 180f);
            OwnerReservedSeconds = json.Float("ground", "owner_reserved_seconds", 30f, 0f);
            PickupRangeCells = json.PositiveFloat("ground", "pickup_range_cells", 3f);
            AutoPickupGoldRangeCells = json.Float("ground", "auto_pickup_gold_range_cells", 1.5f, 0f);
            ScatterCells = json.Float("ground", "scatter_cells", 1.2f, 0f);
            MaxItems = json.Int("ground", "max_items", 600, 1, 5000);
            json.WarnUnknownKeys();
        }

        /// <summary>Rules from the text of the drop rules file; problems keep the default of that key.</summary>
        /// <param name="json">Text of <c>_drop_rules.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static DropRules FromJson(string json, Action<string> warn)
        {
            TuningJson document = TuningJson.Parse(json, warn);
            return document != null ? new DropRules(document) : Default;
        }

        /// <summary>Gear rolls per kill of an NPC of <paramref name="rank"/>.</summary>
        /// <param name="rank">Rank of the NPC.</param>
        public int GearRolls(LootRank rank) => m_GearRolls[(int)rank];

        /// <summary>Chance in percent that one gear roll drops an item.</summary>
        /// <param name="rank">Rank of the NPC.</param>
        public float GearChancePercent(LootRank rank) => m_GearChancePercent[(int)rank];

        /// <summary>Chance in percent that a kill drops a potion.</summary>
        /// <param name="rank">Rank of the NPC.</param>
        public float PotionChancePercent(LootRank rank) => m_PotionChancePercent[(int)rank];

        /// <summary>Chance in percent that a kill drops a bag.</summary>
        /// <param name="rank">Rank of the NPC.</param>
        public float BagChancePercent(LootRank rank) => m_BagChancePercent[(int)rank];

        /// <summary>Weight of <paramref name="quality"/> among the gear of an NPC of <paramref name="rank"/>.</summary>
        /// <param name="rank">Rank of the NPC.</param>
        /// <param name="quality">Item quality <see cref="MinGearQuality"/>..<see cref="MaxGearQuality"/>.</param>
        public float QualityWeight(LootRank rank, int quality)
        {
            if (quality < MinGearQuality || quality > MaxGearQuality)
            {
                return 0f;
            }
            return m_QualityWeights[(int)rank][quality - MinGearQuality];
        }

        /// <summary>Gold factor of an NPC of <paramref name="rank"/>.</summary>
        /// <param name="rank">Rank of the NPC.</param>
        public float GoldMultiplier(LootRank rank) => rank switch
        {
            LootRank.Boss => GoldBossMultiplier,
            LootRank.Elite => GoldEliteMultiplier,
            _ => 1f,
        };

        private static float[] ReadQualityWeights(TuningJson json, string group, float[] defaults)
        {
            float[] weights = new float[QualityCount];
            float sum = 0f;
            for (int index = 0; index < QualityCount; index++)
            {
                string key = "quality_" + (MinGearQuality + index);
                weights[index] = json.Float(group, key, defaults[index], 0f);
                sum += weights[index];
            }
            if (sum <= 0f)
            {
                json.Warn($"all weights of '{group}' are 0; the defaults stay active");
                return defaults;
            }
            return weights;
        }
    }
}
