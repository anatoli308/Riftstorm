using System;
using System.Collections.Generic;
using Riftstorm.Game.Npc;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Loot
{
    /// <summary>Source of the random numbers of a drop roll; seedable so rolls can be repeated.</summary>
    public abstract class DropRandom
    {
        /// <summary>Next number in [0, 1).</summary>
        public abstract double NextUnit();

        /// <summary>True with a chance of <paramref name="percent"/> percent; 100 always, 0 never.</summary>
        public bool Chance(float percent) => NextUnit() * 100.0 < percent;

        /// <summary>Whole number in <paramref name="min"/>..<paramref name="max"/>, both inclusive.</summary>
        public int Range(int min, int max)
        {
            if (max <= min)
            {
                return min;
            }
            int value = min + (int)(NextUnit() * (max - min + 1));
            return value > max ? max : value;
        }

        /// <summary>Index in 0..<paramref name="count"/> - 1.</summary>
        public int Index(int count) => Range(0, count - 1);
    }

    /// <summary><see cref="DropRandom"/> over <see cref="System.Random"/> with a seed.</summary>
    public sealed class SeededDropRandom : DropRandom
    {
        private readonly Random m_Random;

        /// <summary>Creates the source; the same seed yields the same numbers.</summary>
        public SeededDropRandom(int seed)
        {
            m_Random = new Random(seed);
        }

        /// <inheritdoc/>
        public override double NextUnit() => m_Random.NextDouble();
    }

    /// <summary>One result of a drop roll: gold, or a number of one item.</summary>
    public readonly struct LootDrop
    {
        /// <summary>Entry of the item template; 0 for gold.</summary>
        public int ItemEntry { get; }

        /// <summary>Number of items; 0 for gold.</summary>
        public int Count { get; }

        /// <summary>Amount of gold; 0 for an item.</summary>
        public int Gold { get; }

        /// <summary>True when the drop is gold.</summary>
        public bool IsGold => Gold > 0;

        private LootDrop(int itemEntry, int count, int gold)
        {
            ItemEntry = itemEntry;
            Count = count;
            Gold = gold;
        }

        /// <summary>A drop of <paramref name="count"/> items.</summary>
        public static LootDrop OfItem(int itemEntry, int count) => new(itemEntry, count, 0);

        /// <summary>A drop of gold.</summary>
        public static LootDrop OfGold(int amount) => new(0, 0, amount);
    }

    /// <summary>What the drop rules need to know about a killed NPC.</summary>
    public readonly struct NpcLootSource
    {
        /// <summary>Value of a template loot field that leaves the decision to the rules.</summary>
        public const float UseDefault = -1f;

        /// <summary>Level of the NPC.</summary>
        public int Level { get; }

        /// <summary>Rank of the NPC.</summary>
        public LootRank Rank { get; }

        /// <summary>Model id, key of the junk table.</summary>
        public int ModelId { get; }

        /// <summary>Extra roll chances in percent for quality 3, 4, 5 and 6; negative = none.</summary>
        public float GreenChance { get; }

        /// <inheritdoc cref="GreenChance"/>
        public float BlueChance { get; }

        /// <inheritdoc cref="GreenChance"/>
        public float GoldChance { get; }

        /// <inheritdoc cref="GreenChance"/>
        public float PurpleChance { get; }

        /// <summary>Loot id of the custom loot rows; 0 or negative = none.</summary>
        public int CustomLoot { get; }

        /// <summary>Gold factor in percent; negative = none.</summary>
        public float CustomGoldRatio { get; }

        /// <summary>Creates the source from plain values.</summary>
        public NpcLootSource(int level, LootRank rank, int modelId = 0,
            float greenChance = UseDefault, float blueChance = UseDefault, float goldChance = UseDefault,
            float purpleChance = UseDefault, int customLoot = 0, float customGoldRatio = UseDefault)
        {
            Level = level;
            Rank = rank;
            ModelId = modelId;
            GreenChance = greenChance;
            BlueChance = blueChance;
            GoldChance = goldChance;
            PurpleChance = purpleChance;
            CustomLoot = customLoot;
            CustomGoldRatio = customGoldRatio;
        }

        /// <summary>Source of a killed NPC; a template without loot fields leaves everything to the rules.</summary>
        /// <param name="template">Template of the NPC; may be <c>null</c>.</param>
        /// <param name="level">Level of the NPC.</param>
        /// <param name="isElite">True for an elite.</param>
        /// <param name="isBoss">True for a boss; wins over elite.</param>
        public static NpcLootSource From(NpcTemplate template, int level, bool isElite, bool isBoss)
        {
            LootRank rank = isBoss ? LootRank.Boss : isElite ? LootRank.Elite : LootRank.Normal;
            if (template == null)
            {
                return new NpcLootSource(level, rank);
            }
            return new NpcLootSource(level, rank, template.ModelId,
                template.LootGreenChance, template.LootBlueChance, template.LootGoldChance, template.LootPurpleChance,
                template.CustomLoot, template.CustomGoldRatio);
        }
    }

    /// <summary>
    /// Decides what a killed NPC drops. Pure: the same source, tables, rules and random numbers
    /// yield the same drops. Order of the rolls: gold, gear, template quality rolls, potion, junk,
    /// custom loot, bag.
    /// </summary>
    public static class LootRoller
    {
        private const float PercentToFactor = 0.01f;
        private const double PercentScale = 100.0;
        // Qualitaeten ueber dieser profitieren von Magic Find, je Stufe staerker.
        private const int MagicFindBaseQuality = 2;
        private static readonly List<int> s_Potions = new();

        /// <summary>Rolls all drops of one kill.</summary>
        /// <param name="source">Killed NPC.</param>
        /// <param name="tables">Item lookup tables.</param>
        /// <param name="rules">Drop rules.</param>
        /// <param name="random">Random numbers of this kill.</param>
        /// <param name="results">Receives the drops; cleared first.</param>
        /// <param name="magicFind">MagicFind stat of the player the drops are reserved for.</param>
        /// <param name="goldFind">GoldFind stat of that player.</param>
        public static void Roll(in NpcLootSource source, LootTables tables, DropRules rules, DropRandom random,
            List<LootDrop> results, int magicFind = 0, int goldFind = 0)
        {
            results.Clear();
            RollGold(source, rules, random, results, goldFind);
            RollGear(source, tables, rules, random, results, magicFind);
            RollPotion(source, tables, rules, random, results);
            RollJunk(source, tables, rules, random, results);
            RollCustom(source, tables, random, results);
            int bag = BagDropRoll.Roll(source.Level, source.Rank, tables.Bags, rules, random);
            if (bag > 0)
            {
                results.Add(LootDrop.OfItem(bag, 1));
            }
        }

        /// <summary>
        /// Weight of gear quality <paramref name="quality"/> with magic find: qualities 3 and above are
        /// multiplied by <c>1 + magicFind/100 * (quality - 2) / magic_find_quality_divisor</c>, so the
        /// share of every higher quality grows and the highest grows most.
        /// </summary>
        /// <param name="weight">Weight of the drop rules.</param>
        /// <param name="quality">Gear quality.</param>
        /// <param name="magicFind">MagicFind stat; 0 or less changes nothing.</param>
        public static float MagicFindWeight(float weight, int quality, int magicFind)
        {
            if (magicFind <= 0 || quality <= MagicFindBaseQuality)
            {
                return weight;
            }
            float divisor = CombatTuning.Current.Stats.MagicFindQualityDivisor;
            return weight * (1f + (magicFind * PercentToFactor * (quality - MagicFindBaseQuality) / divisor));
        }

        /// <summary>Gold of a drop with gold find: <c>amount x (1 + goldFind/100)</c>, rounded.</summary>
        /// <param name="amount">Gold of the drop.</param>
        /// <param name="goldFind">GoldFind stat; 0 or less changes nothing.</param>
        public static int GoldWithFind(int amount, int goldFind)
        {
            if (amount <= 0 || goldFind <= 0)
            {
                return amount;
            }
            return (int)Math.Round(amount * (1.0 + goldFind / PercentScale), MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Gold of a kill: (per level x level + extra) x rank factor x custom ratio, rounded.
        /// </summary>
        /// <param name="source">Killed NPC.</param>
        /// <param name="rules">Drop rules.</param>
        /// <param name="randomExtra">Random extra, 0..<see cref="DropRules.GoldRandomExtraMax"/>.</param>
        public static int GoldAmount(in NpcLootSource source, DropRules rules, int randomExtra)
        {
            float amount = (rules.GoldPerLevel * Math.Max(0, source.Level) + randomExtra) * rules.GoldMultiplier(source.Rank);
            if (source.CustomGoldRatio >= 0f)
            {
                amount *= source.CustomGoldRatio * PercentToFactor;
            }
            return (int)Math.Round(amount, MidpointRounding.AwayFromZero);
        }

        /// <summary>Item level of a gear drop: the NPC level within the gear levels, sometimes one lower.</summary>
        public static int ItemLevel(int npcLevel, bool oneLower, DropRules rules)
        {
            int level = Math.Clamp(npcLevel, rules.MinItemLevel, rules.MaxItemLevel);
            return oneLower && level > rules.MinItemLevel ? level - 1 : level;
        }

        private static void RollGold(in NpcLootSource source, DropRules rules, DropRandom random, List<LootDrop> results, int goldFind)
        {
            if (!random.Chance(rules.GoldChancePercent))
            {
                return;
            }
            int amount = GoldWithFind(GoldAmount(source, rules, random.Range(0, rules.GoldRandomExtraMax)), goldFind);
            if (amount > 0)
            {
                results.Add(LootDrop.OfGold(amount));
            }
        }

        private static void RollGear(in NpcLootSource source, LootTables tables, DropRules rules, DropRandom random,
            List<LootDrop> results, int magicFind)
        {
            int rolls = rules.GearRolls(source.Rank);
            float chance = rules.GearChancePercent(source.Rank);
            for (int roll = 0; roll < rolls; roll++)
            {
                if (random.Chance(chance))
                {
                    AddGear(source, PickQuality(source.Rank, rules, random, magicFind), tables, rules, random, results);
                }
            }
            RollFixedQuality(source, source.GreenChance, 3, tables, rules, random, results);
            RollFixedQuality(source, source.BlueChance, 4, tables, rules, random, results);
            RollFixedQuality(source, source.GoldChance, 5, tables, rules, random, results);
            RollFixedQuality(source, source.PurpleChance, 6, tables, rules, random, results);
        }

        private static void RollFixedQuality(in NpcLootSource source, float chancePercent, int quality,
            LootTables tables, DropRules rules, DropRandom random, List<LootDrop> results)
        {
            if (chancePercent >= 0f && random.Chance(chancePercent))
            {
                AddGear(source, quality, tables, rules, random, results);
            }
        }

        /// <summary>Quality of one gear drop, picked by the weights of the rank shifted by magic find.</summary>
        public static int PickQuality(LootRank rank, DropRules rules, DropRandom random, int magicFind)
        {
            float total = 0f;
            for (int quality = DropRules.MinGearQuality; quality <= DropRules.MaxGearQuality; quality++)
            {
                total += MagicFindWeight(rules.QualityWeight(rank, quality), quality, magicFind);
            }
            double pick = random.NextUnit() * total;
            for (int quality = DropRules.MinGearQuality; quality < DropRules.MaxGearQuality; quality++)
            {
                pick -= MagicFindWeight(rules.QualityWeight(rank, quality), quality, magicFind);
                if (pick < 0.0)
                {
                    return quality;
                }
            }
            return DropRules.MaxGearQuality;
        }

        private static void AddGear(in NpcLootSource source, int quality, LootTables tables, DropRules rules,
            DropRandom random, List<LootDrop> results)
        {
            int level = ItemLevel(source.Level, random.Chance(rules.LevelLowerChancePercent), rules);
            GearKind kind = random.Chance(rules.WeaponSharePercent) ? GearKind.Weapon
                : random.Chance(rules.AccessorySharePercent) ? GearKind.Accessory
                : GearKind.Armor;
            int material = kind switch
            {
                GearKind.Weapon => PickWeighted(tables.WeaponWeights(level), random),
                GearKind.Armor => PickWeighted(tables.ArmorWeights(level), random),
                _ => 0,
            };
            IReadOnlyList<int> candidates = tables.Gear(level, quality, kind, material);
            if (candidates.Count == 0 && material != 0)
            {
                candidates = tables.Gear(level, quality, kind, 0);
            }
            if (candidates.Count > 0)
            {
                results.Add(LootDrop.OfItem(candidates[random.Index(candidates.Count)], 1));
            }
        }

        /// <summary>Key picked by weight; 0 without weights.</summary>
        private static int PickWeighted(IReadOnlyList<KeyValuePair<int, float>> weights, DropRandom random)
        {
            if (weights.Count == 0)
            {
                return 0;
            }
            float total = 0f;
            for (int index = 0; index < weights.Count; index++)
            {
                total += weights[index].Value;
            }
            double pick = random.NextUnit() * total;
            for (int index = 0; index < weights.Count - 1; index++)
            {
                pick -= weights[index].Value;
                if (pick < 0.0)
                {
                    return weights[index].Key;
                }
            }
            return weights[weights.Count - 1].Key;
        }

        private static void RollPotion(in NpcLootSource source, LootTables tables, DropRules rules, DropRandom random, List<LootDrop> results)
        {
            if (!random.Chance(rules.PotionChancePercent(source.Rank)))
            {
                return;
            }
            tables.CollectPotions(source.Level, s_Potions);
            if (s_Potions.Count > 0)
            {
                results.Add(LootDrop.OfItem(s_Potions[random.Index(s_Potions.Count)], 1));
            }
        }

        private static void RollJunk(in NpcLootSource source, LootTables tables, DropRules rules, DropRandom random, List<LootDrop> results)
        {
            IReadOnlyList<int> junk = tables.Junk(source.ModelId);
            if (junk.Count > 0 && random.Chance(rules.JunkChancePercent))
            {
                results.Add(LootDrop.OfItem(junk[random.Index(junk.Count)], 1));
            }
        }

        private static void RollCustom(in NpcLootSource source, LootTables tables, DropRandom random, List<LootDrop> results)
        {
            if (source.CustomLoot <= 0)
            {
                return;
            }
            IReadOnlyList<CustomLootRow> rows = tables.CustomRows(source.CustomLoot);
            for (int index = 0; index < rows.Count; index++)
            {
                CustomLootRow row = rows[index];
                if (random.Chance(row.ChancePercent))
                {
                    results.Add(LootDrop.OfItem(row.Item, random.Range(row.CountMin, row.CountMax)));
                }
            }
        }
    }
}
