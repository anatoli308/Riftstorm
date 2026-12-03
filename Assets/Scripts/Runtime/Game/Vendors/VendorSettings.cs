using System;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// Tuning of interaction and trade with NPC vendors. Immutable;
    /// <c>StreamingAssets/npc/_vendor_rules.json</c> ships exactly the defaults in code. Server and
    /// clients read the same file: the server rolls stock and validates with it, clients show
    /// prices and the interaction range.
    /// </summary>
    public sealed class VendorSettings
    {
        /// <summary>Value of <c>armor_preference</c> in a random row that asks for cloth.</summary>
        public const int ClothPreference = 1;

        /// <summary>Value of <c>armor_preference</c> in a random row that asks for mail and plate.</summary>
        public const int HeavyPreference = 2;

        /// <summary>Value of <c>armor_preference</c> in a random row that asks for leather (Riftstorm rows).</summary>
        public const int LightPreference = 3;

        private const string InteractionGroup = "interaction";
        private const string StockGroup = "stock";
        private const string QualityGroup = "quality";
        private const string PriceGroup = "prices";
        private const string BuybackGroup = "buyback";
        private const string ArmorGroup = "armor_preference";
        private const float MaxRangeCells = 100f;
        private const int MaxRandomSlotLimit = 96;
        private const int MaxLevel = 100;
        private const float MaxFactor = 1000f;
        private const int MaxBuybackSlots = 40;

        private static readonly int[] s_NoTypes = Array.Empty<int>();
        private static VendorSettings s_Current;

        private readonly int[] m_ClothTypes;
        private readonly int[] m_HeavyTypes;
        private readonly int[] m_LightTypes;

        /// <summary>Settings with the defaults in code; used when no file was loaded.</summary>
        public static VendorSettings Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>Settings the vendor code reads; <c>null</c> selects the defaults. Tests assign their own.</summary>
        public static VendorSettings Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        /// <summary>Largest distance in map cells at which a player can interact with an NPC.</summary>
        public float InteractRangeCells { get; }

        /// <summary>Cells the server allows beyond <see cref="InteractRangeCells"/>, against positions that differ by latency.</summary>
        public float ServerRangeToleranceCells { get; }

        /// <summary>Seconds after which the rolled stock of every vendor is replaced.</summary>
        public float RestockSeconds { get; }

        /// <summary>Most rolled items a vendor shows; further random rows of the NPC are left out.</summary>
        public int MaxRandomSlots { get; }

        /// <summary>Levels below the buyer's level that rolled items of rows without a level band may have.</summary>
        public int LevelBandBelow { get; }

        /// <summary>Levels above the buyer's level that rolled items of rows without a level band may have.</summary>
        public int LevelBandAbove { get; }

        /// <summary>True when rows with their own level band follow the buyer's level as well.</summary>
        public bool BandedRowsFollowBuyer { get; }

        /// <summary>Lowest item level of rolled stock.</summary>
        public int MinItemLevel { get; }

        /// <summary>Highest item level of rolled stock.</summary>
        public int MaxItemLevel { get; }

        /// <summary>Factor on the <c>green_chance</c> of a random row.</summary>
        public float GreenChanceFactor { get; }

        /// <summary>Factor on the <c>blue_chance</c> of a random row.</summary>
        public float BlueChanceFactor { get; }

        /// <summary>Factor on the <c>gold_chance</c> of a random row.</summary>
        public float GoldChanceFactor { get; }

        /// <summary>Factor on the <c>purple_chance</c> of a random row.</summary>
        public float PurpleChanceFactor { get; }

        /// <summary>True when the buy price uses the item's <c>buy_cost_ratio</c>; false always uses <see cref="BuyPriceMultiplier"/>.</summary>
        public bool UseItemBuyCostRatio { get; }

        /// <summary>Buy price as a multiple of the sell value for items without <c>buy_cost_ratio</c>.</summary>
        public float BuyPriceMultiplier { get; }

        /// <summary>Share of the sell value a vendor pays.</summary>
        public float SellPriceFactor { get; }

        /// <summary>Percent the sell value grows per rolled modifier of an item.</summary>
        public float AffixValuePercent { get; }

        /// <summary>Value per item level and quality of items without <c>sell_price</c>; 0 = such items cannot be sold.</summary>
        public float UnpricedValuePerLevel { get; }

        /// <summary>Number of sold items a player can buy back; 0 switches buy-back off.</summary>
        public int BuybackSlots { get; }

        private VendorSettings(TuningJson json)
        {
            InteractRangeCells = json.PositiveFloat(InteractionGroup, "interact_range_cells", 4f, MaxRangeCells);
            ServerRangeToleranceCells = json.Float(InteractionGroup, "server_range_tolerance_cells", 1f, 0f, MaxRangeCells);

            RestockSeconds = json.Float(StockGroup, "restock_seconds", 600f, 10f);
            MaxRandomSlots = json.Int(StockGroup, "max_random_slots", 24, 1, MaxRandomSlotLimit);
            LevelBandBelow = json.Int(StockGroup, "level_band_below", 2, 0, MaxLevel);
            LevelBandAbove = json.Int(StockGroup, "level_band_above", 1, 0, MaxLevel);
            BandedRowsFollowBuyer = json.Bool(StockGroup, "banded_rows_follow_buyer", false);
            MinItemLevel = json.Int(StockGroup, "min_item_level", 1, 1, MaxLevel);
            int maxItemLevel = json.Int(StockGroup, "max_item_level", 25, 1, MaxLevel);
            if (maxItemLevel < MinItemLevel)
            {
                json.Warn("stock.max_item_level is below stock.min_item_level; the minimum is used for both");
                maxItemLevel = MinItemLevel;
            }
            MaxItemLevel = maxItemLevel;

            GreenChanceFactor = json.Float(QualityGroup, "green_chance_factor", 1f, 0f, MaxFactor);
            BlueChanceFactor = json.Float(QualityGroup, "blue_chance_factor", 1f, 0f, MaxFactor);
            GoldChanceFactor = json.Float(QualityGroup, "gold_chance_factor", 1f, 0f, MaxFactor);
            PurpleChanceFactor = json.Float(QualityGroup, "purple_chance_factor", 1f, 0f, MaxFactor);

            UseItemBuyCostRatio = json.Bool(PriceGroup, "use_item_buy_cost_ratio", true);
            BuyPriceMultiplier = json.PositiveFloat(PriceGroup, "buy_price_multiplier", 4f, MaxFactor);
            SellPriceFactor = json.Float(PriceGroup, "sell_price_factor", 1f, 0f, MaxFactor);
            AffixValuePercent = json.Float(PriceGroup, "affix_value_percent", 10f, 0f, MaxFactor);
            UnpricedValuePerLevel = json.Float(PriceGroup, "unpriced_value_per_level", 0f, 0f, MaxFactor);

            BuybackSlots = json.Int(BuybackGroup, "slots", 12, 0, MaxBuybackSlots);

            m_ClothTypes = json.IntList(ArmorGroup, "cloth", new[] { 1, 12, 13, 14, 15 }, 1);
            m_HeavyTypes = json.IntList(ArmorGroup, "heavy", new[] { 5, 6, 7, 8, 9, 10, 11 }, 1);
            m_LightTypes = json.IntList(ArmorGroup, "light", new[] { 2, 3, 4 }, 1);
            json.WarnUnknownKeys();
        }

        /// <summary>Settings from the text of the rules file; problems keep the default of that key.</summary>
        /// <param name="json">Text of <c>_vendor_rules.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static VendorSettings FromJson(string json, Action<string> warn)
        {
            TuningJson document = TuningJson.Parse(json, warn);
            return document != null ? new VendorSettings(document) : Default;
        }

        /// <summary>
        /// Values of <c>armor_type</c> an <c>armor_preference</c> stands for; empty for 0 and unknown
        /// values, which accept every armour.
        /// </summary>
        /// <param name="armorPreference">Value of a random row.</param>
        public int[] ArmorTypes(int armorPreference) => armorPreference switch
        {
            ClothPreference => m_ClothTypes,
            HeavyPreference => m_HeavyTypes,
            LightPreference => m_LightTypes,
            _ => s_NoTypes,
        };
    }
}
