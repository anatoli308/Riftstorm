using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Drop decisions of <see cref="LootRoller"/> with scripted random numbers.</summary>
    public sealed class LootRollerTests
    {
        private const double Never = 0.99;
        private const double Always = 0.0;

        /// <summary>Returns the scripted numbers in order, then the fallback.</summary>
        private sealed class ScriptedRandom : DropRandom
        {
            private readonly Queue<double> m_Values;
            private readonly double m_Fallback;

            public ScriptedRandom(double fallback, params double[] values)
            {
                m_Fallback = fallback;
                m_Values = new Queue<double>(values);
            }

            public override double NextUnit() => m_Values.Count > 0 ? m_Values.Dequeue() : m_Fallback;
        }

        private static DropRules Rules(string json) => DropRules.FromJson(json, null);

        private static ItemTemplate Gear(int entry, int level, int quality, EquipType equipType, int armorType = 0, int weaponMaterial = 0)
        {
            return new ItemTemplate
            {
                Entry = entry, RequiredLevel = level, Quality = quality, EquipType = equipType,
                ArmorType = armorType, WeaponMaterial = weaponMaterial, Generated = 1, StackCount = 1,
            };
        }

        /// <summary>Armor of type 2 for every quality at <paramref name="level"/>; entry = level * 100 + quality.</summary>
        private static LootTables ArmorTables(params int[] levels)
        {
            LootTables tables = new();
            foreach (int level in levels)
            {
                tables.AddArmorWeight(level, 2, 100f);
                for (int quality = 2; quality <= 6; quality++)
                {
                    tables.AddGear(Gear(level * 100 + quality, level, quality, EquipType.Chest, armorType: 2));
                }
            }
            return tables;
        }

        private static List<LootDrop> Roll(NpcLootSource source, LootTables tables, DropRules rules, DropRandom random)
        {
            List<LootDrop> drops = new();
            LootRoller.Roll(source, tables, rules, random, drops);
            return drops;
        }

        private static List<int> Items(List<LootDrop> drops)
        {
            List<int> items = new();
            foreach (LootDrop drop in drops)
            {
                if (!drop.IsGold) { items.Add(drop.ItemEntry); }
            }
            return items;
        }

        [Test]
        public void GoldAmount_ScalesWithLevelRankAndCustomRatio()
        {
            DropRules rules = DropRules.Default;
            Assert.AreEqual(23, LootRoller.GoldAmount(new NpcLootSource(10, LootRank.Normal), rules, 3));
            Assert.AreEqual(69, LootRoller.GoldAmount(new NpcLootSource(10, LootRank.Elite), rules, 3));
            Assert.AreEqual(230, LootRoller.GoldAmount(new NpcLootSource(10, LootRank.Boss), rules, 3));
            Assert.AreEqual(12, LootRoller.GoldAmount(new NpcLootSource(10, LootRank.Normal, customGoldRatio: 50f), rules, 3));
            Assert.AreEqual(460, LootRoller.GoldAmount(new NpcLootSource(10, LootRank.Normal, customGoldRatio: 2000f), rules, 3));
            Assert.AreEqual(0, LootRoller.GoldAmount(new NpcLootSource(10, LootRank.Normal, customGoldRatio: 0f), rules, 3));
        }

        [Test]
        public void Gold_DropsOnlyWhenTheChanceRollSucceeds()
        {
            NpcLootSource source = new(4, LootRank.Normal);
            List<LootDrop> missed = Roll(source, LootTables.Empty, DropRules.Default, new ScriptedRandom(Never, 0.71));
            List<LootDrop> hit = Roll(source, LootTables.Empty, DropRules.Default, new ScriptedRandom(Never, 0.69, Always));
            Assert.AreEqual(0, missed.Count);
            Assert.AreEqual(1, hit.Count);
            Assert.AreEqual(8, hit[0].Gold, "2 per level x 4, random extra 0");
        }

        [TestCase(LootRank.Normal, 1, 502)]
        [TestCase(LootRank.Elite, 2, 503)]
        [TestCase(LootRank.Boss, 4, 504)]
        public void Gear_RollsPerKillFollowTheRank(LootRank rank, int expectedItems, int expectedEntry)
        {
            DropRules rules = Rules("{\"gear\":{\"chance_percent_normal\":100,\"chance_percent_elite\":100,\"chance_percent_boss\":100}}");
            List<int> items = Items(Roll(new NpcLootSource(5, rank), ArmorTables(5), rules, new ScriptedRandom(0.5)));
            Assert.AreEqual(expectedItems, items.Count);
            Assert.AreEqual(expectedEntry, items[0], "a roll of 0.5 lands on quality 2 / 3 / 4 by rank");
        }

        [TestCase(LootRank.Normal, 0)]
        [TestCase(LootRank.Elite, 2)]
        [TestCase(LootRank.Boss, 4)]
        public void Gear_EachRollDropsWithTheChanceOfTheRank(LootRank rank, int expectedItems)
        {
            List<int> items = Items(Roll(new NpcLootSource(5, rank), ArmorTables(5), DropRules.Default, new ScriptedRandom(0.5)));
            Assert.AreEqual(expectedItems, items.Count, "0.5 misses 22 % and hits 60 % and 100 %");
        }

        [TestCase(0.5, 2)]
        [TestCase(0.7, 3)]
        [TestCase(0.95, 4)]
        [TestCase(0.985, 5)]
        [TestCase(0.999, 6)]
        public void Gear_QualityFollowsTheWeightsOfANormalNpc(double qualityRoll, int expectedQuality)
        {
            ScriptedRandom random = new(Never, Never, Always, qualityRoll);
            List<int> items = Items(Roll(new NpcLootSource(5, LootRank.Normal), ArmorTables(5), DropRules.Default, random));
            Assert.AreEqual(new[] { 500 + expectedQuality }, items);
        }

        [Test]
        public void Gear_TemplateChancesAreExtraRollsOfExactlyThatQuality()
        {
            DropRules rules = Rules("{\"gear\":{\"chance_percent_normal\":0}}");
            NpcLootSource source = new(5, LootRank.Normal, greenChance: 100f, blueChance: 0f, purpleChance: 100f);
            List<int> items = Items(Roll(source, ArmorTables(5), rules, new ScriptedRandom(0.5)));
            Assert.AreEqual(new[] { 503, 506 }, items);
        }

        [Test]
        public void Gear_ItemLevelIsTheNpcLevelClampedAndSometimesOneLower()
        {
            DropRules rules = DropRules.Default;
            Assert.AreEqual(9, LootRoller.ItemLevel(10, true, rules));
            Assert.AreEqual(10, LootRoller.ItemLevel(10, false, rules));
            Assert.AreEqual(1, LootRoller.ItemLevel(1, true, rules));
            Assert.AreEqual(25, LootRoller.ItemLevel(30, false, rules));
            Assert.AreEqual(1, LootRoller.ItemLevel(0, false, rules));

            ScriptedRandom lower = new(Never, Never, Always, Always, Always);
            List<int> items = Items(Roll(new NpcLootSource(5, LootRank.Normal), ArmorTables(4, 5), DropRules.Default, lower));
            Assert.AreEqual(new[] { 402 }, items);
        }

        [TestCase(0.2, 100)]
        [TestCase(0.5, 200)]
        public void Gear_ArmorTypeFollowsTheMaterialWeightsOfTheLevel(double materialRoll, int expectedEntry)
        {
            LootTables tables = new();
            tables.AddArmorWeight(5, 2, 25f);
            tables.AddArmorWeight(5, 3, 75f);
            tables.AddGear(Gear(100, 5, 2, EquipType.Chest, armorType: 2));
            tables.AddGear(Gear(200, 5, 2, EquipType.Chest, armorType: 3));
            // gold, gear chance, quality, level lower, weapon, accessory, material
            ScriptedRandom random = new(Never, Never, Always, Always, Never, Never, Never, materialRoll);
            Assert.AreEqual(new[] { expectedEntry }, Items(Roll(new NpcLootSource(5, LootRank.Normal), tables, DropRules.Default, random)));
        }

        [Test]
        public void Gear_WeaponRollPicksByWeaponMaterialAndAccessoryRollNeedsNone()
        {
            LootTables tables = new();
            tables.AddWeaponWeight(5, 8, 100f);
            tables.AddGear(Gear(300, 5, 2, EquipType.Weapon, weaponMaterial: 8));
            tables.AddGear(Gear(301, 5, 2, EquipType.Weapon, weaponMaterial: 9));
            tables.AddGear(Gear(400, 5, 2, EquipType.Ring));
            NpcLootSource source = new(5, LootRank.Normal);
            ScriptedRandom weapon = new(Never, Never, Always, Always, Never, Always);
            ScriptedRandom accessory = new(Never, Never, Always, Always, Never, Never, Always);
            Assert.AreEqual(new[] { 300 }, Items(Roll(source, tables, DropRules.Default, weapon)));
            Assert.AreEqual(new[] { 400 }, Items(Roll(source, tables, DropRules.Default, accessory)));
        }

        [Test]
        public void Potion_ComesFromTheHighestLevelNotAboveTheNpc()
        {
            LootTables tables = new();
            tables.AddPotion(1, 1);
            tables.AddPotion(2, 5);
            tables.AddPotion(8, 5);
            tables.AddPotion(3, 12);
            List<int> candidates = new();
            tables.CollectPotions(7, candidates);
            Assert.AreEqual(new[] { 2, 8 }, candidates);
            tables.CollectPotions(0, candidates);
            Assert.AreEqual(0, candidates.Count);

            DropRules rules = Rules("{\"gold\":{\"chance_percent\":0},\"gear\":{\"rolls_boss\":0}}");
            List<int> items = Items(Roll(new NpcLootSource(7, LootRank.Boss), tables, rules, new ScriptedRandom(Never)));
            Assert.AreEqual(new[] { 8 }, items, "a boss always drops a potion; 0.99 picks the last candidate");
        }

        [Test]
        public void Junk_ComesFromTheModelAndNeverWithoutRows()
        {
            LootTables tables = new();
            tables.AddJunk(55, 58);
            tables.AddJunk(55, 92);
            DropRules rules = Rules("{\"junk\":{\"chance_percent\":100}}");
            // gold, gear chance, potion chance, junk chance, junk index
            ScriptedRandom random = new(Never, Never, Never, Never, 0.5, Always);
            Assert.AreEqual(new[] { 58 }, Items(Roll(new NpcLootSource(3, LootRank.Normal, modelId: 55), tables, rules, random)));
            Assert.AreEqual(0, Roll(new NpcLootSource(3, LootRank.Normal, modelId: 99), tables, rules, new ScriptedRandom(Never)).Count);
        }

        [Test]
        public void CustomLoot_RollsEveryRowOfTheLootIdAndSkipsConditions()
        {
            LootTables tables = new();
            tables.AddCustomRow(30, new CustomLootRow(1127, 100f, 10, 10), hasCondition: false);
            tables.AddCustomRow(30, new CustomLootRow(1128, 0f, 1, 1), hasCondition: false);
            tables.AddCustomRow(30, new CustomLootRow(1129, 100f, 1, 3), hasCondition: false);
            tables.AddCustomRow(30, new CustomLootRow(1020, 100f, 1, 1), hasCondition: true);
            tables.AddCustomRow(31, new CustomLootRow(1131, 100f, 0, 0), hasCondition: false);
            Assert.AreEqual(1, tables.SkippedConditionalRows);

            List<LootDrop> drops = Roll(new NpcLootSource(3, LootRank.Normal, customLoot: 30), tables, DropRules.Default, new ScriptedRandom(Never));
            Assert.AreEqual(2, drops.Count);
            Assert.AreEqual(1127, drops[0].ItemEntry);
            Assert.AreEqual(10, drops[0].Count);
            Assert.AreEqual(1129, drops[1].ItemEntry);
            Assert.AreEqual(3, drops[1].Count, "0.99 picks the top of 1..3");
            Assert.AreEqual(1, tables.CustomRows(31)[0].CountMin, "a missing count is 1");
            Assert.AreEqual(0, Roll(new NpcLootSource(3, LootRank.Normal), tables, DropRules.Default, new ScriptedRandom(Never)).Count);
        }

        [Test]
        public void Roll_WithTheSameSeedYieldsTheSameDrops()
        {
            LootTables tables = LootTablesLoader.Current;
            NpcLootSource source = new(12, LootRank.Boss, modelId: 55, customLoot: 30);
            List<LootDrop> first = Roll(source, tables, DropRules.Default, new SeededDropRandom(1234));
            List<LootDrop> second = Roll(source, tables, DropRules.Default, new SeededDropRandom(1234));
            Assert.Greater(first.Count, 0);
            Assert.AreEqual(first.Count, second.Count);
            for (int index = 0; index < first.Count; index++)
            {
                Assert.AreEqual(first[index].ItemEntry, second[index].ItemEntry);
                Assert.AreEqual(first[index].Count, second[index].Count);
                Assert.AreEqual(first[index].Gold, second[index].Gold);
            }
        }

        [Test]
        public void ShippedTables_CoverEveryLevelQualityAndKind()
        {
            LootTables tables = LootTablesLoader.Current;
            for (int level = 1; level <= 25; level++)
            {
                Assert.Greater(tables.ArmorWeights(level).Count, 0, $"armor weights of level {level}");
                Assert.Greater(tables.WeaponWeights(level).Count, 0, $"weapon weights of level {level}");
                for (int quality = 2; quality <= 6; quality++)
                {
                    Assert.Greater(tables.Gear(level, quality, GearKind.Weapon, 0).Count, 0);
                    Assert.Greater(tables.Gear(level, quality, GearKind.Armor, 0).Count, 0);
                    Assert.Greater(tables.Gear(level, quality, GearKind.Accessory, 0).Count, 0);
                }
            }
            Assert.AreEqual(11, tables.SkippedConditionalRows);
            Assert.AreEqual(1127, tables.CustomRows(30)[0].Item, "Tower Key drops without a condition");
            Assert.Greater(tables.Junk(55).Count, 0);
            List<int> potions = new();
            tables.CollectPotions(1, potions);
            Assert.AreEqual(4, potions.Count, "minor life/mana potion and serum");
        }

        [Test]
        public void ShippedDropRulesFile_EqualsTheDefaultsWithoutWarnings()
        {
            List<string> warnings = new();
            string path = System.IO.Path.Combine(UnityEngine.Application.streamingAssetsPath, ItemCatalogLoader.SubFolder, DropRulesLoader.FileName);
            DropRules rules = DropRules.FromJson(System.IO.File.ReadAllText(path), warnings.Add);
            Assert.AreEqual(0, warnings.Count, string.Join("\n", warnings));
            foreach (System.Reflection.PropertyInfo property in typeof(DropRules).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                Assert.AreEqual(property.GetValue(DropRules.Default), property.GetValue(rules), property.Name);
            }
            foreach (LootRank rank in new[] { LootRank.Normal, LootRank.Elite, LootRank.Boss })
            {
                Assert.AreEqual(DropRules.Default.GearRolls(rank), rules.GearRolls(rank));
                Assert.AreEqual(DropRules.Default.GearChancePercent(rank), rules.GearChancePercent(rank));
                Assert.AreEqual(DropRules.Default.PotionChancePercent(rank), rules.PotionChancePercent(rank));
                for (int quality = 2; quality <= 6; quality++)
                {
                    Assert.AreEqual(DropRules.Default.QualityWeight(rank, quality), rules.QualityWeight(rank, quality));
                }
            }
            Assert.AreEqual(70f, rules.GoldChancePercent);
            Assert.AreEqual(4, rules.GearRolls(LootRank.Boss));
            Assert.AreEqual(1.7f, rules.QualityWeight(LootRank.Normal, 5));
            Assert.AreEqual(600, rules.MaxItems);
        }

        [Test]
        public void DropRules_InvalidValueKeepsTheDefaultAndWarns()
        {
            List<string> warnings = new();
            DropRules rules = DropRules.FromJson("{\"ground\":{\"pickup_range_cells\":-1,\"max_items\":0}}", warnings.Add);
            Assert.AreEqual(3f, rules.PickupRangeCells);
            Assert.AreEqual(600, rules.MaxItems);
            Assert.IsTrue(warnings.Exists(message => message.Contains("ground.pickup_range_cells")));
            Assert.IsTrue(warnings.Exists(message => message.Contains("ground.max_items")));
        }
    }
}
