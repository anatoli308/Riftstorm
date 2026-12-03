using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Pvp;
using Riftstorm.Gameplay.Progression;
using Riftstorm.Gameplay.Pvp;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Shipped bag data, the bag drop roll, the starting bag and the hardcore list of belongings.</summary>
    public sealed class BagDataTests
    {
        private static readonly int[] s_BagSizes = { 6, 8, 10, 12, 16, 20 };
        private static readonly int[] s_BagLevels = { 1, 4, 8, 12, 18, 24 };

        /// <summary>Returns the scripted numbers in order and counts how many were asked for.</summary>
        private sealed class ScriptedRandom : DropRandom
        {
            private readonly Queue<double> m_Values;

            public ScriptedRandom(params double[] values) => m_Values = new Queue<double>(values);

            public int Asked { get; private set; }

            public override double NextUnit()
            {
                Asked++;
                return m_Values.Count > 0 ? m_Values.Dequeue() : 0.99;
            }
        }

        private static string ItemFile(string fileName)
        {
            return Path.Combine(Application.streamingAssetsPath, ItemCatalogLoader.SubFolder, fileName);
        }

        private static List<BagDrop> ShippedSizes()
        {
            List<BagDrop> bags = new();
            for (int index = 0; index < s_BagSizes.Length; index++)
            {
                bags.Add(new BagDrop(index + 1, s_BagLevels[index], s_BagSizes[index]));
            }
            return bags;
        }

        [Test]
        public void ShippedInventoryFile_EqualsTheDefaultsWithoutWarnings()
        {
            List<string> warnings = new();
            InventorySettings settings = InventorySettings.FromJson(File.ReadAllText(ItemFile(ItemRulesLoader.InventoryFileName)), warnings.Add);

            Assert.AreEqual(0, warnings.Count, string.Join("\n", warnings));
            Assert.AreNotSame(InventorySettings.Default, settings, "the file itself was parsed");
            Assert.AreEqual(InventorySettings.Default.BackpackSlots, settings.BackpackSlots);
            Assert.AreEqual(InventorySettings.Default.BagSlotCount, settings.BagSlotCount);
            Assert.AreEqual(InventorySettings.Default.MaxBagSize, settings.MaxBagSize);
            Assert.AreEqual(20, settings.BackpackSlots);
            Assert.AreEqual(4, settings.BagSlotCount);
            Assert.AreEqual(24, settings.MaxBagSize);
            Assert.AreEqual(116, settings.MaxSlots);
        }

        [Test]
        public void InventorySettings_RejectValuesOutsideTheirRangeAndClampBagSizes()
        {
            List<string> warnings = new();
            InventorySettings settings = InventorySettings.FromJson(
                "{\"backpack_slots\": 0, \"bag_slot_count\": 2, \"max_bag_size\": 10}", warnings.Add);

            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual(20, settings.BackpackSlots);
            Assert.AreEqual(40, settings.MaxSlots);
            Assert.AreEqual(10, settings.BagSize(new ItemTemplate { BagSlots = 30 }));
            Assert.AreEqual(6, settings.BagSize(new ItemTemplate { BagSlots = 6 }));
            Assert.AreEqual(0, settings.BagSize(new ItemTemplate { EquipType = EquipType.Chest }));
            Assert.AreEqual(0, settings.BagSize(null));
        }

        [Test]
        public void BagTemplate_IsNeverWornOnTheBody()
        {
            ItemTemplate bag = new() { BagSlots = 6, EquipType = EquipType.Chest };

            Assert.IsTrue(bag.IsBag);
            Assert.IsFalse(bag.IsEquippable);
        }

        /// <summary>Entries of a template table of the form <c>{ "1": {...} }</c>.</summary>
        private static HashSet<int> RowKeys(string fileName)
        {
            HashSet<int> keys = new();
            foreach (Match row in Regex.Matches(File.ReadAllText(ItemFile(fileName)), "\"(\\d+)\"\\s*:\\s*\\{"))
            {
                Assert.IsTrue(keys.Add(int.Parse(row.Groups[1].Value)), $"{fileName}: entry {row.Groups[1].Value} appears twice");
            }
            return keys;
        }

        [Test]
        public void ItemOverlay_UsesOnlyReservedEntriesThatTheExportDoesNotHave()
        {
            HashSet<int> export = RowKeys(ItemCatalogLoader.TemplatesFileName);
            HashSet<int> overlay = RowKeys(ItemCatalogLoader.OverlayFileName);

            Assert.Greater(export.Count, 0);
            Assert.Greater(overlay.Count, 0);
            foreach (int entry in overlay)
            {
                Assert.That(entry, Is.InRange(ItemCatalogLoader.FirstRiftstormEntry, ItemCatalogLoader.LastRiftstormEntry));
                Assert.IsFalse(export.Contains(entry), $"entry {entry} is also in the export");
                Assert.AreEqual(entry, ItemCatalogLoader.GetTemplateOrNull(entry)?.Entry, "the loader merged the row; key and entry field agree");
            }
            foreach (int entry in export)
            {
                Assert.Less(entry, ItemCatalogLoader.FirstRiftstormEntry, "the export stays below the reserved range");
            }
        }

        [Test]
        public void ShippedBags_HaveRisingSizeLevelAndQuality_AndAnExistingIcon()
        {
            int previousQuality = 0;
            for (int index = 0; index < s_BagSizes.Length; index++)
            {
                ItemTemplate bag = ItemCatalogLoader.GetTemplateOrNull(ItemCatalogLoader.FirstRiftstormEntry + 1 + index);

                Assert.IsNotNull(bag, $"bag {index}");
                Assert.AreEqual(s_BagSizes[index], bag.BagSlots, bag.Name);
                Assert.AreEqual(s_BagLevels[index], bag.RequiredLevel, bag.Name);
                Assert.GreaterOrEqual(bag.Quality, previousQuality, bag.Name);
                Assert.IsFalse(bag.IsEquippable, bag.Name);
                Assert.IsFalse(bag.IsStackable, bag.Name);
                Assert.Greater(bag.SellPrice, 0f, bag.Name);
                Assert.AreEqual(0, bag.StatType1, bag.Name);
                Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Art", "item_icons", bag.Icon)), bag.Icon);
                previousQuality = bag.Quality;
            }
            Assert.AreEqual(s_BagSizes.Length, LootTablesLoader.Current.Bags.Count, "every shipped bag can drop");
        }

        [Test]
        public void StartingCharacter_WearsTheSixSlotBagAndHas26Slots()
        {
            string json = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, ProgressionLoader.CharacterFileName));
            CharacterStart start = CharacterStart.FromJson(json, Assert.Fail);
            InventorySettings settings = InventorySettings.FromJson(File.ReadAllText(ItemFile(ItemRulesLoader.InventoryFileName)), Assert.Fail);
            List<StartingItemPlacement> placements = new();

            StartingItemRules.Plan(start.StartingItems, ItemCatalogLoader.GetTemplateOrNull, 1, null, placements, settings.BagSlotCount);

            InventoryItem[] slots = new InventoryItem[settings.MaxSlots];
            ItemInstance[] bags = new ItemInstance[settings.BagSlotCount];
            int[] sizes = new int[settings.BagSlotCount];
            int wornBags = 0;
            foreach (StartingItemPlacement placement in placements)
            {
                ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(placement.Item);
                Assert.AreEqual(template.IsBag, placement.BagSlot != StartingItemPlacement.NoBagSlot, template.Name);
                if (!template.IsBag)
                {
                    continue;
                }
                Assert.AreEqual(EquipSlot.None, placement.Slot);
                Assert.AreEqual(BagChangeResult.Ok, BagRules.EquipNew(slots, bags, sizes, settings.BackpackSlots,
                    placement.BagSlot, ItemInstance.FromTemplate(placement.Item), settings.BagSize(template)));
                wornBags++;
            }
            Assert.AreEqual(1, wornBags);
            Assert.AreEqual(6, sizes[0], "bag slot 0");
            Assert.AreEqual(26, BagLayout.Capacity(settings.BackpackSlots, sizes));
        }

        [Test]
        public void StartingBags_BeyondTheBagSlotsOrAboveTheLevelGoToTheInventory()
        {
            ItemTemplate small = new() { Entry = 1, BagSlots = 6, RequiredLevel = 1, StackCount = 1 };
            ItemTemplate high = new() { Entry = 2, BagSlots = 8, RequiredLevel = 4, StackCount = 1 };
            StartingItem[] items = { new(1, 1), new(2, 1), new(1, 1), new(1, 1) };
            List<StartingItemPlacement> placements = new();

            StartingItemRules.Plan(items, entry => entry == 1 ? small : high, 1, null, placements, bagSlotCount: 2);

            Assert.AreEqual(0, placements[0].BagSlot);
            Assert.AreEqual(StartingItemPlacement.NoBagSlot, placements[1].BagSlot, "required level 4");
            Assert.AreEqual(1, placements[2].BagSlot);
            Assert.AreEqual(StartingItemPlacement.NoBagSlot, placements[3].BagSlot, "no bag slot left");
        }

        [TestCase(LootRank.Normal, 0.014, true)]
        [TestCase(LootRank.Normal, 0.016, false)]
        [TestCase(LootRank.Elite, 0.059, true)]
        [TestCase(LootRank.Elite, 0.061, false)]
        [TestCase(LootRank.Boss, 0.249, true)]
        [TestCase(LootRank.Boss, 0.251, false)]
        public void BagDrop_ChanceFollowsTheRank(LootRank rank, double roll, bool drops)
        {
            int bag = BagDropRoll.Roll(1, rank, ShippedSizes(), DropRules.Default, new ScriptedRandom(roll));

            Assert.AreEqual(drops ? 1 : 0, bag);
        }

        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(3, 1)]
        [TestCase(4, 2)]
        [TestCase(10, 3)]
        [TestCase(23, 5)]
        [TestCase(60, 6)]
        public void BagDrop_IsTheLargestBagTheNpcLevelAllows(int npcLevel, int expectedBag)
        {
            Assert.AreEqual(expectedBag, BagDropRoll.Roll(npcLevel, LootRank.Boss, ShippedSizes(), DropRules.Default, new ScriptedRandom(0.0, 0.99)));
        }

        [Test]
        public void BagDrop_IsTheNextSmallerBagWithItsOwnChance()
        {
            List<BagDrop> bags = ShippedSizes();

            Assert.AreEqual(2, BagDropRoll.Roll(10, LootRank.Boss, bags, DropRules.Default, new ScriptedRandom(0.0, 0.34)));
            Assert.AreEqual(3, BagDropRoll.Roll(10, LootRank.Boss, bags, DropRules.Default, new ScriptedRandom(0.0, 0.36)));
            ScriptedRandom smallest = new(0.0, 0.0);
            Assert.AreEqual(1, BagDropRoll.Roll(1, LootRank.Boss, bags, DropRules.Default, smallest), "nothing smaller than the 6 slot bag");
            Assert.AreEqual(1, smallest.Asked, "no roll for a smaller bag that does not exist");
        }

        [Test]
        public void BagDrop_AsksForNoRandomNumberWithoutBags()
        {
            ScriptedRandom random = new(0.0);

            Assert.AreEqual(0, BagDropRoll.Roll(10, LootRank.Boss, new List<BagDrop>(), DropRules.Default, random));
            Assert.AreEqual(0, random.Asked);
        }

        [Test]
        public void LootRoll_AddsTheBagAfterEverythingElse()
        {
            DropRules rules = DropRules.FromJson(
                "{\"gold\":{\"chance_percent\":0},\"gear\":{\"rolls_boss\":0},\"potions\":{\"chance_percent_boss\":0},\"bags\":{\"chance_percent_boss\":100}}", null);
            LootTables tables = new();
            tables.AddBag(100001, 1, 6);
            tables.AddBag(100003, 8, 10);
            tables.AddBag(100009, 1, 0);
            List<LootDrop> drops = new();

            LootRoller.Roll(new NpcLootSource(10, LootRank.Boss), tables, rules, new ScriptedRandom(), drops);

            Assert.AreEqual(2, tables.Bags.Count, "a template without bag slots is no bag");
            Assert.AreEqual(1, drops.Count);
            Assert.AreEqual(100003, drops[0].ItemEntry);
            Assert.AreEqual(1, drops[0].Count);
        }

        [Test]
        public void ShippedDropRules_BagGroupEqualsTheDefaults()
        {
            List<string> warnings = new();
            DropRules rules = DropRules.FromJson(File.ReadAllText(ItemFile(DropRulesLoader.FileName)), warnings.Add);

            Assert.AreEqual(0, warnings.Count, string.Join("\n", warnings));
            Assert.AreEqual(1.5f, rules.BagChancePercent(LootRank.Normal));
            Assert.AreEqual(6f, rules.BagChancePercent(LootRank.Elite));
            Assert.AreEqual(25f, rules.BagChancePercent(LootRank.Boss));
            Assert.AreEqual(35f, rules.BagSmallerChancePercent);
            foreach (LootRank rank in new[] { LootRank.Normal, LootRank.Elite, LootRank.Boss })
            {
                Assert.AreEqual(DropRules.Default.BagChancePercent(rank), rules.BagChancePercent(rank));
            }
            Assert.AreEqual(DropRules.Default.BagSmallerChancePercent, rules.BagSmallerChancePercent);
        }

        [Test]
        public void HardcoreBelongings_ListTheBagsRightAfterTheInventory()
        {
            GameObject player = new("Player");
            try
            {
                player.AddComponent<PlayerInventory>();
                player.AddComponent<PlayerBags>();
                List<ICarriedContainer> containers = new();

                PlayerBelongings.Collect(player, PvpSettings.Default, containers);

                Assert.IsTrue(PvpSettings.Default.DropInventory);
                Assert.AreEqual(2, containers.Count);
                Assert.AreEqual("InventoryContainer", containers[0].GetType().Name);
                Assert.AreEqual("BagContainer", containers[1].GetType().Name);
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }
    }
}
