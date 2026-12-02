using System;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// How the base stats of gear grow with item level and quality: weapon damage from the weapon
    /// model, armour from the armour model and the slot. Immutable; the defaults are
    /// Riftstorm-authored and <c>StreamingAssets/items/_base_stats.json</c> ships exactly those.
    /// </summary>
    public sealed class ItemBaseStatRules
    {
        private const int FallbackItemLevel = 1;
        private const int QualityCount = RarityTiers.MaxQuality - RarityTiers.MinQuality + 1;

        private static readonly float[] s_DefaultQualityFactors = { 0.8f, 1.0f, 1.1f, 1.2f, 1.3f, 1.45f };

        private static ItemBaseStatRules s_Current;

        private readonly float[] m_QualityFactors = new float[QualityCount];

        /// <summary>Rules with the defaults in code; used when no file was loaded.</summary>
        public static ItemBaseStatRules Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>Rules the item code reads; <c>null</c> selects the defaults. Tests assign their own.</summary>
        public static ItemBaseStatRules Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        /// <summary>Share of the model damage a weapon gains per item level above 1.</summary>
        public float DamageGrowthPerLevel { get; }

        /// <summary>Share of the model armour an armour piece gains per item level above 1.</summary>
        public float ArmorGrowthPerLevel { get; }

        /// <summary>Model armour of armour whose model <c>combat/equipment.json</c> does not list.</summary>
        public int UnlistedModelArmor { get; }

        /// <summary>Armour share of a chest piece.</summary>
        public float ChestWeight { get; }

        /// <summary>Armour share of leg armour.</summary>
        public float LegsWeight { get; }

        /// <summary>Armour share of a helm.</summary>
        public float HeadWeight { get; }

        /// <summary>Armour share of gloves.</summary>
        public float HandsWeight { get; }

        /// <summary>Armour share of boots.</summary>
        public float FeetWeight { get; }

        /// <summary>Armour share of a shield, applied to the chest armour of its material.</summary>
        public float ShieldWeight { get; }

        private ItemBaseStatRules(TuningJson json)
        {
            DamageGrowthPerLevel = json.Float("weapons", "damage_growth_per_level", 0.12f, 0f);
            ArmorGrowthPerLevel = json.Float("armor", "armor_growth_per_level", 0.12f, 0f);
            UnlistedModelArmor = json.Int("armor", "unlisted_model_armor", 3, 0);
            for (int index = 0; index < QualityCount; index++)
            {
                string key = "quality_" + (RarityTiers.MinQuality + index);
                m_QualityFactors[index] = json.Float("quality_factor", key, s_DefaultQualityFactors[index], 0f);
            }
            ChestWeight = json.Float("armor_slot_weight", "chest", 1.0f, 0f);
            LegsWeight = json.Float("armor_slot_weight", "legs", 0.8f, 0f);
            HeadWeight = json.Float("armor_slot_weight", "head", 0.6f, 0f);
            HandsWeight = json.Float("armor_slot_weight", "hands", 0.5f, 0f);
            FeetWeight = json.Float("armor_slot_weight", "feet", 0.5f, 0f);
            ShieldWeight = json.Float("armor_slot_weight", "shield", 1.0f, 0f);
            json.WarnUnknownKeys();
        }

        /// <summary>Rules from the text of the base stats file; problems keep the default of that key.</summary>
        /// <param name="json">Text of <c>_base_stats.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static ItemBaseStatRules FromJson(string json, Action<string> warn)
        {
            TuningJson document = TuningJson.Parse(json, warn);
            return document != null ? new ItemBaseStatRules(document) : Default;
        }

        /// <summary>
        /// Item level of a template: its <c>item_level</c> if set, else its <c>required_level</c>,
        /// else 1 (also for <c>null</c>). Base stats and the affix band both follow it.
        /// </summary>
        /// <param name="template">Item template.</param>
        public static int ItemLevel(ItemTemplate template)
        {
            if (template == null)
            {
                return FallbackItemLevel;
            }
            return template.ItemLevel > 0 ? template.ItemLevel
                : template.RequiredLevel > 0 ? template.RequiredLevel
                : FallbackItemLevel;
        }

        /// <summary>Base stat factor of <paramref name="quality"/>; values outside 1..6 are clamped.</summary>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public float QualityFactor(int quality)
        {
            return m_QualityFactors[Math.Clamp(quality, RarityTiers.MinQuality, RarityTiers.MaxQuality) - RarityTiers.MinQuality];
        }

        /// <summary>Armour share of the slot of <paramref name="type"/>; 0 for everything that is no armour.</summary>
        /// <param name="type">Equip type of the item.</param>
        public float SlotWeight(EquipType type) => type switch
        {
            EquipType.Chest => ChestWeight,
            EquipType.Legs => LegsWeight,
            EquipType.Helm => HeadWeight,
            EquipType.Hands => HandsWeight,
            EquipType.Feet => FeetWeight,
            EquipType.Shield => ShieldWeight,
            _ => 0f,
        };

        /// <summary>
        /// Base damage of a weapon item: model damage x (1 + growth x (level - 1)) x quality factor,
        /// rounded, at least 1 for a model that deals damage.
        /// </summary>
        /// <param name="modelDamage">Base damage of the weapon model (<c>combat/weapons.json</c>).</param>
        /// <param name="itemLevel">Item level, from 1.</param>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public int WeaponDamage(int modelDamage, int itemLevel, int quality)
        {
            return Scale(modelDamage, DamageGrowthPerLevel, itemLevel, QualityFactor(quality));
        }

        /// <summary>
        /// Base armour of an armour piece or shield: model armour x slot weight x
        /// (1 + growth x (level - 1)) x quality factor, rounded, at least 1 for a piece with armour.
        /// </summary>
        /// <param name="modelArmor">Armour of the model (<c>combat/equipment.json</c>).</param>
        /// <param name="type">Equip type of the item; decides the slot weight.</param>
        /// <param name="itemLevel">Item level, from 1.</param>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public int Armor(int modelArmor, EquipType type, int itemLevel, int quality)
        {
            return Scale(modelArmor, ArmorGrowthPerLevel, itemLevel, SlotWeight(type) * QualityFactor(quality));
        }

        private static int Scale(int modelValue, float growthPerLevel, int itemLevel, float factor)
        {
            if (modelValue <= 0 || factor <= 0f)
            {
                return 0;
            }
            double scaled = modelValue * (1.0 + (double)growthPerLevel * (Math.Max(itemLevel, 1) - 1)) * factor;
            return Math.Max(1, (int)Math.Round(scaled, MidpointRounding.AwayFromZero));
        }
    }
}
