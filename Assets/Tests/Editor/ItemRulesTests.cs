using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Rules around items: quality, affixes, ground loot, pickup, gold, equip and starting items.</summary>
    public sealed class ItemRulesTests
    {
        private sealed class FixedRandom : DropRandom
        {
            private readonly double m_Value;

            public FixedRandom(double value) { m_Value = value; }

            public override double NextUnit() => m_Value;
        }

        private static GroundLootEntry Entry(ulong reservedFor, double now = 100.0)
        {
            return GroundLootRules.CreateEntry(7, Vector2.zero, ItemInstance.FromTemplate(1), 1, 0, reservedFor, now, DropRules.Default);
        }

        private static int AffixesOf(ItemInstance instance) => (instance.Affix1Id != 0 ? 1 : 0) + (instance.Affix2Id != 0 ? 1 : 0);

        [TestCase(1, 0, ItemRarity.Common)]
        [TestCase(2, 0, ItemRarity.Common)]
        [TestCase(3, 1, ItemRarity.Magic)]
        [TestCase(4, 2, ItemRarity.Rare)]
        [TestCase(5, 2, ItemRarity.Epic)]
        [TestCase(6, 2, ItemRarity.Legendary)]
        public void Quality_DecidesRarityAndAffixCount(int quality, int affixes, ItemRarity rarity)
        {
            Assert.AreEqual(rarity, ItemQuality.ToRarity(quality));
            Assert.AreEqual(affixes, ItemQuality.AffixCount(quality));
        }

        [TestCase(2, 0)]
        [TestCase(3, 1)]
        [TestCase(4, 2)]
        [TestCase(6, 2)]
        public void ItemFactory_RollsAffixesByTemplateQuality(int quality, int affixes)
        {
            int gear = LootTablesLoader.Current.Gear(10, quality, GearKind.Armor, 0)[0];
            ItemInstance instance = ItemFactory.Create(gear, 4711UL);
            Assert.AreEqual(ItemQuality.ToRarity(quality), instance.Rarity);
            Assert.AreEqual(affixes, AffixesOf(instance));
            Assert.AreEqual(instance, ItemFactory.Create(gear, 4711UL), "same seed, same item");
        }

        [Test]
        public void ItemFactory_ConsumableFollowsQualityWithoutAffixes()
        {
            const int minorLifeSerum = 4;
            ItemInstance instance = ItemFactory.Create(minorLifeSerum, 1UL);
            Assert.AreEqual(ItemRarity.Magic, instance.Rarity);
            Assert.AreEqual(0, AffixesOf(instance));
        }

        [Test]
        public void AffixStats_CountPrefixAndSuffix()
        {
            Dictionary<int, ItemAffix> catalog = new()
            {
                [10] = new ItemAffix { Entry = 10, StatType1 = 4, StatValue1 = 10f },
                [20] = new ItemAffix { Entry = 20, StatType1 = 5, StatValue1 = 8f, StatType2 = 4, StatValue2 = 2f },
            };
            ItemInstance instance = ItemInstance.FromTemplate(1);
            instance.Affix1Id = 10;
            instance.Affix1Score = 100;
            instance.Affix2Id = 20;
            instance.Affix2Score = 0;
            Dictionary<int, int> sums = new();
            ItemAffixStats.Accumulate(instance, id => catalog.TryGetValue(id, out ItemAffix affix) ? affix : null,
                (stat, value) => sums[stat] = (sums.TryGetValue(stat, out int current) ? current : 0) + value);
            Assert.AreEqual(11, sums[4], "prefix 10 at full score plus suffix 2 at half");
            Assert.AreEqual(4, sums[5], "suffix 8 at half score");
        }

        [Test]
        public void Reservation_OnlyTheOwnerPicksUpUntilItRunsOut()
        {
            GroundLootEntry reserved = Entry(reservedFor: 5UL);
            Assert.AreEqual(130.0, reserved.ReservedUntil);
            Assert.AreEqual(280.0, reserved.ExpiresAt);
            Assert.IsTrue(GroundLootRules.MayPickUp(reserved, 5UL, 110.0));
            Assert.IsFalse(GroundLootRules.MayPickUp(reserved, 6UL, 110.0));
            Assert.IsTrue(GroundLootRules.MayPickUp(reserved, 6UL, 130.0));
            Assert.IsTrue(GroundLootRules.MayPickUp(Entry(GroundLootEntry.NoOwner), 6UL, 100.0));
        }

        [Test]
        public void Pickup_NeedsALivingRequesterInRangeAndNoForeignReservation()
        {
            GroundLootEntry reserved = Entry(reservedFor: 5UL);
            DropRules rules = DropRules.Default;
            Assert.AreEqual(LootPickupResult.Ok, GroundLootRules.CheckPickup(reserved, 5UL, true, 3f, 110.0, rules));
            Assert.AreEqual(LootPickupResult.TooFar, GroundLootRules.CheckPickup(reserved, 5UL, true, 3.1f, 110.0, rules));
            Assert.AreEqual(LootPickupResult.Dead, GroundLootRules.CheckPickup(reserved, 5UL, false, 1f, 110.0, rules));
            Assert.AreEqual(LootPickupResult.Reserved, GroundLootRules.CheckPickup(reserved, 6UL, true, 1f, 110.0, rules));
            Assert.AreEqual(LootPickupResult.Ok, GroundLootRules.CheckPickup(reserved, 6UL, true, 1f, 131.0, rules));
            Assert.AreEqual("Inventory is full.", GroundLootRules.Message(LootPickupResult.InventoryFull));
            Assert.IsNull(GroundLootRules.Message(LootPickupResult.Ok));
        }

        [Test]
        public void GroundLoot_ExpiresAndEvictsTheOldestAboveTheCap()
        {
            GroundLootEntry entry = Entry(GroundLootEntry.NoOwner);
            Assert.IsFalse(GroundLootRules.IsExpired(entry, 279.9));
            Assert.IsTrue(GroundLootRules.IsExpired(entry, 280.0));
            Assert.AreEqual(0, GroundLootRules.EntriesToEvict(599, DropRules.Default));
            Assert.AreEqual(1, GroundLootRules.EntriesToEvict(600, DropRules.Default));
            Assert.AreEqual(101, GroundLootRules.EntriesToEvict(700, DropRules.Default));
        }

        [Test]
        public void DropPosition_StaysWithinTheScatterRangeOrFallsBackToTheCorpse()
        {
            Vector2 corpse = new(10f, 20f);
            Vector2 free = GroundLootRules.PickPosition(corpse, 1.2f, new FixedRandom(0.7), (_, _) => true, 6);
            Assert.AreNotEqual(corpse, free);
            Assert.LessOrEqual(CellMapSpace.CellDistance(free - corpse), 1.2f + 1e-3f);
            Assert.AreEqual(corpse, GroundLootRules.PickPosition(corpse, 1.2f, new FixedRandom(0.7), (_, _) => false, 6));
        }

        [Test]
        public void Inventory_StacksIdenticalItemsThenFillsEmptySlots()
        {
            InventoryItem[] slots = new InventoryItem[3];
            ItemInstance potion = ItemInstance.FromTemplate(1);
            slots[0] = new InventoryItem(potion, 3);
            Assert.AreEqual(6, InventoryStacking.Add(slots, 3, potion, 6, stackMax: 5));
            Assert.AreEqual(5, slots[0].Count);
            Assert.AreEqual(4, slots[1].Count);
            Assert.AreEqual(1, InventoryStacking.CountEmpty(slots, 3));

            ItemInstance sword = ItemInstance.FromTemplate(9176);
            Assert.AreEqual(1, InventoryStacking.Add(slots, 3, sword, 2, stackMax: 1), "one empty slot, one sword fits");
            Assert.AreEqual(0, InventoryStacking.Add(slots, 3, sword, 1, stackMax: 1), "full inventory");
            Assert.AreEqual(1, InventoryStacking.Add(slots, 3, potion, 3, stackMax: 5), "only the open stack takes one more");
        }

        [Test]
        public void Inventory_DoesNotStackDifferentRolls()
        {
            InventoryItem[] slots = new InventoryItem[2];
            ItemInstance plain = ItemInstance.FromTemplate(1);
            ItemInstance rolled = plain;
            rolled.Rarity = ItemRarity.Magic;
            slots[0] = new InventoryItem(plain, 1);
            Assert.AreEqual(1, InventoryStacking.Add(slots, 2, rolled, 1, stackMax: 5));
            Assert.AreEqual(1, slots[0].Count);
            Assert.AreEqual(rolled, slots[1].Instance);
        }

        [Test]
        public void Gold_AddAndSpendAreValidated()
        {
            Assert.IsTrue(GoldRules.TryAdd(10, 5, out int balance));
            Assert.AreEqual(15, balance);
            Assert.IsFalse(GoldRules.TryAdd(10, 0, out _));
            Assert.IsFalse(GoldRules.TryAdd(10, -5, out _));
            Assert.IsTrue(GoldRules.TryAdd(GoldRules.MaxGold - 1, int.MaxValue, out balance));
            Assert.AreEqual(GoldRules.MaxGold, balance);

            Assert.IsTrue(GoldRules.TrySpend(10, 10, out balance));
            Assert.AreEqual(0, balance);
            Assert.IsFalse(GoldRules.TrySpend(10, 11, out balance));
            Assert.AreEqual(10, balance);
            Assert.IsFalse(GoldRules.TrySpend(10, 0, out _));
            Assert.IsFalse(GoldRules.TrySpend(10, -3, out _));
        }

        [Test]
        public void Equip_RequiresTheItemLevelAndClass()
        {
            ItemTemplate helm = new() { Entry = 1, RequiredLevel = 5, EquipType = EquipType.Helm };
            Assert.AreEqual(ItemRequirementResult.LevelTooLow, ItemRequirementRules.Check(helm, 4, 1));
            Assert.AreEqual("Requires level 5.", ItemRequirementRules.Message(ItemRequirementResult.LevelTooLow, helm));
            Assert.AreEqual(ItemRequirementResult.Ok, ItemRequirementRules.Check(helm, 5, 1));

            ItemTemplate tome = new() { Entry = 2, RequiredLevel = 1, RequiredClass = 2 };
            Assert.AreEqual(ItemRequirementResult.WrongClass, ItemRequirementRules.Check(tome, 10, 1));
            Assert.AreEqual(ItemRequirementResult.Ok, ItemRequirementRules.Check(tome, 10, 2));
            Assert.AreEqual(ItemRequirementResult.Ok, ItemRequirementRules.Check(tome, 10, 0), "unknown class is not checked");
        }

        [TestCase(2, 1, false, false)]
        [TestCase(2, 2, false, true)]
        [TestCase(2, 1, true, true)]
        [TestCase(1, 0, false, false)]
        [TestCase(0, 0, false, true)]
        public void TwoHander_EquipsOnlyWhenOffhandAndRangedBothFit(int toStash, int emptySlots, bool sourceFree, bool expected)
        {
            Assert.AreEqual(expected, EquipRules.TwoHandedStashFits(toStash, emptySlots, sourceFree));
        }

        [Test]
        public void StartingItems_EquipIntoFreeSlotsAndKeepTheRestInTheInventory()
        {
            Dictionary<int, ItemTemplate> templates = new()
            {
                [1] = new ItemTemplate { Entry = 1, StackCount = 5 },
                [18] = new ItemTemplate { Entry = 18, EquipType = EquipType.Weapon, RequiredLevel = 1 },
                [19] = new ItemTemplate { Entry = 19, EquipType = EquipType.Weapon, RequiredLevel = 1 },
                [17] = new ItemTemplate { Entry = 17, EquipType = EquipType.Shield, RequiredLevel = 1 },
                [30] = new ItemTemplate { Entry = 30, EquipType = EquipType.Ring, RequiredLevel = 1 },
                [40] = new ItemTemplate { Entry = 40, EquipType = EquipType.Helm, RequiredLevel = 9 },
            };
            List<StartingItem> items = new()
            {
                new StartingItem(1, 5), new StartingItem(18, 1), new StartingItem(19, 1), new StartingItem(17, 1),
                new StartingItem(30, 1), new StartingItem(30, 1), new StartingItem(30, 1), new StartingItem(40, 1),
                new StartingItem(999, 1),
            };
            Func<int, ItemTemplate> find = entry => templates.TryGetValue(entry, out ItemTemplate template) ? template : null;
            List<StartingItemPlacement> plan = new();
            StartingItemRules.Plan(items, find, 1, 1, slot => slot == EquipSlot.Offhand, plan);

            EquipSlot[] expected =
            {
                EquipSlot.None, EquipSlot.MainHand, EquipSlot.None, EquipSlot.None,
                EquipSlot.Ring1, EquipSlot.Ring2, EquipSlot.None, EquipSlot.None,
            };
            Assert.AreEqual(expected.Length, plan.Count, "the unknown item is skipped");
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.AreEqual(expected[index], plan[index].Slot, $"item {index}");
            }
            Assert.AreEqual(5, plan[0].Count);
        }
    }
}
